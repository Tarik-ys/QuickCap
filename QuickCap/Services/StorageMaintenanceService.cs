using System;
using System.Collections.Generic;
using System.IO;

namespace QuickCap.Services;

public sealed record StorageStats(
    int TotalFiles,
    int VideoCount,
    int GifCount,
    int ImageCount,
    long TotalBytes,
    DateTime? OldestFileUtc,
    DateTime? NewestFileUtc)
{
    public double TotalMegabytes => TotalBytes / (1024.0 * 1024.0);
}

public sealed record StorageCleanupResult(
    int DeletedFiles,
    long FreedBytes,
    long RemainingBytes)
{
    public double FreedMegabytes => FreedBytes / (1024.0 * 1024.0);
}

public static class StorageMaintenanceService
{
    private enum MediaKind
    {
        None,
        Video,
        Gif,
        Image
    }

    private sealed record ScannedMediaFile(string FullPath, long Length, DateTime LastWriteUtc, MediaKind Kind);

    private static readonly EnumerationOptions RecursiveScanOptions = new EnumerationOptions
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint
    };

    public static StorageStats ComputeStats(string directory)
    {
        List<ScannedMediaFile> files = ScanMediaFiles(directory);
        if (files.Count == 0)
        {
            return new StorageStats(0, 0, 0, 0, 0L, null, null);
        }

        int videoCount = 0;
        int gifCount = 0;
        int imageCount = 0;
        long totalBytes = 0L;
        DateTime? oldest = null;
        DateTime? newest = null;

        foreach (ScannedMediaFile file in files)
        {
            switch (file.Kind)
            {
                case MediaKind.Video:
                    videoCount++;
                    break;
                case MediaKind.Gif:
                    gifCount++;
                    break;
                case MediaKind.Image:
                    imageCount++;
                    break;
            }

            totalBytes += file.Length;
            if (!oldest.HasValue || file.LastWriteUtc < oldest.Value)
            {
                oldest = file.LastWriteUtc;
            }
            if (!newest.HasValue || file.LastWriteUtc > newest.Value)
            {
                newest = file.LastWriteUtc;
            }
        }

        return new StorageStats(files.Count, videoCount, gifCount, imageCount, totalBytes, oldest, newest);
    }

    public static StorageCleanupResult PruneOldRecordings(
        string directory,
        int maxStorageMb,
        IEnumerable<string>? excludePaths = null)
    {
        List<ScannedMediaFile> files = ScanMediaFiles(directory);
        long totalBytes = 0L;
        foreach (ScannedMediaFile f in files)
        {
            totalBytes += f.Length;
        }
        if (files.Count == 0 || maxStorageMb <= 0)
        {
            return new StorageCleanupResult(0, 0L, totalBytes);
        }

        long maxBytes = (long)maxStorageMb * 1024L * 1024L;
        if (totalBytes <= maxBytes)
        {
            return new StorageCleanupResult(0, 0L, totalBytes);
        }

        StringComparer pathComparer = OperatingSystem.IsWindows()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        HashSet<string> excluded = new HashSet<string>(pathComparer);
        if (excludePaths != null)
        {
            foreach (string rawPath in excludePaths)
            {
                if (string.IsNullOrWhiteSpace(rawPath))
                {
                    continue;
                }
                try
                {
                    excluded.Add(Path.GetFullPath(rawPath));
                }
                catch
                {
                }
            }
        }

        int deletedFiles = 0;
        long freedBytes = 0L;
        long remainingBytes = totalBytes;

        files.Sort(static (a, b) =>
        {
            int cmp = a.LastWriteUtc.CompareTo(b.LastWriteUtc);
            return cmp != 0 ? cmp : StringComparer.Ordinal.Compare(a.FullPath, b.FullPath);
        });

        foreach (ScannedMediaFile file in files)
        {
            if (remainingBytes <= maxBytes)
            {
                break;
            }

            if (excluded.Contains(file.FullPath))
            {
                continue;
            }

            try
            {
                File.Delete(file.FullPath);
                deletedFiles++;
                freedBytes += file.Length;
                remainingBytes = Math.Max(0L, remainingBytes - file.Length);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return new StorageCleanupResult(deletedFiles, freedBytes, remainingBytes);
    }

    private static List<ScannedMediaFile> ScanMediaFiles(string directory)
    {
        List<ScannedMediaFile> results = new List<ScannedMediaFile>();
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return results;
        }

        try
        {
            DirectoryInfo root = new DirectoryInfo(directory);
            foreach (FileInfo file in root.EnumerateFiles("*", RecursiveScanOptions))
            {
                MediaKind kind = ClassifyExtension(file.Extension);
                if (kind == MediaKind.None)
                {
                    continue;
                }

                try
                {
                    string fullPath = Path.GetFullPath(file.FullName);
                    long length = file.Length;
                    DateTime lastWriteUtc = file.LastWriteTimeUtc;
                    results.Add(new ScannedMediaFile(fullPath, length, lastWriteUtc, kind));
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return results;
    }

    private static MediaKind ClassifyExtension(string extension)
    {
        if (extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".mkv", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".webm", StringComparison.OrdinalIgnoreCase))
        {
            return MediaKind.Video;
        }
        if (extension.Equals(".gif", StringComparison.OrdinalIgnoreCase))
        {
            return MediaKind.Gif;
        }
        if (extension.Equals(".png", StringComparison.OrdinalIgnoreCase))
        {
            return MediaKind.Image;
        }
        return MediaKind.None;
    }
}
