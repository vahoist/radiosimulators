using RadioSimulator.Engine.Labs;
using RadioSimulator.Ui.Labs;

namespace RadioSimulator.Ui.Tests;

public sealed class MapViewTests
{
    [Theory]
    [InlineData(0.5, 0.5)]
    [InlineData(0.2, 0.9)]
    [InlineData(1, 0)]
    public void Zooming_keeps_the_place_under_the_pointer(double x, double y)
    {
        var view = MapView.Default.ZoomTo(40);
        var place = view.PlaceAt(x, y);

        foreach (var zoomed in (MapView[])[view.ZoomIn(x, y), view.ZoomOut(x, y), view.ZoomTo(12, x, y)])
        {
            Assert.NotEqual(view.Width, zoomed.Width);
            Assert.Equal(place.X, zoomed.PlaceAt(x, y).X, 6);
            Assert.Equal(place.Y, zoomed.PlaceAt(x, y).Y, 6);
        }
    }

    [Fact]
    public void Zooming_ends_at_the_smallest_width_and_at_the_whole_area()
    {
        var view = MapView.Default;
        for (var i = 0; i < 20; i++)
        {
            view = view.ZoomIn(0.9, 0.9);
        }
        Assert.Equal(MapView.MinWidth, view.Width);

        for (var i = 0; i < 20; i++)
        {
            view = view.ZoomOut(0.1, 0.1);
        }
        Assert.Equal(MapView.MaxWidth, view.Width);
        Assert.Equal(Lab.MapStart.X, view.Start.X, 6);
        Assert.Equal(Lab.MapStart.Y, view.Start.Y, 6);
    }

    [Fact]
    public void The_map_moves_up_to_the_edge_of_the_area()
    {
        var view = MapView.Default.MoveArea(0.5, 0);
        Assert.Equal(MapView.Default.Center.X - 10, view.Center.X, 6);

        view = view.MoveArea(100, -100);
        Assert.Equal(Lab.MapStart.X, view.Start.X, 6);
        Assert.Equal(Lab.MapEnd.Y, view.PlaceAt(1, 1).Y, 6);
        Assert.True(view.Shows(new(Lab.MapStart.X, Lab.MapEnd.Y)));
    }

    [Fact]
    public void A_station_stays_where_its_label_is_complete()
    {
        var view = MapView.Default;

        Assert.True(view.Shows(view.Center));
        Assert.False(view.Shows(view.Start));
        Assert.True(view.Shows(view.Keep(view.Start)));
        Assert.Equal(view.Center, view.Keep(view.Center));
    }

    [Fact]
    public void One_station_comes_into_the_middle_at_the_smallest_width()
    {
        var view = MapView.Default.Fit([new(30, 20)]);

        Assert.Equal(new(new(30, 20), MapView.MinWidth), view);
    }

    [Theory]
    [InlineData(0, 0, 3, 2)]
    [InlineData(-50, -30, -48, -29)]
    [InlineData(-50, -30, 70, 42)]
    [InlineData(-50, 42, 70, 42)]
    [InlineData(10, -30, 10, 42)]
    [InlineData(5, 5, 45, 12)]
    public void All_stations_fit(double x1, double y1, double x2, double y2)
    {
        Position[] places = [new(x1, y1), new(x2, y2)];
        var view = MapView.Default.Fit(places);

        Assert.All(places, place => Assert.True(view.Shows(place)));
        Assert.True(view.Width == MapView.MinWidth || view.Width == MapView.MaxWidth
            || (view with { Width = view.Width * 0.6 }) is var closer && !places.All(closer.Shows));
    }

    [Fact]
    public void The_view_stays_the_same_without_stations() => Assert.Equal(MapView.Default, MapView.Default.Fit([]));
}
