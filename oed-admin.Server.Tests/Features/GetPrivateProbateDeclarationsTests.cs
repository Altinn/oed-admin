using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using oed_admin.Server.Features.Statistics.GetPrivateProbateDeclarations;
using Endpoint = oed_admin.Server.Features.Statistics.GetPrivateProbateDeclarations.Endpoint;

namespace oed_admin.Server.Tests.Features;

[Collection(PostgresCollection.Name)]
public class GetPrivateProbateDeclarationsTests(PostgresFixture fixture)
{
    private const string PrivateProbate = "PRIVAT_SKIFTE_IHT_ARVELOVEN_PARAGRAF_99";
    private static int _nextPartyId = 61000;

    // The fixture's database is shared with the other tests, so every test uses its own year.
    private static DateTimeOffset Day(int year, int month, int day) => new(year, month, day, 12, 0, 0, TimeSpan.Zero);

    private async Task<Ok<Response>> Get(int year)
    {
        await using var dbContext = fixture.CreateDbContext();
        var result = await Endpoint.Get(
            new Request(new DateTimeOffset(year, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(year + 1, 1, 1, 0, 0, 0, TimeSpan.Zero)),
            dbContext,
            CancellationToken.None);
        return Assert.IsType<Ok<Response>>(result);
    }

    private static string Model(params string[] chosenProbateTypes) =>
        $$"""{"chosenProbateTypes":[{{string.Join(",", chosenProbateTypes)}}]}""";

    private static string Chosen(string subAppId, bool submitted) =>
        submitted
            ? $$"""{"partyId":1,"subAppId":"{{subAppId}}","probateType":"Private","submitted":"2026-10-01T10:00:00+00:00"}"""
            : $$"""{"partyId":1,"subAppId":"{{subAppId}}","probateType":"Private"}""";

    private async Task Estate(DateTimeOffset created, string? probateResult, string? modelJson = null, bool v1Submitted = false)
    {
        var partyId = Interlocked.Increment(ref _nextPartyId);
        var estateId = modelJson is null
            ? await fixture.InsertEstate(Guid.NewGuid(), partyId, created: created)
            : await fixture.InsertEstateWithModel(Guid.NewGuid(), partyId, modelJson, created: created);

        await using var dbContext = fixture.CreateDbContext();
        DateTimeOffset? declarationSubmitted = v1Submitted ? created : null;
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE oed.estate SET probate_result = {probateResult}, declaration_submitted = {declarationSubmitted} WHERE id = {estateId}");
    }

    [Fact]
    public async Task Get_CountsOnlyPrivateProbatesSubmittedThroughDdPrivateProbate()
    {
        const int year = 2041;
        await Estate(Day(year, 10, 1), PrivateProbate, Model(Chosen("digdir/dd-private-probate", submitted: true)));
        // Started but not submitted.
        await Estate(Day(year, 10, 2), PrivateProbate, Model(Chosen("digdir/dd-private-probate", submitted: false)));
        // Submitted through another app.
        await Estate(Day(year, 10, 3), PrivateProbate, Model(Chosen("digdir/migrated-oed-declaration", submitted: true)));
        // V1 declaration only: not counted.
        await Estate(Day(year, 10, 4), PrivateProbate, v1Submitted: true);
        // Not a private probate.
        await Estate(Day(year, 10, 5), "OFFENTLIG_SKIFTE_ETTER_BEGJARING", Model(Chosen("digdir/dd-private-probate", submitted: true)));
        await Estate(Day(year, 10, 6), null);

        var response = (await Get(year)).Value!;

        Assert.Equal(new PrivateProbateCountsDto(Estates: 4, WithModel: 3, Submitted: 1), response.Total);
        Assert.Equal([new PrivateProbateMonthDto($"{year}-10", 4, 3, 1)], response.Months);
    }

    [Fact]
    public async Task Get_CountsAnEstateOnceWhenSeveralHeirsSubmitted()
    {
        const int year = 2042;
        await Estate(Day(year, 3, 1), PrivateProbate, Model(
            Chosen("digdir/dd-private-probate", submitted: true),
            Chosen("digdir/dd-private-probate", submitted: true)));

        var response = (await Get(year)).Value!;

        Assert.Equal(new PrivateProbateCountsDto(1, 1, 1), response.Total);
    }

    [Fact]
    public async Task Get_GroupsByUtcMonthCreated()
    {
        const int year = 2043;
        await Estate(Day(year, 1, 31), PrivateProbate, Model(Chosen("digdir/dd-private-probate", submitted: true)));
        await Estate(Day(year, 2, 1), PrivateProbate);

        var response = (await Get(year)).Value!;

        Assert.Equal(
            [new PrivateProbateMonthDto($"{year}-01", 1, 1, 1), new PrivateProbateMonthDto($"{year}-02", 1, 0, 0)],
            response.Months);
    }

    [Fact]
    public async Task Get_ReversedPeriod_ReturnsBadRequest()
    {
        await using var dbContext = fixture.CreateDbContext();
        var result = await Endpoint.Get(new Request(Day(2044, 2, 1), Day(2044, 1, 1)), dbContext, CancellationToken.None);

        Assert.IsType<BadRequest>(result);
    }
}
