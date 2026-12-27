namespace RadioSimulator.Ui.Radios;

/// <summary>Places an element over the drawing, so that it keeps its place at every size.</summary>
internal static class FaceplateArea
{
    private const double DrawingWidth = 280;

    public static string Style(double drawingHeight, double x, double y, double width, double height) =>
        FormattableString.Invariant(
            $"left: {x / DrawingWidth:P2}; top: {y / drawingHeight:P2}; width: {width / DrawingWidth:P2}; height: {height / drawingHeight:P2}")
            .Replace(" %", "%");
}
