import { useEffect, useState } from 'react'
import { fetchSheet, markSheetStop, type DriverSheet } from '../api'
import { formatLongDay } from '../dates'
import { formatTime, plural } from '../format'
import { describe } from '../usePlanner'

interface Props {
  /** The secret from the driver's link. It opens this one route and nothing else. */
  token: string
}

/**
 * One route of a saved run, set out for the driver: where to be and when, who gets on and
 * what they need. It is made for a phone, opens from a link, and needs no sign-in: the
 * link is the driver's own. Marking a stop as done tells the office.
 */
export default function RunSheet({ token }: Props) {
  const [sheet, setSheet] = useState<DriverSheet | null>(null)
  const [done, setDone] = useState<number[]>([])
  const [error, setError] = useState<string | null>(null)
  const [notSaved, setNotSaved] = useState(false)

  useEffect(() => {
    const controller = new AbortController()
    fetchSheet(token, controller.signal)
      .then((loaded) => {
        setSheet(loaded)
        setDone(loaded.stops.filter((stop) => stop.done).map((stop) => stop.index))
      })
      .catch((cause: unknown) => {
        if (!controller.signal.aborted) setError(describe(cause))
      })
    return () => controller.abort()
  }, [token])

  /** Shows the change at once, tells the office, and puts it back if the office could not be told. */
  async function toggle(index: number) {
    const wasDone = done.includes(index)
    const withIt = (stops: number[]) => (stops.includes(index) ? stops : [...stops, index])
    const withoutIt = (stops: number[]) => stops.filter((stop) => stop !== index)

    setDone(wasDone ? withoutIt : withIt)
    setNotSaved(false)
    try {
      await markSheetStop(token, index, !wasDone)
    } catch {
      setDone(wasDone ? withIt : withoutIt)
      setNotSaved(true)
    }
  }

  if (!sheet) {
    return (
      <div className="sheet">
        <header className="masthead">
          <h1>Driver’s run sheet</h1>
        </header>
        <section className="section">
          {error ? (
            <p className="alert" role="alert">
              {error}
            </p>
          ) : (
            <p className="hint">Loading the run sheet</p>
          )}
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
          {sheet.driverName && (
            <>
              <br />
              {sheet.driverName}, call sign {sheet.callSign}
            </>
          )}
        </p>
        <p className="notice">Every pupil, address and price here is made up.</p>
      </header>

      <section className="section">
        <p className="sheet-summary">
          Leave the depot at <strong>{formatTime(sheet.leaves)}</strong>. {plural(sheet.pupils, 'pupil')} to{' '}
          {plural(sheet.schools, 'school')}, back at <strong>{formatTime(sheet.back)}</strong>.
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
        {sheet.stops.map((stop) => (
          <li key={stop.index} className={done.includes(stop.index) ? 'sheet-stop done' : 'sheet-stop'}>
            <time>{formatTime(stop.time)}</time>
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
                checked={done.includes(stop.index)}
                aria-label={`${stop.title}, ${formatTime(stop.time)}: done`}
                onChange={() => void toggle(stop.index)}
              />
              <span aria-hidden="true">Done</span>
            </label>
          </li>
        ))}
      </ol>

      <p className="sheet-foot">
        From the saved run “{sheet.runName}”. The office sees each stop you mark as done. This link is yours: do not
        pass it on.
      </p>
    </div>
  )
}
