using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using oed_admin.Server.Infrastructure.Database.Oed;

namespace oed_admin.Server.Features.Statistics.GetPrivateProbateDeclarations;

/// <summary>
/// How many estates with a private probate had at least one heir submit the declaration through dd-private-probate.
/// </summary>
/// <remarks>
/// <para>The submissions live in OED_M's <c>chosenProbateTypes</c> (one entry per heir, with <c>subAppId</c> and
/// <c>submitted</c>), which oed-admin's copy of the model does not map. <c>EstateModel.Model</c> is a string in a
/// <c>jsonb</c> column, so LINQ cannot reach into it, and loading every model to filter in memory does not scale:
/// the query is raw SQL. It only reads.</para>
/// <para>Estates without an <c>estate_model</c> row still have their OED_M in Storage. Reading Storage per estate is
/// too expensive for a statistic, so those estates are counted in <see cref="PrivateProbateCountsDto.Estates"/> but
/// cannot be in <see cref="PrivateProbateCountsDto.Submitted"/>; <see cref="PrivateProbateCountsDto.WithModel"/> says
/// how many could be.</para>
/// </remarks>
public static class Endpoint
{
    public static async Task<IResult> Get(
        [AsParameters] Request request,
        [FromServices] OedDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (!request.IsValid())
            return TypedResults.BadRequest();

        var from = request.FromOrDefault;
        var to = request.ToOrDefault;

        // '\_' is a literal underscore in LIKE. The JSON keys are OED_M's as oed writes them (camelCase).
        var months = await dbContext.Database.SqlQuery<MonthRow>($"""
            SELECT to_char(e.created AT TIME ZONE 'UTC', 'YYYY-MM') AS month,
                   count(*)::int AS estates,
                   count(m.estate_id)::int AS with_model,
                   count(*) FILTER (WHERE EXISTS (
                       SELECT 1
                       FROM jsonb_array_elements(coalesce(m.model -> 'chosenProbateTypes', '[]'::jsonb)) AS c
                       WHERE c ->> 'subAppId' = 'digdir/dd-private-probate'
                         AND c ->> 'submitted' IS NOT NULL))::int AS submitted
            FROM oed.estate e
            LEFT JOIN oed.estate_model m ON m.estate_id = e.id
            WHERE e.probate_result LIKE 'PRIVAT\_SKIFTE%'
              AND e.created >= {from}
              AND e.created < {to}
            GROUP BY 1
            ORDER BY 1
            """)
            .ToListAsync(cancellationToken);

        var total = new PrivateProbateCountsDto(
            months.Sum(month => month.Estates),
            months.Sum(month => month.WithModel),
            months.Sum(month => month.Submitted));

        return TypedResults.Ok(new Response(
            total,
            months.Select(month => new PrivateProbateMonthDto(month.Month, month.Estates, month.WithModel, month.Submitted)).ToList()));
    }

    private sealed record MonthRow(string Month, int Estates, int WithModel, int Submitted);
}
