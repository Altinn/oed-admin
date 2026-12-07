using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using oed_admin.Server.Infrastructure.Database.Oed;
using oed_admin.Server.Infrastructure.DataMigration.Models.Oed;

namespace oed_admin.Server.Infrastructure.OedModel;

/// <inheritdoc />
public sealed class OedModelSource(
    OedDbContext dbContext,
    ILogger<OedModelSource> logger) : IOedModelSource
{
    public async Task<OedModelResult> Get(
        int instanceOwnerPartyId, Guid instanceGuid, CancellationToken cancellationToken = default)
    {
        var row = await dbContext.EstateModel
            .AsNoTracking()
            .Where(m => m.InstanceGuid == instanceGuid)
            .Select(m => new { m.InstanceOwnerPartyId, m.Model })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
            return OedModelResult.NotFound(OedModelMissing.NoRow);

        if (row.InstanceOwnerPartyId != instanceOwnerPartyId)
        {
            logger.LogWarning(
                "The OED model row of instance {InstanceGuid} belongs to party {RowPartyId}, not {PartyId}; reading it as missing",
                instanceGuid, row.InstanceOwnerPartyId, instanceOwnerPartyId);
            return OedModelResult.NotFound(OedModelMissing.PartyMismatch);
        }

        try
        {
            return OedModelResult.Found(OedModelJson.Deserialize(row.Model));
        }
        catch (JsonException ex)
        {
            throw new OedModelUnreadableException(instanceGuid, ex);
        }
    }
}
