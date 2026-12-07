using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using oed_admin.Server.Infrastructure.Altinn;
using oed_admin.Server.Infrastructure.Database.Oed;

namespace oed_admin.Server.Features.Estate.GetInstance;

public static class Endpoint
{
    public static async Task<IResult> Get(
        [AsParameters] Request request,
        [FromServices] OedDbContext dbContext,
        [FromServices] IAltinnClient storageClient)
    {
        if (!request.IsValid())
            return TypedResults.BadRequest();

        var estate = await dbContext.Estate
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.EstateId);

        if (estate is null)
            return TypedResults.BadRequest();

        if (estate.InstanceId is null or {Length: 0})
            return TypedResults.Ok(new Response(null, null));

        var parts = estate.InstanceId.Split("/");

        if (parts is null or {Length: not 2})
            return TypedResults.Ok(new Response(null, null));

        if (!int.TryParse(parts[0], out var instanceOwnerPartyId))
            return TypedResults.Ok(new Response(null, null));

        if (!Guid.TryParse(parts[1], out var instanceGuid))
            return TypedResults.Ok(new Response(null, null));

        var instance = await storageClient.GetInstance(
            instanceOwnerPartyId,
            instanceGuid);

        // The model comes only from the estate's oed.estate_model row (Altinn/oed#1907): an oed element left in
        // Storage is a frozen copy from before the migration and is never shown. A row of another party is shown
        // as no data.
        var row = await dbContext.EstateModel
            .AsNoTracking()
            .Where(m => m.InstanceGuid == instanceGuid)
            .Select(m => new { m.InstanceOwnerPartyId, m.Model })
            .SingleOrDefaultAsync();

        var model = row is not null && row.InstanceOwnerPartyId == instanceOwnerPartyId ? row.Model : null;
        return TypedResults.Ok(new Response(instance, model));
    }
}