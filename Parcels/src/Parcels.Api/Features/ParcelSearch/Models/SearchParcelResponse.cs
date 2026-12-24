using System.Text.Json.Serialization;

namespace Parcels.Api.Features.ParcelSearch.Models;

public sealed record SearchParcelResponse(
    int Page,
    int PageSize,
    SearchCriteria SearchCriteria,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Items);

public sealed class ParcelItem
{
    public string? Cadastremapno { get; set; }
    public string? Ownername { get; set; }
    public GeoPoint? Location { get; set; }
    public ParcelInfo ParcelInfo { get; set; } = new();
}

public sealed record GeoPoint(string Lat, string Lng);

public sealed class ParcelInfo
{
    public string? Area { get; set; }
    public string? District { get; set; }

    [JsonPropertyName("no")]
    public string? No { get; set; }
}
