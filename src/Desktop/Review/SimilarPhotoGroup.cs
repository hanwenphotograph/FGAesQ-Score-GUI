namespace Fgaesq.Desktop.Review;

internal sealed record ReviewPhoto(string Path, int? Rank, double? Score);

internal sealed record SimilarPhotoGroup(int Id, int Stars, ReviewPhoto[] Photos)
{
    public IReadOnlyList<string>? KeptPaths { get; set; }
}
