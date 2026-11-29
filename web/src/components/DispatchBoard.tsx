import { useEffect, useState, type CSSProperties } from 'react'
import { fetchProgress, type RouteStatus, type RunProgress } from '../api'
import { formatLongDay } from '../dates'
import { formatClock, formatTime, plural } from '../format'
import DriverLink from './DriverLink'
import { describe } from '../usePlanner'

interface Props {
  runId: string
}

/** How often the board asks the API again, in seconds. */
const refreshSeconds = 5

// Each status is told apart by its mark and its words, not by colour alone.
const statuses: Record<RouteStatus, { label: string; mark: string; className: string }> = {
  NotStarted: { label: 'Not started', mark: '○', className: 'unknown' },
  OnTheRoad: { label: 'On the road', mark: '●', className: 'on-road' },
  Finished: { label: 'Finished', mark: '✓', className: 'ok' },
}

/**
 * Every route of a saved run and how far it has got, for the office. Progress is
 * what drivers have marked as done on their run sheets, so the board asks again
 * every few seconds while it is open.
 */
export default function DispatchBoard({ runId }: Props) {
  const [progress, setProgress] = useState<RunProgress | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [checkedAt, setCheckedAt] = useState<Date | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    let timer: number | undefined

    // One request at a time: the next is asked for only once this one has come back.
    const load = () =>
      fetchProgress(runId, controller.signal)
        .then((report) => {
          setProgress(report)
          setError(null)
          setCheckedAt(new Date())
        })
        .catch((cause: unknown) => {
          if (!controller.signal.aborted) setError(describe(cause))
        })
        .finally(() => {
          if (!controller.signal.aborted) timer = window.setTimeout(load, refreshSeconds * 1000)
        })

    void load()
    return () => {
      controller.abort()
      window.clearTimeout(timer)
    }
  }, [runId])

  return (
    <div className="page">
      <header className="masthead">
        <h1>{progress ? progress.name : 'Progress'}</h1>
        {progress && <p>{progress.serviceDate ? formatLongDay(progress.serviceDate) : 'Planned without a date'}</p>}
        <p className="notice">Every pupil, address and price here is made up.</p>
      </header>

      {error && (
        <p className="alert" role="alert">
          {error}
        </p>
      )}

      {!progress && !error && <p className="hint">Loading progress</p>}

      {progress && (
        <section className="section" aria-labelledby="board-heading">
          <h2 id="board-heading">
            {plural(progress.routes.length, 'route')}: {progress.routesFinished} finished, {progress.routesOnTheRoad} on
            the road, {progress.routesNotStarted} not started
          </h2>
          <p className="caveat">
            Progress is what drivers have marked as done on their run sheets. The times are the planned ones: nothing
            here knows where a vehicle is, or whether it is running late.
          </p>
          {checkedAt && (
            <p className="field-help">
              Checked at {formatClock(checkedAt)}, and again every {refreshSeconds} seconds.
            </p>
          )}

          <div className="board-head" aria-hidden="true">
            <span>Route</span>
            <span>Progress</span>
            <span>Next stop</span>
          </div>

          <ul className="board">
            {progress.routes.map((route) => {
              const status = statuses[route.status]
              return (
                <li key={route.number} className="board-route">
                  <div className="board-name">
                    <strong>Route {route.number}</strong>
                    {route.driverName && (
                      <span className="board-driver">
                        {route.driverName} · call sign {route.callSign}
                      </span>
                    )}
                    <span>
                      {route.vehicleType}
                      {route.hasPassengerAssistant ? ' with assistant' : ''}, {route.vehicleId}
                    </span>
                  </div>

                  <div className="board-progress">
                    <span className={`chip ${status.className}`}>
                      <span aria-hidden="true">{status.mark}</span> {status.label}
                    </span>
                    <span className="board-count">
                      {route.stopsDone} of {route.stops} stops
                    </span>
                    <span className="meter" aria-hidden="true">
                      <span style={{ '--done': route.stops === 0 ? 0 : route.stopsDone / route.stops } as CSSProperties} />
                    </span>
                  </div>

                  <div className="board-next">
                    {route.next ? (
                      <>
                        <strong>{formatTime(route.next.plannedTime)}</strong> {route.next.label}
                      </>
                    ) : (
                      'All stops done'
                    )}
                    {route.lastDoneAtUtc && <span>Last marked at {formatClock(new Date(route.lastDoneAtUtc))}</span>}
                  </div>

                  <DriverLink runId={progress.runId} routeNumber={route.number} compact />
                </li>
              )
            })}
          </ul>
        </section>
      )}
    </div>
  )
}
