using AutoMapper;
using Parcels.Api.Features.ParcelSearch.Models;
using Parcels.Api.Features.ParcelSearch.Repositories;

namespace Parcels.Api.Features.ParcelSearch.Services;

public interface IParcelSearchService
{
    Task<SearchParcelResponse> SearchAsync(SearchParcelRequest request, CancellationToken cancellationToken);
}

public sealed class ParcelSearchService(IParcelRepository repository, IMapper mapper) : IParcelSearchService
{
    public static readonly IReadOnlyDictionary<string, Func<ParcelItem, object?>> Fields =
        new Dictionary<string, Func<ParcelItem, object?>>(StringComparer.Ordinal)
        {
            ["cadastremapno"] = item => item.Cadastremapno,
            ["ownername"] = item => item.Ownername,
            ["location"] = item => item.Location,
            ["parcel_info"] = item => item.ParcelInfo,
        };

    // The request must already be validated.
    public async Task<SearchParcelResponse> SearchAsync(
        SearchParcelRequest request, CancellationToken cancellationToken)
    {
        var criteria = request.QueryParams!;
        var parcels = await repository.SearchAsync(
            criteria.ParcelNo!,
            criteria.CadastremapNo!,
            (request.Page - 1) * request.PageSize,
            request.PageSize,
            cancellationToken);

        var items = parcels
            .Select(parcel => mapper.Map<ParcelItem>(parcel))
            .Select(item => (IReadOnlyDictionary<string, object?>)request.FieldsToReturn!
                .ToDictionary(field => field!, field => Fields[field!](item)))
            .ToList();

        return new SearchParcelResponse(request.Page, request.PageSize, criteria, items);
    }
}
