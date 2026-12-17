namespace QuickCap.Services;

public sealed record MediaInfo(string FilePath, double DurationSeconds, int Width, int Height, string VideoCodec, bool HasAudio, long FileSizeBytes);
