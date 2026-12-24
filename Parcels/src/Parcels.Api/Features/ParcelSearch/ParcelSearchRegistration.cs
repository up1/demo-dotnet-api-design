using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Parcels.Api.Features.ParcelSearch.Models;
using Parcels.Api.Features.ParcelSearch.Repositories;
using Parcels.Api.Features.ParcelSearch.Services;
using Parcels.Api.Features.ParcelSearch.Validators;

namespace Parcels.Api.Features.ParcelSearch;

public static class ParcelSearchRegistration
{
    public static IServiceCollection AddParcelSearch(this IServiceCollection services)
    {
        services.AddDbContextPool<ParcelsDbContext>((provider, options) => options.UseNpgsql(
            provider.GetRequiredService<IConfiguration>().GetConnectionString("Parcels")));
        services.AddScoped<IParcelRepository, ParcelRepository>();
        services.AddScoped<IParcelSearchService, ParcelSearchService>();
        services.AddSingleton<IValidator<SearchParcelRequest>, SearchParcelRequestValidator>();
        services.AddAutoMapper(
            (provider, config) =>
            {
                config.LicenseKey = provider.GetRequiredService<IConfiguration>()["AutoMapper:LicenseKey"];
                config.AddProfile<ParcelMappingProfile>();
            },
            Array.Empty<Type>());
        return services;
    }
}
