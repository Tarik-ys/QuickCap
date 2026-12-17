namespace QuickCap.Services;

public sealed record ReplaySaveResult(string FilePath, int SavedSeconds, long ElapsedMs);
