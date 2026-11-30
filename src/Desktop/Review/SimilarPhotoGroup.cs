namespace Fgaesq.Desktop.Review;

internal sealed record ReviewPhoto(string Path, int? Rank, double? Score, int? Stars = null, double? Variance = null);

internal sealed record SimilarPhotoGroup(int Id, int Stars, ReviewPhoto[] Photos)
{
    public IReadOnlyList<string>? KeptPaths { get; set; }
    public IReadOnlyList<string>? PreviousKeptPaths { get; set; }

    public string StarsLabel
    {
        get
        {
            var minimum = Photos.Min(photo => photo.Stars ?? Stars);
            return minimum == Stars ? $"{Stars} 星" : $"{minimum}–{Stars} 星";
        }
    }
}
