namespace Fgaesq.Desktop.Cleanup;

internal sealed record CleanupPhoto(string Path, int Stars, bool RejectedInReview, bool HasScoreWarning)
{
    public string Name => System.IO.Path.GetFileName(Path);
    public string StarsLabel => Stars > 0 ? $"{Stars} 星" : "未评分";
    public bool? SimilarityKeep { get; init; }
}
