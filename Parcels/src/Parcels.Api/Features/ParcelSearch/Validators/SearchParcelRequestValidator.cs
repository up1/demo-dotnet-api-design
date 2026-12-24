using System.Text.RegularExpressions;
using FluentValidation;
using Parcels.Api.Features.ParcelSearch.Models;
using Parcels.Api.Features.ParcelSearch.Services;

namespace Parcels.Api.Features.ParcelSearch.Validators;

public sealed partial class SearchParcelRequestValidator : AbstractValidator<SearchParcelRequest>
{
    public const int MaxPage = 10_000;
    public const int MaxPageSize = 100;
    public const int MaxValueLength = 50;

    public SearchParcelRequestValidator()
    {
        RuleFor(r => r.Page).InclusiveBetween(1, MaxPage).OverridePropertyName("page");
        RuleFor(r => r.PageSize).InclusiveBetween(1, MaxPageSize).OverridePropertyName("pageSize");
        RuleFor(r => r.QueryParams).NotNull().OverridePropertyName("queryParams");

        When(r => r.QueryParams is not null, () =>
        {
            SearchValue(RuleFor(r => r.QueryParams!.ParcelNo), "queryParams.parcel_no");
            SearchValue(RuleFor(r => r.QueryParams!.CadastremapNo), "queryParams.cadastremap_no");
        });

        RuleFor(r => r.FieldsToReturn)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(f => f!.All(name => name is not null && ParcelSearchService.Fields.ContainsKey(name)))
            .WithMessage($"Allowed fields: {string.Join(", ", ParcelSearchService.Fields.Keys)}.")
            .Must(f => f!.Distinct().Count() == f!.Length)
            .WithMessage("Fields must not repeat.")
            .OverridePropertyName("fields_to_return");
    }

    private static void SearchValue(IRuleBuilderInitial<SearchParcelRequest, string?> rule, string name) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty()
            // Counted in code points, as JSON Schema maxLength does.
            .Must(v => v!.EnumerateRunes().Count() <= MaxValueLength)
            .WithMessage($"Must be at most {MaxValueLength} characters.")
            .Must(v => NoControlCharacters().IsMatch(v!))
            .WithMessage("Must not contain control characters.")
            .OverridePropertyName(name);

    [GeneratedRegex(@"^[^\u0000-\u001F\u007F-\u009F]*\z")]
    private static partial Regex NoControlCharacters();
}
