import type { NotTravellingReason, PlanResult, Scenario } from '../api'
import { formatLongDay } from '../dates'
import { formatNumber } from '../format'

interface Props {
  date: string
  scenario: Scenario
  result: PlanResult
}

const reasons: { reason: NotTravellingReason; label: string }[] = [
  { reason: 'NotATravelDay', label: 'Not one of their travel days' },
  { reason: 'Absent', label: 'Away that day' },
]

/** Says which day a plan is for and who was left out of it, so a short plan is not mistaken for a failed one. */
export default function DayNote({ date, scenario, result }: Props) {
  const groups = reasons
    .map(({ reason, label }) => ({
      label,
      pupils: result.notTravelling.filter((pupil) => pupil.reason === reason).map((pupil) => pupil.pupilId),
    }))
    .filter((group) => group.pupils.length > 0)

  // A day with nobody travelling, such as a Saturday, needs one line and no list of every pupil.
  if (result.summary.pupils === 0) {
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
        {formatNumber(result.summary.pupils)} of {formatNumber(scenario.pupils.length)} pupils are due to travel.
      </p>

      {groups.length > 0 && (
        <>
          <dl className="left-out">
            {groups.map((group) => (
              <div key={group.label}>
                <dt>
                  {group.label} ({group.pupils.length})
                </dt>
                <dd>{group.pupils.join(', ')}</dd>
              </div>
            ))}
          </dl>
          <p className="field-help">They are left out of the plan and of the comparison below.</p>
        </>
      )}
    </section>
  )
}
