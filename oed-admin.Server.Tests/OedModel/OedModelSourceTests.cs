using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using oed_admin.Server.Infrastructure.DataMigration.Models.Oed;
using oed_admin.Server.Infrastructure.OedModel;
using static oed_admin.Server.Tests.TestModels;

namespace oed_admin.Server.Tests.OedModel;

/// <summary>
/// An estate's OED_M comes only from its <c>oed.estate_model</c> row (Altinn/oed#1907): its Storage element, where one
/// is left, is a frozen copy from before the migration.
/// </summary>
[Collection(PostgresCollection.Name)]
public class OedModelSourceTests(PostgresFixture fixture)
{
    private readonly Guid _instanceGuid = Guid.NewGuid();
    private const int PartyId = 50100;

    private async Task<OedModelResult> Get(int partyId = PartyId)
    {
        await using var dbContext = fixture.CreateDbContext();
        var source = new OedModelSource(dbContext, NullLogger<OedModelSource>.Instance);
        return await source.Get(partyId, _instanceGuid);
    }

    [Fact]
    public async Task Get_Row_ReturnsItsModel()
    {
        await fixture.InsertEstateWithModel(_instanceGuid, PartyId, Json(Model("FROM-ROW")));

        var result = await Get();

        Assert.Equal("FROM-ROW", result.Model!.CaseNumber);
        Assert.Null(result.Missing);
    }

    [Fact]
    public async Task Get_RowFromJsonb_KeepsHeirSubtypes()
    {
        var snapshot = await File.ReadAllTextAsync(Path.Combine("TestData", "oed_model_storage_contract.json"));
        await fixture.InsertEstateWithModel(_instanceGuid, PartyId, snapshot);

        var result = await Get();

        Assert.Equal(
            [typeof(PersonHeirV2), typeof(PersonHeir), typeof(OrganizationHeir), typeof(PappPersonHeir), typeof(PappOrganizationHeir), null],
            result.Model!.Heirs.Select(h => h.HeirV2?.GetType()));
    }

    [Fact]
    public async Task Get_NoRow_ReturnsNoRow()
    {
        var result = await Get();

        Assert.Null(result.Model);
        Assert.Equal(OedModelMissing.NoRow, result.Missing);
    }

    [Fact]
    public async Task Get_RowOfOtherParty_ReturnsPartyMismatch()
    {
        await fixture.InsertEstateWithModel(_instanceGuid, PartyId, Json(Model("FROM-ROW")));

        var result = await Get(PartyId + 1);

        Assert.Null(result.Model);
        Assert.Equal(OedModelMissing.PartyMismatch, result.Missing);
    }

    [Fact]
    public async Task Get_RowWithInvalidJson_ThrowsUnreadable()
    {
        await fixture.InsertEstateWithModel(_instanceGuid, PartyId, """{"heirs":[{"heirV2":{"type":"Nope"}}]}""");

        var ex = await Assert.ThrowsAsync<OedModelUnreadableException>(() => Get());

        Assert.IsAssignableFrom<JsonException>(ex.InnerException);
    }
}
