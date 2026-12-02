import type { Estate } from "../../types/IEstate";
import { toCsv } from "../estateCount/exportCsv";

// en-CA formats as yyyy-mm-dd, which Norwegian Excel reads as a date.
const OSLO_DATE = new Intl.DateTimeFormat("en-CA", {
  timeZone: "Europe/Oslo",
  year: "numeric",
  month: "2-digit",
  day: "2-digit",
});

// The calendar date in Oslo, as `(timestamp AT TIME ZONE 'Europe/Oslo')::date` gives it.
export const osloDate = (iso: string | undefined) => (iso ? OSLO_DATE.format(new Date(iso)) : "");

const HEADERS = [
  "Tingrett",
  "Saksnummer",
  "Saks-ID",
  "Opprettet",
  "Første arving mottatt",
  "Skifteerklæring opprettet",
  "Skiftefrist",
];

/**
 * One row per estate, sorted by district court. The sort is stable, so within a court the
 * estates keep the server's order: longest open first.
 */
export const buildOpenEstatesCsv = (estates: Estate[]) => {
  const sorted = [...estates].sort((a, b) =>
    (a.districtCourtName ?? "").localeCompare(b.districtCourtName ?? "", "nb"),
  );

  return toCsv([
    HEADERS,
    ...sorted.map((estate) => [
      estate.districtCourtName ?? "",
      estate.caseNumber ?? "",
      estate.caseId ?? "",
      osloDate(estate.created),
      osloDate(estate.firstHeirReceived),
      osloDate(estate.delarationCreated),
      osloDate(estate.probateDeadline),
    ]),
  ]);
};

// `day` is the yyyy-mm-dd the estates were open at.
export const openEstatesFileName = (day: string) => `apne-skifteerklaeringer_${day}.csv`;
