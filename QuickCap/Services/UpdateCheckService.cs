using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace QuickCap.Services;

public sealed record UpdateCheckResult(
    bool Success,
    bool UpdateAvailable,
    string CurrentVersion,
    string? LatestVersion,
    string? ReleaseUrl,
    string? ReleaseName,
    string? ErrorMessage);

public static class UpdateCheckService
{
    public const string LatestReleaseApiUrl = "https://api.github.com/repos/Tarik-ys/QuickCap/releases/latest";

    public const string ReleasesPageUrl = "https://github.com/Tarik-ys/QuickCap/releases";

    public static bool TryParseVersion(string? raw, out Version? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string cleaned = raw.Trim();
        if (cleaned.StartsWith('v') || cleaned.StartsWith('V'))
        {
            cleaned = cleaned.Substring(1).TrimStart();
        }

        int suffixIndex = cleaned.IndexOfAny(['-', '+']);
        if (suffixIndex >= 0)
        {
            cleaned = cleaned.Substring(0, suffixIndex);
        }

        if (!Version.TryParse(cleaned, out Version? parsed))
        {
            return false;
        }

        if (parsed.Major < 0 || parsed.Minor < 0)
        {
            return false;
        }

        version = parsed;
        return true;
    }

    public static bool IsNewerVersion(string currentVersion, string candidateVersion)
    {
        if (!TryParseVersion(currentVersion, out Version? current) || current == null)
        {
            return false;
        }
        if (!TryParseVersion(candidateVersion, out Version? candidate) || candidate == null)
        {
            return false;
        }

        int cmp = CompareNormalized(candidate, current);
        if (cmp != 0)
        {
            return cmp > 0;
        }

        bool currentIsPrerelease = HasPrereleaseSuffix(currentVersion);
        bool candidateIsPrerelease = HasPrereleaseSuffix(candidateVersion);
        return currentIsPrerelease && !candidateIsPrerelease;
    }

