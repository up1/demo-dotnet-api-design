using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Parcels.Api.Features.ParcelSearch.Models;
using Parcels.Api.Features.ParcelSearch.Services;

namespace Parcels.Api.Features.ParcelSearch.Controllers;

[ApiController]
[Route("api/parcels")]
public sealed class ParcelSearchController(
    IParcelSearchService service, IValidator<SearchParcelRequest> validator) : ControllerBase
{
    [HttpPost("search")]
    [Consumes("application/json")]
    public async Task<ActionResult<SearchParcelResponse>> Search(
        SearchParcelRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            foreach (var error in validation.Errors)
            {
                ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
            }

            return ValidationProblem(ModelState);
        }

        return await service.SearchAsync(request, cancellationToken);
    }
}
