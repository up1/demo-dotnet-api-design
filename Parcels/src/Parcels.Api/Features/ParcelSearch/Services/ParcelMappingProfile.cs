using AutoMapper;
using Parcels.Api.Features.ParcelSearch.Models;

namespace Parcels.Api.Features.ParcelSearch.Services;

public sealed class ParcelMappingProfile : Profile
{
    public ParcelMappingProfile() =>
        CreateMap<Parcel, ParcelItem>()
            .ForMember(d => d.Ownername, o => o.MapFrom(s => s.OwnerCheck))
            .ForMember(d => d.Location, o => o.MapFrom(s => Centroid.FromWkt(s.Geom)))
            .ForMember(d => d.ParcelInfo, o => o.MapFrom(s =>
                new ParcelInfo { Area = s.Area, District = s.District, No = s.Parcelno }));
}