    public static UpdateCheckResult ParseReleaseJson(string json, string currentVersion)
    {
        string safeCurrent = string.IsNullOrWhiteSpace(currentVersion) ? "0.0.0" : currentVersion.Trim();
        if (string.IsNullOrWhiteSpace(json))
        {
            return new UpdateCheckResult(
                Success: false,
                UpdateAvailable: false,
                CurrentVersion: safeCurrent,
                LatestVersion: null,
                ReleaseUrl: ReleasesPageUrl,
                ReleaseName: null,
                ErrorMessage: "Empty response payload.");
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new UpdateCheckResult(
                    Success: false,
                    UpdateAvailable: false,
                    CurrentVersion: safeCurrent,
                    LatestVersion: null,
                    ReleaseUrl: ReleasesPageUrl,
                    ReleaseName: null,
                    ErrorMessage: "Release payload is not a JSON object.");
            }

            string? tagName = TryGetString(root, "tag_name");
            if (string.IsNullOrWhiteSpace(tagName) || !TryParseVersion(tagName, out _))
            {
                return new UpdateCheckResult(
                    Success: false,
                    UpdateAvailable: false,
                    CurrentVersion: safeCurrent,
                    LatestVersion: tagName,
                    ReleaseUrl: ReleasesPageUrl,
                    ReleaseName: TryGetString(root, "name"),
                    ErrorMessage: "Missing or invalid release tag_name.");
            }

            string trimmedTag = tagName.Trim();
            string latestVersion = trimmedTag.TrimStart('v', 'V');
            string releaseUrl = ValidateHttpsUrl(TryGetString(root, "html_url")) ?? ReleasesPageUrl;
            string? releaseName = TryGetString(root, "name");
            if (string.IsNullOrWhiteSpace(releaseName))
            {
                releaseName = trimmedTag;
            }

            bool updateAvailable = IsNewerVersion(safeCurrent, trimmedTag);
            return new UpdateCheckResult(
                Success: true,
                UpdateAvailable: updateAvailable,
                CurrentVersion: safeCurrent,
                LatestVersion: latestVersion,
                ReleaseUrl: releaseUrl,
                ReleaseName: releaseName,
                ErrorMessage: null);
        }
        catch (JsonException ex)
        {
            return new UpdateCheckResult(
                Success: false,
                UpdateAvailable: false,
                CurrentVersion: safeCurrent,
                LatestVersion: null,
                ReleaseUrl: ReleasesPageUrl,
                ReleaseName: null,
                ErrorMessage: ex.Message);
        }
    }

    public static async Task<UpdateCheckResult> CheckLatestReleaseAsync(
        string currentVersion,
        HttpClient? httpClient = null,
        CancellationToken ct = default)
    {
        string safeCurrent = string.IsNullOrWhiteSpace(currentVersion) ? "2.2.0" : currentVersion.Trim();
        string agentVersion = SanitizeHeaderToken(safeCurrent);

        bool ownsClient = httpClient == null;
        HttpClient client = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

        try
        {
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUrl);
            request.Headers.TryAddWithoutValidation("User-Agent", "QuickCap/" + agentVersion);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

            using HttpResponseMessage response = await client.SendAsync(request, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(
                    Success: false,
                    UpdateAvailable: false,
                    CurrentVersion: safeCurrent,
                    LatestVersion: null,
                    ReleaseUrl: ReleasesPageUrl,
                    ReleaseName: null,
                    ErrorMessage: $"HTTP {(int)response.StatusCode} ({response.ReasonPhrase})");
            }

            string body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return ParseReleaseJson(body, safeCurrent);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return new UpdateCheckResult(
                Success: false,
                UpdateAvailable: false,
                CurrentVersion: safeCurrent,
                LatestVersion: null,
                ReleaseUrl: ReleasesPageUrl,
                ReleaseName: null,
                ErrorMessage: "Update check canceled.");
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(
                Success: false,
                UpdateAvailable: false,
                CurrentVersion: safeCurrent,
                LatestVersion: null,
                ReleaseUrl: ReleasesPageUrl,
                ReleaseName: null,
                ErrorMessage: ex.Message);
        }
        finally
        {
            if (ownsClient)
            {
                client.Dispose();
            }
        }
    }

    private static int CompareNormalized(Version a, Version b)
    {
        int cmp = a.Major.CompareTo(b.Major);
        if (cmp != 0)
        {
            return cmp;
        }
        cmp = a.Minor.CompareTo(b.Minor);
        if (cmp != 0)
        {
            return cmp;
        }
        cmp = Math.Max(0, a.Build).CompareTo(Math.Max(0, b.Build));
        if (cmp != 0)
        {
            return cmp;
        }
        return Math.Max(0, a.Revision).CompareTo(Math.Max(0, b.Revision));
    }

    private static bool HasPrereleaseSuffix(string raw)
    {
        string trimmed = raw.Trim().TrimStart('v', 'V');
        int dashIdx = trimmed.IndexOf('-');
        int plusIdx = trimmed.IndexOf('+');
        return dashIdx >= 0 && (plusIdx < 0 || dashIdx < plusIdx);
    }

    private static string? TryGetString(JsonElement obj, string propertyName)
    {
        if (obj.TryGetProperty(propertyName, out JsonElement prop) && prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString();
        }
        return null;
    }

    private static string? ValidateHttpsUrl(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return null;
        }
        if (Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out Uri? uri)
            && uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return uri.AbsoluteUri;
        }
        return null;
    }

    private static string SanitizeHeaderToken(string value)
    {
        StringBuilder sb = new StringBuilder(value.Length);
        foreach (char c in value)
        {
            if (c > ' ' && c < 127)
            {
                sb.Append(c);
            }
        }
        return sb.Length > 0 ? sb.ToString() : "2.2.0";
    }
}
