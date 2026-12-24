using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Parcels.Api.Features.ParcelSearch.Models;

namespace Parcels.Api.Tests.Support;

public static class TestData
{
    public const string SearchUrl = "/api/parcels/search";

    public const string Square =
        "POLYGON((100 13, 101 13, 101 14, 100 14, 100 13))";

    public const string ValidBody =
        """
        {"queryParams":{"parcel_no":"1001","cadastremap_no":"M-1"},
         "fields_to_return":["cadastremapno","ownername","location","parcel_info"]}
        """;

    public static Parcel Parcel(
        string gid, string parcelNo = "1001", string mapNo = "M-1", string? geom = Square) => new()
        {
            Gid = gid,
            Parcelno = parcelNo,
            Cadastremapno = mapNo,
            OwnerCheck = $"Owner {gid}",
            Geom = geom,
            Area = "1-0-0",
            District = "District 1",
        };

    public static Task<HttpResponseMessage> PostJsonAsync(
        this HttpClient client, string body, string contentType = "application/json") =>
        client.PostAsync(SearchUrl, new StringContent(body, Encoding.UTF8, contentType));

    public static Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>();
}
