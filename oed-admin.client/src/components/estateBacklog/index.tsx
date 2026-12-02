import { useState, type ReactNode } from "react";
import { Button, Heading, Paragraph, Skeleton, Table, ToggleGroup, ValidationMessage } from "@digdir/designsystemet-react";
import {
  fetchAllOpenDeclarationEstates,
  useEstateBacklogQuery,
  type BacklogRange,
  type BacklogResolution,
  type EstateBacklogPoint,
} from "../../queries/statisticsQueries";
import { LineChart, type LineChartMarker, type LineChartPoint } from "../charts";
import { trendColor, trendKind } from "../charts/chartUtils";
import { ChartPanel, DateRangePicker } from "../statistics/panels";
import { addDays, todayUtc, type DayRange } from "../statistics/statsFormat";
import OpenEstates from "./OpenEstates";
import { buildOpenEstatesCsv, openEstatesFileName, osloDate } from "./exportOpenEstates";
import { downloadCsv } from "../estateCount/exportCsv";

const MONTH_FORMAT = new Intl.DateTimeFormat("nb-NO", { month: "short", year: "2-digit", timeZone: "UTC" });

// ISO 8601 week number of a UTC date (the week containing the Thursday decides the year).
function isoWeek(date: Date): number {
  const thursday = new Date(Date.UTC(date.getUTCFullYear(), date.getUTCMonth(), date.getUTCDate()));
  thursday.setUTCDate(thursday.getUTCDate() + 4 - (thursday.getUTCDay() || 7));
  const yearStart = Date.UTC(thursday.getUTCFullYear(), 0, 1);
  return Math.ceil(((thursday.getTime() - yearStart) / 86_400_000 + 1) / 7);
}

function formatPeriod(periodStart: string, resolution: BacklogResolution): string {
  const date = new Date(`${periodStart}T00:00:00Z`);
  switch (resolution) {
    case "Day": {
      const [year, month, day] = periodStart.split("-");
      return `${day}.${month}.${year.slice(2)}`;
    }
    case "Week":
      return `uke ${isoWeek(date)}`;
    case "Month":
      return MONTH_FORMAT.format(date);
  }
}

function toChartPoints(points: EstateBacklogPoint[], resolution: BacklogResolution): LineChartPoint[] {
  return points.map((point) => ({ label: formatPeriod(point.periodStart, resolution), value: point.ongoing }));
}

const RELEASES = [{ at: Date.parse("2026-09-28T10:00:00Z"), label: "Ett skjema pr arving" }];

// Exclusive end of the period starting at `periodStart`, in epoch ms.
function periodEnd(periodStart: string, resolution: BacklogResolution): number {
  const date = new Date(`${periodStart}T00:00:00Z`);
  switch (resolution) {
    case "Day":
      date.setUTCDate(date.getUTCDate() + 1);
      break;
    case "Week":
      date.setUTCDate(date.getUTCDate() + 7);
      break;
    case "Month":
      date.setUTCMonth(date.getUTCMonth() + 1);
      break;
  }
  return date.getTime();
}

// Each point is the count at the end of its period, so a release is placed by interpolating
// between period ends. Releases outside the plotted span come out of range and the chart drops them.
function toReleaseMarkers(points: EstateBacklogPoint[], resolution: BacklogResolution): LineChartMarker[] {
  const ends = points.map((point) => periodEnd(point.periodStart, resolution));
  return RELEASES.flatMap(({ at, label }) => {
    const next = ends.findIndex((end) => end >= at);
    if (next <= 0) return [];
    const position = next - 1 + (at - ends[next - 1]) / (ends[next] - ends[next - 1]);
    return [{ position, label }];
  });
}

function Headline({ points, resolution, label }: { points: EstateBacklogPoint[]; resolution: BacklogResolution; label: string }) {
  const last = points[points.length - 1].ongoing;

  // With a single point there is no earlier value to compare against, so only the current count
  // is shown.
  let change: ReactNode = null;
  if (points.length >= 2) {
    const first = points[0].ongoing;
    const delta = last - first;
    // A shrinking backlog is the good direction.
    const color = trendColor(trendKind(first, last, "lower"));
    const sign = delta > 0 ? "+" : "";
    change = (
      <span style={{ color }}>
        {" "}
        ({sign}
        {delta.toLocaleString("nb-NO")} siden {formatPeriod(points[0].periodStart, resolution)})
      </span>
    );
  }

  return (
    <Paragraph data-size="lg" style={{ marginBottom: "var(--ds-size-3)" }}>
      {label}: <strong>{last.toLocaleString("nb-NO")}</strong>
      {change}
    </Paragraph>
  );
}

// Downloads the estates open at the end of `periodEnd` (a yyyy-mm-dd UTC day), or now when it is
// undefined. Every page read is an audited lookup, as with "Vis bo".
function ExportButton({ periodEnd }: { periodEnd?: string }) {
  const [exporting, setExporting] = useState(false);
  const [error, setError] = useState<string>();

  const exportEstates = async () => {
    setExporting(true);
    setError(undefined);
    try {
      // "Now" is fixed once, so every page is read at the same moment.
      const now = new Date().toISOString();
      const to = periodEnd ? `${addDays(periodEnd, 1)}T00:00:00Z` : now;
      const estates = await fetchAllOpenDeclarationEstates(to);
      downloadCsv(openEstatesFileName(periodEnd ?? osloDate(now)), buildOpenEstatesCsv(estates));
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setExporting(false);
    }
  };

  return (
    <>
      <Button variant="secondary" onClick={exportEstates} disabled={exporting}>
        {exporting ? "Eksporterer..." : "Eksporter bo"}
      </Button>
      {error && <ValidationMessage>Eksporten feilet: {error}</ValidationMessage>}
    </>
  );
}

