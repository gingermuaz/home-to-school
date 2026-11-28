import type { PlanResult } from '../api'
import { formatNumber, formatPounds, formatRoundPounds, plural } from '../format'

interface Row {
  label: string
  alone: number
  shared: number
  format: (value: number) => string
}

/** Compares the shared plan with every pupil travelling alone, one measure per row. */
export default function Comparison({ result }: { result: PlanResult }) {
  const s = result.summary
  const vehiclesSaved = s.baselineVehicles - s.vehiclesUsed

  const rows: Row[] = [
    { label: 'Vehicles on the road', alone: s.baselineVehicles, shared: s.vehiclesUsed, format: formatNumber },
    { label: 'Cost per school day', alone: s.baselineDailyCost, shared: s.dailyCost, format: formatPounds },
    { label: 'Morning mileage', alone: s.baselineDistanceKm, shared: s.distanceKm, format: (v) => `${formatNumber(v)} km` },
    { label: 'Average time on board', alone: s.baselineAverageRideMinutes, shared: s.averageRideMinutes, format: (v) => `${formatNumber(v)} min` },
  ]

  return (
    <section className="section" aria-labelledby="comparison-heading">
      <h2 id="comparison-heading">Sharing compared with travelling alone</h2>

      <p className="headline">
        Sharing takes {plural(vehiclesSaved, 'vehicle')} off the road and saves {formatPounds(s.dailySaving)} a day,
        about {formatRoundPounds(s.annualSaving)} over a school year.
      </p>

      <ul className="legend" aria-label="Key">
        <li>
          <span className="swatch alone" /> Every pupil alone
        </li>
        <li>
          <span className="swatch shared" /> Shared plan
        </li>
      </ul>

      <dl className="bars">
        {rows.map((row) => {
          const max = Math.max(row.alone, row.shared, 1)
          return (
            <div className="bar-row" key={row.label}>
              <dt>{row.label}</dt>
              <dd title={`Every pupil alone: ${row.format(row.alone)}`}>
                <span className="bar alone" style={{ width: `${(row.alone / max) * 100}%` }} />
                <span className="bar-value">{row.format(row.alone)}</span>
              </dd>
              <dd title={`Shared plan: ${row.format(row.shared)}`}>
                <span className="bar shared" style={{ width: `${(row.shared / max) * 100}%` }} />
                <span className="bar-value">{row.format(row.shared)}</span>
              </dd>
            </div>
          )
        })}
      </dl>

      <p className="caveat">
        The longest shared ride is {s.longestRideMinutes} minutes. "Every pupil alone" is a worst case used as a
        yardstick. Councils already share many runs, so real savings will be smaller.
      </p>

      {result.travelSource !== 'OSRM' && (
        <p className="caveat">
          Travel times are a {result.travelSource}, not real roads. Connect a routing server for accurate figures.
        </p>
      )}

      {result.warnings.length > 0 && (
        <ul className="warnings">
          {result.warnings.map((warning) => (
            <li key={warning}>{warning}</li>
          ))}
        </ul>
      )}

      {result.plan.unassignedPupilIds.length > 0 && (
        <p className="alert" role="alert">
          Not planned: {result.plan.unassignedPupilIds.join(', ')}. The comparison above leaves these pupils out.
        </p>
      )}

      {result.validationIssues.length > 0 && (
        <div className="alert" role="alert">
          <p>This plan breaks a rule and should not be used:</p>
          <ul>
            {result.validationIssues.map((issue) => (
              <li key={issue}>{issue}</li>
            ))}
          </ul>
        </div>
      )}
    </section>
  )
}
