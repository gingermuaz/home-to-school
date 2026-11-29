import { useEffect, useState } from 'react'
import { fetchProgress, fetchRun, setStopDone, type SavedRun } from '../api'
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
 * Marking a stop as done tells the office, which sees it on the progress board.
 */
export default function RunSheet({ runId, routeNumber, onBack }: Props) {
  const [run, setRun] = useState<SavedRun | null>(null)
  const [done, setDone] = useState<number[]>([])
  const [error, setError] = useState<string | null>(null)
  const [notSaved, setNotSaved] = useState(false)

  useEffect(() => {
    const controller = new AbortController()
    Promise.all([fetchRun(runId, controller.signal), fetchProgress(runId, controller.signal)])
      .then(([saved, progress]) => {
        setRun(saved)
        setDone(progress.routes.find((route) => route.number === routeNumber)?.doneStops ?? [])
      })
      .catch((cause: unknown) => {
        if (!controller.signal.aborted) setError(describe(cause))
      })
    return () => controller.abort()
  }, [runId, routeNumber])

  /** Shows the change at once, tells the office, and puts it back if the office could not be told. */
  async function toggle(index: number) {
    const wasDone = done.includes(index)
    const withIt = (stops: number[]) => (stops.includes(index) ? stops : [...stops, index])
    const withoutIt = (stops: number[]) => stops.filter((stop) => stop !== index)

    setDone(wasDone ? withoutIt : withIt)
    setNotSaved(false)
    try {
      await setStopDone(runId, routeNumber, index, !wasDone)
    } catch {
      setDone(wasDone ? withIt : withoutIt)
      setNotSaved(true)
    }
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
        {notSaved && (
          <p className="alert" role="alert">
            That did not reach the office, so it has been put back. Check your signal and try again.
          </p>
        )}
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
                onChange={() => void toggle(index)}
              />
              <span aria-hidden="true">Done</span>
            </label>
          </li>
        ))}
      </ol>

      <p className="sheet-foot">
        From the saved run “{sheet.runName}”. The office sees each stop you mark as done.{' '}
        <button type="button" className="link" onClick={onBack}>
          Go to the planner
        </button>
      </p>
    </div>
  )
}
