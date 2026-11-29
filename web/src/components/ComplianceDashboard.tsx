import { useEffect, useRef, useState } from 'react'
import {
  fetchComplianceReport,
  severity,
  statusGlyph,
  statusLabel,
  type CheckStatus,
  type ComplianceReport,
  type ComplianceStatus,
  type VehicleComplianceReport,
} from '../compliance'

const today = () => new Date().toISOString().slice(0, 10)

export default function ComplianceDashboard() {
  const [vehicles, setVehicles] = useState(20)
  const [asOf, setAsOf] = useState(today())
  const [warnWithinDays, setWarnWithinDays] = useState(30)
  const [report, setReport] = useState<ComplianceReport | null>(null)
  const [error, setError] = useState<string | null>(null)
  const request = useRef<AbortController | null>(null)

  useEffect(() => {
    request.current?.abort()
    const controller = new AbortController()
    request.current = controller

    fetchComplianceReport({ vehicles, seed: 42, asOf, warnWithinDays }, controller.signal)
      .then((data) => {
        if (controller.signal.aborted) return
        setReport(data)
        setError(null)
      })
      .catch((cause: unknown) => {
        if (controller.signal.aborted) return
        setReport(null)
        setError(cause instanceof TypeError ? 'Could not reach the API on port 5080.' : (cause as Error).message)
      })

    return () => controller.abort()
  }, [vehicles, asOf, warnWithinDays])

  const needsAttention = report
    ? [...report.vehicles]
        .filter((v) => v.overall !== 'Valid')
        .sort((a, b) => severity[a.overall] - severity[b.overall] || soonest(a) - soonest(b))
    : []

  return (
    <div className="compliance">
      <header className="masthead">
        <p>Keeps every vehicle and its crew road- and safeguarding-legal: MOT, insurance, tax, lift inspections, licences and DBS.</p>
        <p className="notice">Every vehicle, date and check here is made up.</p>
      </header>

      <section className="section" aria-label="Controls">
        <div className="fields">
          <label>
            Fleet size
            <input
              type="number"
              min={1}
              max={100}
              value={Number.isNaN(vehicles) ? '' : vehicles}
              onChange={(event) => setVehicles(event.target.valueAsNumber)}
            />
          </label>
          <label>
            As of
            <input type="date" value={asOf} onChange={(event) => setAsOf(event.target.value || today())} />
          </label>
          <label>
            Warn within
            <select value={warnWithinDays} onChange={(event) => setWarnWithinDays(Number(event.target.value))}>
              {[14, 30, 60, 90].map((days) => (
                <option key={days} value={days}>
                  {days} days
                </option>
              ))}
            </select>
          </label>
        </div>
      </section>

      {error && (
        <p className="alert" role="alert">
          {error}
        </p>
      )}

      {report && (
        <>
          <section className="section" aria-label="Summary">
            <ul className="tiles">
              <Tile status="Valid" count={report.valid} label="In date" />
              <Tile status="ExpiringSoon" count={report.expiringSoon} label="Expiring soon" />
              <Tile status="NotRecorded" count={report.notFullyRecorded} label="Records incomplete" />
              <Tile status="Expired" count={report.expired} label="Out of compliance" />
            </ul>
            {report.unusable > 0 ? (
              <p className="caveat">
                {report.unusable === 1 ? '1 vehicle is' : `${report.unusable} vehicles are`} out of compliance on{' '}
                {formatDate(report.asOf)} and would be kept out of planning for that day.
              </p>
            ) : (
              <p className="caveat">Every vehicle is road-legal on {formatDate(report.asOf)}.</p>
            )}
          </section>

          <section className="section" aria-labelledby="attention-heading">
            <h2 id="attention-heading">Needs attention</h2>
            {needsAttention.length === 0 ? (
              <p className="field-help">Nothing to chase. Every check is in date.</p>
            ) : (
              <ul className="attention">
                {needsAttention.map((vehicle) => (
                  <li key={vehicle.vehicleId}>
                    <StatusChip status={vehicle.overall} />
                    <span className="attention-name">
                      <strong>{vehicle.vehicleId}</strong>
                      <span>{vehicle.vehicleType}</span>
                    </span>
                    <span className="attention-issues">
                      {vehicle.checks
                        .filter((check) => check.status !== 'Valid')
                        .map((check) => (
                          <span key={check.kind} className={`issue ${classOf(check.status)}`}>
                            {check.label}: {describeCheck(check)}
                          </span>
                        ))}
                    </span>
                  </li>
                ))}
              </ul>
            )}
          </section>

          <section className="section" aria-labelledby="fleet-heading">
            <h2 id="fleet-heading">Whole fleet</h2>
            <table className="fleet">
              <thead>
                <tr>
                  <th scope="col">Vehicle</th>
                  <th scope="col">Type</th>
                  <th scope="col">Status</th>
                  <th scope="col">Earliest to lapse</th>
                </tr>
              </thead>
              <tbody>
                {report.vehicles.map((vehicle) => {
                  const next = earliest(vehicle)
                  return (
                    <tr key={vehicle.vehicleId}>
                      <td>{vehicle.vehicleId}</td>
                      <td>{vehicle.vehicleType}</td>
                      <td>
                        <StatusChip status={vehicle.overall} />
                      </td>
                      <td>{next ? `${next.label} (${describeCheck(next)})` : '—'}</td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </section>
        </>
      )}
    </div>
  )
}

function Tile({ status, count, label }: { status: ComplianceStatus; count: number; label: string }) {
  return (
    <li className={`tile ${classOf(status)}`}>
      <span className="tile-count">{count}</span>
      <span className="tile-label">
        <span aria-hidden="true" className="tile-glyph">
          {statusGlyph[status]}
        </span>
        {label}
      </span>
    </li>
  )
}

function StatusChip({ status }: { status: ComplianceStatus }) {
  return (
    <span className={`chip ${classOf(status)}`}>
      <span aria-hidden="true">{statusGlyph[status]}</span> {statusLabel[status]}
    </span>
  )
}

const classOf = (status: ComplianceStatus) =>
  ({ Valid: 'ok', ExpiringSoon: 'warn', Expired: 'bad', NotRecorded: 'unknown' })[status]

/** The soonest-to-lapse recorded check on a vehicle, for sorting and the table. */
function earliest(vehicle: VehicleComplianceReport): CheckStatus | null {
  const recorded = vehicle.checks.filter((check) => check.daysRemaining !== null)
  if (recorded.length === 0) return null
  return recorded.reduce((soonest, check) => (check.daysRemaining! < soonest.daysRemaining! ? check : soonest))
}

const soonest = (vehicle: VehicleComplianceReport) => earliest(vehicle)?.daysRemaining ?? Number.MAX_SAFE_INTEGER

function describeCheck(check: CheckStatus): string {
  if (check.status === 'NotRecorded' || check.daysRemaining === null) return 'not recorded'
  if (check.daysRemaining < 0) return `lapsed ${-check.daysRemaining} days ago`
  if (check.daysRemaining === 0) return 'lapses today'
  return `${check.daysRemaining} days left`
}

const formatDate = (iso: string) =>
  new Date(`${iso}T00:00:00`).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' })
