using FluentAssertions;
using Parcels.Api.Features.ParcelSearch.Models;
using Parcels.Api.Features.ParcelSearch.Validators;

namespace Parcels.Api.Tests.Unit;

public class SearchParcelRequestValidatorTests
{
    private readonly SearchParcelRequestValidator _validator = new();

    private static SearchParcelRequest Request(
        int page = 1,
        int pageSize = 20,
        string? parcelNo = "1001",
        string? mapNo = "M-1",
        string?[]? fields = null) => new()
        {
            Page = page,
            PageSize = pageSize,
            QueryParams = new SearchCriteria { ParcelNo = parcelNo, CadastremapNo = mapNo },
            FieldsToReturn = fields ?? ["ownername"],
        };

    private string[] Errors(SearchParcelRequest request) =>
        _validator.Validate(request).Errors.Select(e => e.PropertyName).ToArray();

    [Theory]
    [InlineData(1, 1)]
    [InlineData(10_000, 100)]
    public void Accepts_paging_at_the_limits(int page, int pageSize) =>
        Errors(Request(page, pageSize)).Should().BeEmpty();

    [Theory]
    [InlineData(0, 20, "page")]
    [InlineData(10_001, 20, "page")]
    [InlineData(1, 0, "pageSize")]
    [InlineData(1, 101, "pageSize")]
    public void Rejects_paging_outside_the_limits(int page, int pageSize, string property) =>
        Errors(Request(page, pageSize)).Should().Equal(property);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a\0b")]
    [InlineData("abc\n")]
    public void Rejects_bad_search_values(string? value)
    {
        Errors(Request(parcelNo: value)).Should().Equal("queryParams.parcel_no");
        Errors(Request(mapNo: value)).Should().Equal("queryParams.cadastremap_no");
    }

    [Fact]
    public void Limits_search_values_to_50_code_points()
    {
        var emoji = string.Concat(Enumerable.Repeat("\U0001F600", 50));

        Errors(Request(parcelNo: emoji)).Should().BeEmpty();
        Errors(Request(parcelNo: new string('x', 51))).Should().Equal("queryParams.parcel_no");
    }

    [Fact]
    public void Requires_query_params() =>
        Errors(new SearchParcelRequest { FieldsToReturn = ["ownername"] }).Should().Equal("queryParams");

    [Fact]
    public void Requires_fields_to_return()
    {
        Errors(Request(fields: [])).Should().Equal("fields_to_return");
        Errors(new SearchParcelRequest { QueryParams = Request().QueryParams })
            .Should().Equal("fields_to_return");
    }

    [Theory]
    [InlineData("gid")]
    [InlineData("OwnerName")]
    [InlineData(null)]
    public void Rejects_unknown_fields(string? field) =>
        Errors(Request(fields: [field])).Should().Equal("fields_to_return");

    [Fact]
    public void Rejects_repeated_fields() =>
        Errors(Request(fields: ["ownername", "ownername"])).Should().Equal("fields_to_return");
}
