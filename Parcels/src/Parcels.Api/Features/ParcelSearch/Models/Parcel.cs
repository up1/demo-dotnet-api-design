namespace Parcels.Api.Features.ParcelSearch.Models;

// Only the columns this feature reads.
public sealed class Parcel
{
    public required string Gid { get; set; }
    public string? Parcelno { get; set; }
    public string? Cadastremapno { get; set; }
    public string? OwnerCheck { get; set; }
    public string? Geom { get; set; }
    public string? Area { get; set; }
    public string? District { get; set; }
}
