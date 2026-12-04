namespace oed_admin.Server.Features.Statistics.GetPrivateProbateDeclarations;

public record Request(DateTimeOffset? From, DateTimeOffset? To)
{
    /// <summary>
    /// The day before dd-private-probate ("Ett skjema pr arving") was released on 2026-09-28. Estates created before it
    /// could only use the V1 declaration, so counting them would dilute the share.
    /// </summary>
    public static readonly DateTimeOffset DefaultFrom = new(2026, 9, 27, 0, 0, 0, TimeSpan.Zero);

    public DateTimeOffset FromOrDefault => From ?? DefaultFrom;

    public DateTimeOffset ToOrDefault => To ?? DateTimeOffset.UtcNow;

    public bool IsValid() => FromOrDefault < ToOrDefault;
}
