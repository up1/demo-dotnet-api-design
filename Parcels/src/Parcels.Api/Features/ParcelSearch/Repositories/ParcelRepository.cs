using Microsoft.EntityFrameworkCore;
using Parcels.Api.Features.ParcelSearch.Models;

namespace Parcels.Api.Features.ParcelSearch.Repositories;

public interface IParcelRepository
{
    Task<IReadOnlyList<Parcel>> SearchAsync(
        string parcelNo, string cadastremapNo, int skip, int take, CancellationToken cancellationToken);
}

public sealed class ParcelRepository(ParcelsDbContext db) : IParcelRepository
{
    public async Task<IReadOnlyList<Parcel>> SearchAsync(
        string parcelNo, string cadastremapNo, int skip, int take, CancellationToken cancellationToken) =>
        await db.Parcels
            .AsNoTracking()
            .Where(p => p.Parcelno == parcelNo && p.Cadastremapno == cadastremapNo)
            .OrderBy(p => p.Gid)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
}