export default function EstateBacklog() {
  const [resolution, setResolution] = useState<BacklogResolution>("Day");
  const [range, setRange] = useState<BacklogRange>("90d");
  const [custom, setCustom] = useState<DayRange>(() => ({ from: addDays(todayUtc(), -90), to: todayUtc() }));
  const { data, isLoading, error, isPlaceholderData } = useEstateBacklogQuery(resolution, range, custom);
  const showsPeriodEnd = range === "custom" && custom.to < todayUtc();
  // The estates are personal data and every page of them is an audited lookup, so they are only
  // fetched on request.
  const [showEstates, setShowEstates] = useState(false);

  let content: ReactNode;
  if (isLoading) {
    content = <Skeleton variant="rectangle" aria-label="Henter åpne skifteerklæringer" style={{ height: "18rem" }} />;
  } else if (error) {
    content = <ValidationMessage>Det oppstod en feil under henting av statistikken: {error.message}</ValidationMessage>;
  } else if (!data || data.points.length === 0) {
    content = <Paragraph>Ingen data.</Paragraph>;
  } else {
    // Dimmed while a toggle change is refetching, so the previous (stale) numbers and chart don't
    // read as current.
    content = (
      <div style={{ opacity: isPlaceholderData ? 0.5 : 1, transition: "opacity 150ms" }} aria-busy={isPlaceholderData}>
        <Headline
          points={data.points}
          resolution={resolution}
          // A custom period that ends before today shows the count at its end, not the count now.
          label={showsPeriodEnd ? "Åpne ved periodens slutt" : "Åpne nå"}
        />
        <ChartPanel
          title="Åpne skifteerklæringer over tid"
          chart={
            <LineChart
              points={toChartPoints(data.points, resolution)}
              markers={toReleaseMarkers(data.points, resolution)}
              ariaLabel="Antall åpne skifteerklæringer over tid"
            />
          }
          table={
            <Table data-size="sm" style={{ width: "100%" }}>
              <Table.Head>
                <Table.Row>
                  <Table.HeaderCell>Periode (UTC)</Table.HeaderCell>
                  <Table.HeaderCell style={{ textAlign: "right" }}>Åpne ved periodens slutt</Table.HeaderCell>
                </Table.Row>
              </Table.Head>
              <Table.Body>
                {/* Newest first, as in the other statistics tables. */}
                {[...data.points].reverse().map((point) => (
                  <Table.Row key={point.periodStart}>
                    <Table.Cell>{formatPeriod(point.periodStart, resolution)}</Table.Cell>
                    <Table.Cell style={{ textAlign: "right", fontVariantNumeric: "tabular-nums" }}>
                      {point.ongoing.toLocaleString("nb-NO")}
                    </Table.Cell>
                  </Table.Row>
                ))}
              </Table.Body>
            </Table>
          }
        />
      </div>
    );
  }

  return (
    <>
      <Heading level={2} data-size="xl">
        Åpne skifteerklæringer
      </Heading>
      <Paragraph data-size="sm" style={{ marginBottom: "var(--ds-size-3)" }}>
        En skifteerklæring regnes som åpen fra den er opprettet til den er sendt inn eller skifteattesten er utstedt. Tallene gjelder kun oed-declarations, ikke skifteerklæringer i den nye subappen.
        Kansellerte og feilførte saker er holdt utenfor. Periodene er i UTC, og hvert punkt viser antallet
        ved slutten av perioden. Tall fra før juni 2025 er ufullstendige, fordi tabellen ble innført da.
      </Paragraph>
      <div style={{ display: "flex", flexWrap: "wrap", gap: "var(--ds-size-4)", marginBottom: "var(--ds-size-3)" }}>
        <ToggleGroup
          data-size="sm"
          data-toggle-group="Oppløsning"
          value={resolution}
          onChange={(value) => setResolution(value as BacklogResolution)}
        >
          <ToggleGroup.Item value="Day">Dag</ToggleGroup.Item>
          <ToggleGroup.Item value="Week">Uke</ToggleGroup.Item>
          <ToggleGroup.Item value="Month">Måned</ToggleGroup.Item>
        </ToggleGroup>
        <ToggleGroup
          data-size="sm"
          data-toggle-group="Periode"
          value={range}
          onChange={(value) => setRange(value as BacklogRange)}
        >
          <ToggleGroup.Item value="30d">30 dager</ToggleGroup.Item>
          <ToggleGroup.Item value="90d">90 dager</ToggleGroup.Item>
          <ToggleGroup.Item value="1y">1 år</ToggleGroup.Item>
          <ToggleGroup.Item value="sep27">Fra 27. sep</ToggleGroup.Item>
          <ToggleGroup.Item value="all">Alt</ToggleGroup.Item>
          <ToggleGroup.Item value="custom">Velg periode</ToggleGroup.Item>
        </ToggleGroup>
      </div>
      {range === "custom" && <DateRangePicker value={custom} onChange={setCustom} />}
      {content}
      {/* Follows the headline: open at the end of a custom period that ends before today, else open now. */}
      <div style={{ display: "flex", flexWrap: "wrap", gap: "var(--ds-size-4)", marginTop: "var(--ds-size-6)" }}>
        {!showEstates && (
          <Button variant="secondary" onClick={() => setShowEstates(true)}>
            Vis bo
          </Button>
        )}
        <ExportButton periodEnd={showsPeriodEnd ? custom.to : undefined} />
      </div>
      {showEstates && <OpenEstates to={showsPeriodEnd ? `${addDays(custom.to, 1)}T00:00:00Z` : undefined} />}
    </>
  );
}
