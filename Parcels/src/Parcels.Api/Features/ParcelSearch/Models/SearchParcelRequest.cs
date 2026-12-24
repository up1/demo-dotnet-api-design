using System.Text.Json.Serialization;
using Parcels.Api.Shared.Models;

namespace Parcels.Api.Features.ParcelSearch.Models;

public sealed class SearchParcelRequest
{
    [JsonConverter(typeof(WholeNumberConverter))]
    public int Page { get; init; } = 1;

    [JsonConverter(typeof(WholeNumberConverter))]
    public int PageSize { get; init; } = 20;

    [JsonPropertyName("queryParams")]
    public SearchCriteria? QueryParams { get; init; }

    [JsonPropertyName("fields_to_return")]
    public string?[]? FieldsToReturn { get; init; }
}

public sealed class SearchCriteria
{
    [JsonPropertyName("parcel_no")]
    public string? ParcelNo { get; init; }

    [JsonPropertyName("cadastremap_no")]
    public string? CadastremapNo { get; init; }
}
