import { useEffect, useState } from 'react'
import { fetchRun, type SavedRun } from '../api'
import { formatLongDay } from '../dates'
import { plural } from '../format'
import { buildRunSheet } from '../sheet'
import { describe } from '../usePlanner'

interface Props {
  runId: string
  routeNumber: number
  onBack: () => void
}

/**
 * One route of a saved run, set out for the driver: where to be and when, who gets on and
 * what they need. It is made for a phone, and opens from a link, so it has no planner around it.
 */
export default function RunSheet({ runId, routeNumber, onBack }: Props) {
  const storageKey = `run-sheet:${runId}:${routeNumber}`
  const [run, setRun] = useState<SavedRun | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [done, setDone] = useState<number[]>(() => readTicks(storageKey))

  useEffect(() => {
    const controller = new AbortController()
    fetchRun(runId, controller.signal)
      .then(setRun)
      .catch((cause: unknown) => {
        if (!controller.signal.aborted) setError(describe(cause))
      })
    return () => controller.abort()
  }, [runId])

  function toggle(index: number) {
    const next = done.includes(index) ? done.filter((item) => item !== index) : [...done, index]
    setDone(next)
    writeTicks(storageKey, next)
  }

  const sheet = run ? buildRunSheet(run, routeNumber) : null

  if (!sheet) {
    return (
      <div className="sheet">
        <header className="masthead">
          <h1>Route {routeNumber}</h1>
          <p>Driver’s run sheet</p>
        </header>
        <section className="section">
          {error && (
            <p className="alert" role="alert">
              {error}
            </p>
          )}
          {!error && !run && <p className="hint">Loading the run sheet</p>}
          {run && <p>“{run.name}” has no route {routeNumber}. It may have been planned again since this link was made.</p>}
          <p className="sheet-foot">
            <button type="button" className="link" onClick={onBack}>
              Go to the planner
            </button>
          </p>
        </section>
      </div>
    )
  }

  return (
    <div className="sheet">
      <header className="masthead">
        <h1>Route {sheet.routeNumber}</h1>
        <p>
          {sheet.date ? formatLongDay(sheet.date) : 'Any school day'}
          <br />
          {sheet.vehicle}, {sheet.vehicleId}
        </p>
        <p className="notice">Every pupil, address and price here is made up.</p>
      </header>

      <section className="section">
        <p className="sheet-summary">
          Leave the depot at <strong>{sheet.leaves}</strong>. {plural(sheet.pupils, 'pupil')} to{' '}
          {plural(sheet.schools, 'school')}, back at <strong>{sheet.back}</strong>.
        </p>
        {sheet.timesAreEstimates && (
          <p className="caveat">
            These times are estimates. The plan was made without real road times, so the roads may take longer.
          </p>
        )}
        <p className="sheet-progress" role="status">
          {done.length} of {sheet.stops.length} stops done
        </p>
      </section>

      <ol className="sheet-stops">
        {sheet.stops.map((stop, index) => (
          <li key={index} className={done.includes(index) ? 'sheet-stop done' : 'sheet-stop'}>
            <time>{stop.time}</time>
            <div className="sheet-stop-text">
              <strong>{stop.title}</strong>
              <span>{stop.detail}</span>
              {stop.needs.length > 0 && (
                <ul className="needs">
                  {stop.needs.map((need) => (
                    <li key={need}>{need}</li>
                  ))}
                </ul>
              )}
            </div>
            <label className="tick">
              <input
                type="checkbox"
                checked={done.includes(index)}
                aria-label={`${stop.title}, ${stop.time}: done`}
                onChange={() => toggle(index)}
              />
              <span aria-hidden="true">Done</span>
            </label>
          </li>
        ))}
      </ol>

      <p className="sheet-foot">
        From the saved run “{sheet.runName}”.{' '}
        <button type="button" className="link" onClick={onBack}>
          Go to the planner
        </button>
      </p>
    </div>
  )
}

// Ticks are kept on the phone they were made on, so a reload does not lose the driver's place.
// Storage can be missing or full, and a run sheet must still open, so every use is guarded.

function readTicks(key: string): number[] {
  try {
    const stored: unknown = JSON.parse(window.localStorage.getItem(key) ?? '[]')
    return Array.isArray(stored) ? stored.filter((item): item is number => Number.isInteger(item)) : []
  } catch {
    return []
  }
}

function writeTicks(key: string, ticks: number[]) {
  try {
    window.localStorage.setItem(key, JSON.stringify(ticks))
  } catch {
    // The ticks still work for as long as the page is open.
  }
}
