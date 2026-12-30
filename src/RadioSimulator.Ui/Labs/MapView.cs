using RadioSimulator.Engine.Labs;

namespace RadioSimulator.Ui.Labs;

/// <summary>The part of the lab's area that the map shows. It never goes over the edges of the area.</summary>
/// <param name="Center">The middle of the visible part.</param>
/// <param name="Width">How many kilometres the map shows from left to right.</param>
public sealed record MapView(Position Center, double Width)
{
    // In kilometres. With this step, a square is always a round number.
    public const double MinWidth = 10;
    public const double WidthStep = 2;
    public static readonly double MaxWidth = Lab.MapEnd.X - Lab.MapStart.X;

    /// <summary>How much one press on + or − changes the width.</summary>
    public const double ZoomFactor = 1.25;

    private static readonly double HeightToWidth = (Lab.MapEnd.Y - Lab.MapStart.Y) / MaxWidth;

    // Shares of the width and height that the labels need between a station and the edge.
    private const double SideMargin = 0.04;
    private const double TopMargin = 0.06;

    // More room, so that the labels are complete on a phone too.
    private const double FitMargin = 0.12;

    private const double Rounding = 1e-6;

    public static MapView Default { get; } = new(new((Lab.MapStart.X + Lab.MapEnd.X) / 2, (Lab.MapStart.Y + Lab.MapEnd.Y) / 2), 20);

    public double Height => Width * HeightToWidth;

    public Position Start => new(Center.X - Width / 2, Center.Y - Height / 2);

    /// <summary>The place at these shares of the width and height, from 0 at the left and top to 1 at the right and bottom.</summary>
    public Position PlaceAt(double x, double y) => new(Start.X + x * Width, Start.Y + y * Height);

    /// <summary>Whether the label of a station at this place isn't cut off.</summary>
    public bool Shows(Position place) => Math.Abs(place.X - Keep(place).X) <= Rounding && Math.Abs(place.Y - Keep(place).Y) <= Rounding;

    /// <summary>The nearest place whose label isn't cut off.</summary>
    public Position Keep(Position place) => new(
        Keep(place.X, Start.X, Width, SideMargin, Lab.MapStart.X, Lab.MapEnd.X),
        Keep(place.Y, Start.Y, Height, TopMargin, Lab.MapStart.Y, Lab.MapEnd.Y));

    /// <summary>Changes the width and keeps the place at these shares of the width and height where it is.</summary>
    public MapView ZoomTo(double width, double x = 0.5, double y = 0.5)
    {
        var place = PlaceAt(x, y);
        width = Math.Clamp(Math.Round(width / WidthStep) * WidthStep, MinWidth, MaxWidth);
        return Inside(new(place.X + (0.5 - x) * width, place.Y + (0.5 - y) * width * HeightToWidth), width);
    }

    /// <summary>Shows a smaller part of the area. The width changes by at least one step.</summary>
    public MapView ZoomIn(double x = 0.5, double y = 0.5) => ZoomTo(Math.Min(Width / ZoomFactor, Width - WidthStep), x, y);

    public MapView ZoomOut(double x = 0.5, double y = 0.5) => ZoomTo(Math.Max(Width * ZoomFactor, Width + WidthStep), x, y);

    /// <summary>Moves the area under the map by these shares of the width and height.</summary>
    public MapView MoveArea(double x, double y) => Inside(new(Center.X - x * Width, Center.Y - y * Height), Width);

    /// <summary>The smallest part of the area that shows all these places and their labels, with the places in its middle.</summary>
    public MapView Fit(IReadOnlyCollection<Position> places)
    {
        if (places.Count == 0)
        {
            return this;
        }
        var (left, right) = (places.Min(place => place.X), places.Max(place => place.X));
        var (top, bottom) = (places.Min(place => place.Y), places.Max(place => place.Y));
        var width = Math.Max(right - left, (bottom - top) / HeightToWidth) / (1 - 2 * FitMargin);
        return Inside(
            new((left + right) / 2, (top + bottom) / 2),
            Math.Clamp(Math.Ceiling(Math.Round(width / WidthStep, 6)) * WidthStep, MinWidth, MaxWidth));
    }

    private static MapView Inside(Position center, double width)
    {
        var (halfWidth, halfHeight) = (width / 2, width * HeightToWidth / 2);
        return new(
            new(Math.Clamp(center.X, Lab.MapStart.X + halfWidth, Lab.MapEnd.X - halfWidth),
                Math.Clamp(center.Y, Lab.MapStart.Y + halfHeight, Lab.MapEnd.Y - halfHeight)),
            width);
    }

    // A station can stand on the edge of the area, so the map shows everything up to there.
    private static double Keep(double place, double start, double size, double margin, double areaStart, double areaEnd) => Math.Clamp(
        place,
        start <= areaStart + Rounding ? areaStart : start + size * margin,
        start + size >= areaEnd - Rounding ? areaEnd : start + size * (1 - margin));
}
