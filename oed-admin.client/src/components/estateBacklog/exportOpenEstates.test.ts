import { describe, expect, it } from "vitest";
import type { Estate } from "../../types/IEstate";
import { buildOpenEstatesCsv, osloDate } from "./exportOpenEstates";

const estate = (overrides: Partial<Estate>): Estate => ({
  id: "id",
  deceasedNin: "",
  deceasedPartyId: 0,
  deceasedName: "",
  dateOfDeath: "2026-01-01",
  instanceId: "",
  status: "DeclarationCreated",
  created: "2026-01-01T12:00:00Z",
  ...overrides,
});

// Written as a char code: a literal BOM in source trips no-irregular-whitespace.
const BOM = String.fromCharCode(0xfeff);

const lines = (csv: string) => csv.replace(BOM, "").trimEnd().split("\r\n");

describe("osloDate", () => {
  it("gives the calendar date in Oslo, not UTC", () => {
    // 22:30 UTC on 30 June is 00:30 on 1 July in Oslo (summer time).
    expect(osloDate("2026-06-30T22:30:00Z")).toBe("2026-07-01");
    // 23:30 UTC on 31 December is 00:30 on 1 January in Oslo (winter time).
    expect(osloDate("2026-12-31T23:30:00Z")).toBe("2027-01-01");
  });

  it("is empty for a missing timestamp", () => {
    expect(osloDate(undefined)).toBe("");
  });
});

describe("buildOpenEstatesCsv", () => {
  it("writes the headers and one row per estate, sorted by district court", () => {
    const csv = buildOpenEstatesCsv([
      estate({ districtCourtName: "Vestfold tingrett", caseNumber: "26-1", caseId: "a" }),
      estate({
        districtCourtName: "Agder tingrett",
        caseNumber: "26-2",
        caseId: "b",
        created: "2026-03-01T10:00:00Z",
        firstHeirReceived: "2026-03-02T10:00:00Z",
        delarationCreated: "2026-03-03T10:00:00Z",
        probateDeadline: "2026-09-01T10:00:00Z",
      }),
    ]);

    expect(csv.startsWith(BOM)).toBe(true);
    expect(lines(csv)).toEqual([
      "Tingrett;Saksnummer;Saks-ID;Opprettet;Første arving mottatt;Skifteerklæring opprettet;Skiftefrist",
      "Agder tingrett;26-2;b;2026-03-01;2026-03-02;2026-03-03;2026-09-01",
      "Vestfold tingrett;26-1;a;2026-01-01;;;",
    ]);
  });

  it("sorts with Norwegian collation and keeps the server order within a court", () => {
    const csv = buildOpenEstatesCsv([
      estate({ districtCourtName: "Øst tingrett", caseNumber: "1" }),
      estate({ districtCourtName: "Agder tingrett", caseNumber: "2" }),
      estate({ districtCourtName: "Agder tingrett", caseNumber: "3" }),
      estate({ districtCourtName: "Åsen tingrett", caseNumber: "4" }),
    ]);

    expect(lines(csv).slice(1).map((line) => line.split(";")[1])).toEqual(["2", "3", "1", "4"]);
  });
});
