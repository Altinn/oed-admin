using oed_admin.Server.Infrastructure.DataMigration.Models.Oed;

namespace oed_admin.Server.Infrastructure.OedModel;

public enum OedModelMissing
{
    /// <summary>The instance has no <c>oed.estate_model</c> row.</summary>
    NoRow,

    /// <summary>The instance has a row, but for another party.</summary>
    PartyMismatch,
}

/// <summary>An estate's OED_M, or why there is none.</summary>
public readonly record struct OedModelResult(OedInstanceData? Model, OedModelMissing? Missing)
{
    public static OedModelResult Found(OedInstanceData model) => new(model, null);
    public static OedModelResult NotFound(OedModelMissing missing) => new(null, missing);
}

/// <summary>
/// The estate's row exists but its JSON can't be parsed. Distinct from other <see cref="InvalidOperationException"/>s,
/// which are bugs rather than bad data.
/// </summary>
public sealed class OedModelUnreadableException(Guid instanceGuid, Exception inner)
    : Exception($"The OED model of instance {instanceGuid} can't be read: {inner.InnerException?.Message ?? inner.Message}", inner);

/// <summary>
/// Reads an estate's OED_M from its <c>oed.estate_model</c> row, the only place the oed app keeps it
/// (Altinn/oed#1907). Every read of OED_M in oed-admin goes through this.
/// </summary>
/// <remarks>
/// Never from Storage: an <c>oed</c> element left there is a frozen copy from before the migration.
/// </remarks>
public interface IOedModelSource
{
    /// <exception cref="OedModelUnreadableException">The row's JSON can't be read.</exception>
    Task<OedModelResult> Get(int instanceOwnerPartyId, Guid instanceGuid, CancellationToken cancellationToken = default);
}
