using FluentAssertions;
using Parcels.Api.Features.ParcelSearch.Models;
using Parcels.Api.Features.ParcelSearch.Services;

namespace Parcels.Api.Tests.Unit;

public class CentroidTests
{
    [Theory]
    [InlineData("POINT(100.5 13.75)", "13.75", "100.5")]
    [InlineData("POLYGON((100 13, 101 13, 101 14, 100 14, 100 13))", "13.5", "100.5")]
    [InlineData("MULTIPOLYGON(((0 0, 2 0, 2 2, 0 2, 0 0)))", "1", "1")]
    public void Takes_latitude_from_y_and_longitude_from_x(string wkt, string lat, string lng) =>
        Centroid.FromWkt(wkt).Should().Be(new GeoPoint(lat, lng));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a geometry")]
    [InlineData("POLYGON EMPTY")]
    [InlineData("POLYGON((0 0, 1 1))")]
    [InlineData("POINT(662000 1520000)")]
    public void Returns_null_for_unusable_geometry(string? wkt) => Centroid.FromWkt(wkt).Should().BeNull();
}
