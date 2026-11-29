import type { CSSProperties } from 'react'
import type { Scenario } from '../api'
import { formatLongDay, formatShortDay, schoolWeek, travelsOn } from '../dates'
import { plural } from '../format'
import type { ScenarioSettings } from '../usePlanner'

interface Props {
  settings: ScenarioSettings
  onChange: (settings: ScenarioSettings) => void
  onDateChange: (date: string) => void
  scenario: Scenario | null
  runName: string
  onRunNameChange: (name: string) => void
  onNewScenario: () => void
  onPlan: () => void
  planning: boolean
  ready: boolean
}

const searchTimes = [5, 15, 30, 60]

export default function Controls({
  settings,
  onChange,
  onDateChange,
  scenario,
  runName,
  onRunNameChange,
  onNewScenario,
  onPlan,
  planning,
  ready,
}: Props) {
  const saving = runName.trim() !== ''
  const pupilsValid = Number.isInteger(settings.pupils) && settings.pupils >= 1 && settings.pupils <= 250

  // The week the chosen date falls in, with how many pupils are due to travel on each day.
  const week =
    settings.date && scenario
      ? schoolWeek(settings.date).map((day) => ({
          day,
          travelling: scenario.pupils.filter((pupil) => travelsOn(pupil, day)).length,
        }))
      : []

  return (
    <section className="section" aria-labelledby="scenario-heading">
      <h2 id="scenario-heading">Scenario</h2>

      <div className="fields">
        <label>
          Pupils
          <input
            type="number"
            min={1}
            max={250}
            value={Number.isNaN(settings.pupils) ? '' : settings.pupils}
            aria-invalid={!pupilsValid}
            onChange={(event) => onChange({ ...settings, pupils: event.target.valueAsNumber })}
          />
        </label>
        <label>
          Variation
          <input
            type="number"
            min={1}
            max={9999}
            value={Number.isNaN(settings.seed) ? '' : settings.seed}
            onChange={(event) => onChange({ ...settings, seed: event.target.valueAsNumber })}
          />
        </label>
        <label>
          Search time
          <select
            value={settings.searchSeconds}
            onChange={(event) => onChange({ ...settings, searchSeconds: Number(event.target.value) })}
          >
            {searchTimes.map((seconds) => (
              <option key={seconds} value={seconds}>
                {seconds} seconds
              </option>
            ))}
          </select>
        </label>
      </div>
      <p className="field-help">
        Each variation number gives a different set of made-up homes. A longer search usually finds a cheaper plan.
      </p>

      <div className="fields single">
        <label>
          Plan for
          <input type="date" value={settings.date} onChange={(event) => onDateChange(event.target.value)} />
        </label>
      </div>
      {week.length > 0 && (
        <div className="week" role="group" aria-label="Pupils due to travel on each day of that week">
          {week.map(({ day, travelling }) => (
            <button
              key={day}
              type="button"
              aria-pressed={day === settings.date}
              aria-label={`${formatLongDay(day)}: ${plural(travelling, 'pupil')} due to travel`}
              onClick={() => onDateChange(day)}
            >
              <span>{formatShortDay(day)}</span>
              <strong>{travelling}</strong>
            </button>
          ))}
        </div>
      )}
      <p className="field-help">
        {settings.date
          ? 'Pupils due to travel on each day of that week. A plan is for one day, so choosing another clears it.'
          : 'With no date, every pupil is planned, whatever their travel days.'}
      </p>

      <div className="fields single">
        <label>
          Save as (optional)
          <input
            type="text"
            maxLength={120}
            autoComplete="off"
            value={runName}
            onChange={(event) => onRunNameChange(event.target.value)}
          />
        </label>
      </div>
      <p className="field-help">Name this run to keep it. Leave the name empty to plan without saving.</p>

      <div className="actions">
        <button
          type="button"
          className="button"
          onClick={onNewScenario}
          disabled={planning || !pupilsValid || Number.isNaN(settings.seed)}
        >
          New scenario
        </button>
        <button type="button" className="button primary" onClick={onPlan} disabled={planning || !ready}>
          {planning ? 'Planning routes' : saving ? 'Plan and save' : 'Plan routes'}
        </button>
      </div>

      {planning && (
        <div className="progress" role="status">
          <div className="progress-track">
            <div className="progress-bar" style={{ '--duration': `${settings.searchSeconds}s` } as CSSProperties} />
          </div>
          <span>Searching for about {settings.searchSeconds} seconds</span>
        </div>
      )}
    </section>
  )
}
