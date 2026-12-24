using AutoMapper;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Parcels.Api.Features.ParcelSearch.Models;
using Parcels.Api.Features.ParcelSearch.Repositories;
using Parcels.Api.Features.ParcelSearch.Services;
using Parcels.Api.Tests.Support;

namespace Parcels.Api.Tests.Unit;

public class ParcelSearchServiceTests
{
    private static readonly MapperConfiguration MapperConfiguration =
        new(config => config.AddProfile<ParcelMappingProfile>(), NullLoggerFactory.Instance);

    [Fact]
    public void Mapping_covers_every_member() => MapperConfiguration.AssertConfigurationIsValid();

    [Fact]
    public async Task Pages_the_query_and_returns_only_requested_fields()
    {
        var repository = new Mock<IParcelRepository>();
        repository
            .Setup(r => r.SearchAsync("1001", "M-1", 10, 5, It.IsAny<CancellationToken>()))
            .ReturnsAsync([TestData.Parcel("7")]);
        var service = new ParcelSearchService(repository.Object, MapperConfiguration.CreateMapper());

        var response = await service.SearchAsync(
            new SearchParcelRequest
            {
                Page = 3,
                PageSize = 5,
                QueryParams = new SearchCriteria { ParcelNo = "1001", CadastremapNo = "M-1" },
                FieldsToReturn = ["ownername", "parcel_info"],
            },
            CancellationToken.None);

        var item = response.Items.Should().ContainSingle().Subject;
        item.Keys.Should().Equal("ownername", "parcel_info");
        item["ownername"].Should().Be("Owner 7");
        item["parcel_info"].Should().BeEquivalentTo(
            new ParcelInfo { Area = "1-0-0", District = "District 1", No = "1001" });
        repository.VerifyAll();
    }
}
