using System.Globalization;
using NetTopologySuite.IO;
using Parcels.Api.Features.ParcelSearch.Models;

namespace Parcels.Api.Features.ParcelSearch.Services;

public static class Centroid
{
    // Expects WKT in WGS84 (x = longitude, y = latitude).
    public static GeoPoint? FromWkt(string? wkt)
    {
        if (string.IsNullOrWhiteSpace(wkt))
        {
            return null;
        }

        try
        {
            var geometry = new WKTReader().Read(wkt);
            if (geometry.IsEmpty)
            {
                return null;
            }

            var centroid = geometry.Centroid;
            // Out-of-range values mean projected coordinates; return nothing rather than a wrong place.
            return Math.Abs(centroid.Y) <= 90 && Math.Abs(centroid.X) <= 180
                ? new GeoPoint(Format(centroid.Y), Format(centroid.X))
                : null;
        }
        catch (Exception ex) when (ex is NetTopologySuite.IO.ParseException or ArgumentException or FormatException)
        {
            return null;
        }
    }

    private static string Format(double value) => value.ToString("0.#######", CultureInfo.InvariantCulture);
}
