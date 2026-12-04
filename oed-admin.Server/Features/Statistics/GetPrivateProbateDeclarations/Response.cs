namespace oed_admin.Server.Features.Statistics.GetPrivateProbateDeclarations;

/// <param name="Total">Every estate in the period, summed over <paramref name="Months"/>.</param>
/// <param name="Months">One entry per UTC month the estates were created in, oldest first. Months without a private
/// probate are left out.</param>
public record Response(PrivateProbateCountsDto Total, IReadOnlyList<PrivateProbateMonthDto> Months);

/// <param name="Estates">Estates with a PRIVAT_SKIFTE* probate result.</param>
/// <param name="WithModel">Those of them with a row in oed.estate_model. A dd-private-probate submission is only visible
/// in the row, so the rest are unknown rather than "not submitted".</param>
/// <param name="Submitted">Those of them where at least one heir submitted the declaration through dd-private-probate.
/// V1 declarations (estate.declaration_submitted) are not counted.</param>
public record PrivateProbateCountsDto(int Estates, int WithModel, int Submitted);

public record PrivateProbateMonthDto(string Month, int Estates, int WithModel, int Submitted);
