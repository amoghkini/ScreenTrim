namespace ScreenTrim.Core;

/// <summary>Widget names in the three areas of a strip. On side strips they run top, middle, bottom.</summary>
public sealed record StripWidgets
{
    public List<string> Left { get; init; } = [];
    public List<string> Center { get; init; } = [];
    public List<string> Right { get; init; } = [];

    public IEnumerable<string> All => Left.Concat(Center).Concat(Right);

    public StripWidgets Copy() => new() { Left = [.. Left], Center = [.. Center], Right = [.. Right] };
}
