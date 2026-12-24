using Microsoft.EntityFrameworkCore;
using Parcels.Api.Features.ParcelSearch.Models;

namespace Parcels.Api.Features.ParcelSearch.Repositories;

public sealed class ParcelsDbContext(DbContextOptions<ParcelsDbContext> options) : DbContext(options)
{
    public DbSet<Parcel> Parcels => Set<Parcel>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Parcel>(parcel =>
        {
            parcel.ToTable("parcels");
            parcel.HasKey(p => p.Gid);
            parcel.Property(p => p.Gid).HasColumnName("gid");
            parcel.Property(p => p.Parcelno).HasColumnName("parcelno");
            parcel.Property(p => p.Cadastremapno).HasColumnName("cadastremapno");
            parcel.Property(p => p.OwnerCheck).HasColumnName("owner_check");
            parcel.Property(p => p.Geom).HasColumnName("geom");
            parcel.Property(p => p.Area).HasColumnName("area");
            parcel.Property(p => p.District).HasColumnName("district");
        });
}
