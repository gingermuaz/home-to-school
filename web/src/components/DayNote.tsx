import { useRef, useState } from 'react'
import type { PlanResult, Scenario } from '../api'
import { formatLongDay, notTravellingOn, travelsOn } from '../dates'
import { formatNumber } from '../format'

interface Props {
  date: string
  scenario: Scenario
  result: PlanResult | null
  onSetAway: (pupilId: string, away: boolean) => void
}

/**
 * The day being planned: how many pupils are due to travel, who is not and why, and a way
 * to mark a pupil away. It is there before and after planning, so a short plan is never
 * mistaken for a failed one.
 */
export default function DayNote({ date, scenario, result, onSetAway }: Props) {
  const [choice, setChoice] = useState('')
  const [notice, setNotice] = useState<string | null>(null)
  const select = useRef<HTMLSelectElement>(null)

  // Once there is a plan, who was left out is the API's word. Before that it is worked out here.
  const leftOut = result ? result.notTravelling : notTravellingOn(scenario, date)
  const offDay = leftOut.filter((pupil) => pupil.reason === 'NotATravelDay').map((pupil) => pupil.pupilId)
  const away = leftOut.filter((pupil) => pupil.reason === 'Absent').map((pupil) => pupil.pupilId)
  const due = scenario.pupils.filter((pupil) => travelsOn(pupil, date))
  const dueCount = result ? result.summary.pupils : due.length

  function markAway() {
    if (!choice) return
    onSetAway(choice, true)
    setNotice(`${choice} marked away.`)
    setChoice('')
    select.current?.focus()
  }

  function cancelAbsence(pupilId: string) {
    onSetAway(pupilId, false)
    setNotice(`${pupilId} is travelling again.`)
    select.current?.focus()
  }

  // A day nobody could travel on, such as a Saturday, needs one line and no list of every pupil.
  if (dueCount === 0 && away.length === 0) {
    return (
      <section className="section" aria-labelledby="day-heading">
        <h2 id="day-heading">{formatLongDay(date)}</h2>
        <p className="day-count">Nobody is due to travel, so there is nothing to plan.</p>
      </section>
    )
  }

  return (
    <section className="section" aria-labelledby="day-heading">
      <h2 id="day-heading">{formatLongDay(date)}</h2>
      <p className="day-count">
        {formatNumber(dueCount)} of {formatNumber(scenario.pupils.length)} pupils are due to travel.
      </p>

      {(offDay.length > 0 || away.length > 0) && (
        <dl className="left-out">
          {offDay.length > 0 && (
            <div>
              <dt>Not one of their travel days ({offDay.length})</dt>
              <dd>{offDay.join(', ')}</dd>
            </div>
          )}
          {away.length > 0 && (
            <div>
              <dt>Away that day ({away.length})</dt>
              <dd>
                <ul className="away">
                  {away.map((pupilId) => (
                    <li key={pupilId}>
                      {pupilId}
                      <button
                        type="button"
                        className="link"
                        aria-label={`Cancel absence for ${pupilId}`}
                        onClick={() => cancelAbsence(pupilId)}
                      >
                        Cancel absence
                      </button>
                    </li>
                  ))}
                </ul>
              </dd>
            </div>
          )}
        </dl>
      )}

      {due.length > 0 && (
        <div className="fields mark-away">
          <label>
            Mark a pupil away
            <select ref={select} value={choice} onChange={(event) => setChoice(event.target.value)}>
              <option value="">Choose a pupil</option>
              {due.map((pupil) => (
                <option key={pupil.id} value={pupil.id}>
                  {pupil.id}
                </option>
              ))}
            </select>
          </label>
          <button type="button" className="button" disabled={choice === ''} onClick={markAway}>
            Mark away
          </button>
        </div>
      )}

      <p className="field-help">
        Pupils not travelling are left out of the plan.
        {result && ' Changing who is away drops this day\u2019s plan, so plan it again to see the difference.'}
      </p>
      {/* Said until the day is planned again; after that the plan itself shows the change. */}
      <p className="notice-line" role="status">
        {!result && notice}
      </p>
    </section>
  )
}
