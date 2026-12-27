namespace RadioSimulator.Engine.Labs;

/// <summary>A place on the map of the lab, in kilometres.</summary>
public readonly record struct Position(double X, double Y)
{
    public double DistanceTo(Position other) => double.Hypot(X - other.X, Y - other.Y);
}
