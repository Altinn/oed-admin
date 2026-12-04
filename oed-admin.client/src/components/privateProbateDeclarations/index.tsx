import { useState } from "react";
import { Heading, Paragraph, Table, Tag } from "@digdir/designsystemet-react";
import {
  usePrivateProbateDeclarationsQuery,
  type PrivateProbateCounts,
  type PrivateProbateMonth,
} from "../../queries/statisticsQueries";
import { DateRangePicker, Panel, QueryState, Tile, Tiles } from "../statistics/panels";
import {
  MUTED,
  PROVISIONAL_MONTHS,
  formatCount,
  formatMonth,
  formatPercent,
  numCellStyle,
  todayUtc,
  type DayRange,
} from "../statistics/statsFormat";

// The day before dd-private-probate ("Ett skjema pr arving") was released on 28 September 2026.
const RELEASE_FLOOR = "2026-09-27";

const share = (count: number, of: number) => formatPercent(of === 0 ? 0 : (100 * count) / of);

function Summary({ total }: { total: PrivateProbateCounts }) {
  return (
    <Tiles>
      <Tile label="Bo med privat skifte" value={formatCount(total.estates)} />
      <Tile
        label="Sendt via dd-private-probate"
        value={formatCount(total.submitted)}
        note={`${share(total.submitted, total.estates)} av alle bo med privat skifte`}
      />
      <Tile
        label="Med OED_M i databasen"
        value={formatCount(total.withModel)}
        note={`${share(total.withModel, total.estates)} av boene`}
      />
      <Tile
        label="Andel av bo med OED_M i databasen"
        value={share(total.submitted, total.withModel)}
        note="Sendt via dd-private-probate"
      />
    </Tiles>
  );
}

function Months({ months }: { months: PrivateProbateMonth[] }) {
  const provisional = new Set(months.slice(-PROVISIONAL_MONTHS).map((month) => month.month));

  return (
    <Panel
      title="Per måned"
      subtitle="Bo med privat skifte etter måneden de ble opprettet. Andelene i parentes er av alle bo i måneden."
    >
      <div style={{ overflowX: "auto" }}>
        <Table data-size="sm" style={{ width: "100%" }}>
          <Table.Head>
            <Table.Row>
              <Table.HeaderCell>Måned (UTC)</Table.HeaderCell>
              <Table.HeaderCell style={{ textAlign: "right" }}>Bo</Table.HeaderCell>
              <Table.HeaderCell style={{ textAlign: "right" }}>Med OED_M i databasen</Table.HeaderCell>
              <Table.HeaderCell style={{ textAlign: "right" }}>Sendt via dd-private-probate</Table.HeaderCell>
            </Table.Row>
          </Table.Head>
          <Table.Body>
            {[...months].reverse().map((month) => (
              <Table.Row key={month.month}>
                <Table.Cell>
                  {formatMonth(month.month)}
                  {provisional.has(month.month) && (
                    <Tag data-color="neutral" data-size="sm" style={{ marginLeft: "0.5em" }}>
                      foreløpig
                    </Tag>
                  )}
                </Table.Cell>
                <Table.Cell style={numCellStyle}>{formatCount(month.estates)}</Table.Cell>
                <Table.Cell style={{ ...numCellStyle, whiteSpace: "nowrap" }}>
                  {formatCount(month.withModel)}{" "}
                  <span style={{ color: MUTED }}>({share(month.withModel, month.estates)})</span>
                </Table.Cell>
                <Table.Cell style={{ ...numCellStyle, whiteSpace: "nowrap" }}>
                  {formatCount(month.submitted)}{" "}
                  <span style={{ color: MUTED }}>({share(month.submitted, month.estates)})</span>
                </Table.Cell>
              </Table.Row>
            ))}
          </Table.Body>
        </Table>
      </div>
    </Panel>
  );
}

export default function PrivateProbateDeclarations() {
  const [range, setRange] = useState<DayRange>(() => ({ from: RELEASE_FLOOR, to: todayUtc() }));
  const { data, isLoading, error, isPlaceholderData } = usePrivateProbateDeclarationsQuery(range);

  return (
    <>
      <Heading level={2} data-size="xl">
        Privat skifte via DD
      </Heading>
      <Paragraph data-size="sm" style={{ marginBottom: "var(--ds-size-3)" }}>
        Andelen bo opprettet i perioden med resultat PRIVAT_SKIFTE* der minst én arving har sendt inn
        skifteerklæringen via dd-private-probate. Skifteerklæringer fra V1 er ikke med. Innsendingen ligger i OED_M,
        som bare kan leses for bo som har den i databasen; for de andre vet vi ikke om en arving har sendt inn. Andelen
        av alle bo er derfor et minimum, og andelen av bo med OED_M i databasen gjelder bare dem.
      </Paragraph>
      <DateRangePicker value={range} onChange={setRange} />
      <div style={{ opacity: isPlaceholderData ? 0.5 : 1, transition: "opacity 150ms" }} aria-busy={isPlaceholderData}>
        <QueryState
          data={data}
          isLoading={isLoading}
          error={error}
          isEmpty={(d) => d.months.length === 0}
          loadingLabel="Henter skifteerklæringer for privat skifte"
        >
          {(d) => (
            <>
              <Summary total={d.total} />
              <Months months={d.months} />
            </>
          )}
        </QueryState>
      </div>
    </>
  );
}
