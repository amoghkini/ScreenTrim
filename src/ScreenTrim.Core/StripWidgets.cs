namespace ScreenTrim.Core;

/// <summary>The three areas earlier versions saved. Only read, to carry the widgets over.</summary>
public sealed record StripWidgets
{
    public List<string> Left { get; init; } = [];
    public List<string> Center { get; init; } = [];
    public List<string> Right { get; init; } = [];

    public IEnumerable<string> All => Left.Concat(Center).Concat(Right);
}
