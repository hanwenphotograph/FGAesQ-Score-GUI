namespace Fgaesq.Desktop.Cleanup;

internal enum PhotoReviewStatus
{
    NotKept,
    Kept,
    Pending,
    Ungrouped,
    AnalysisIncomplete
}

internal sealed record CleanupPhoto(string Path, int Stars, PhotoReviewStatus Status)
{
    public string Name => System.IO.Path.GetFileName(Path);
    public string StarsLabel => $"{Stars} 星";
}
