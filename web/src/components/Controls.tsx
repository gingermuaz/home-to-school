import type { CSSProperties } from 'react'
import type { Scenario } from '../api'
import { formatLongDay, formatShortDay, schoolWeek, travelsOn } from '../dates'
import { formatPounds, plural } from '../format'
import type { DayPlan, ScenarioSettings, WeekProgress } from '../usePlanner'
import { weekTotals } from '../week'

interface Props {
  settings: ScenarioSettings
  /** Areas the API has real special schools for. */
  areas: string[]
  onChange: (settings: ScenarioSettings) => void
  onDateChange: (date: string) => void
  scenario: Scenario | null
  plans: Partial<Record<string, DayPlan>>
  runName: string
  onRunNameChange: (name: string) => void
  onNewScenario: () => void
  onPlan: () => void
  onPlanWeek: () => void
  planning: boolean
  weekProgress: WeekProgress | null
  ready: boolean
}

const searchTimes = [5, 15, 30, 60]

export default function Controls({
  settings,
  areas,
  onChange,
  onDateChange,
  scenario,
  plans,
  runName,
  onRunNameChange,
  onNewScenario,
  onPlan,
  onPlanWeek,
  planning,
  weekProgress,
  ready,
}: Props) {
  const saving = runName.trim() !== ''
  const pupilsValid = Number.isInteger(settings.pupils) && settings.pupils >= 1 && settings.pupils <= 250

  // The week the chosen date falls in: who is due to travel each day, and the plan for it if there is one.
  const days = settings.date && scenario ? schoolWeek(settings.date) : []
  const week = days.map((day) => ({
    day,
    travelling: scenario ? scenario.pupils.filter((pupil) => travelsOn(pupil, day)).length : 0,
    summary: plans[day]?.result.summary ?? null,
  }))
  const totals = weekTotals(days, plans)

  return (
    <section className="section" aria-labelledby="scenario-heading">
      <h2 id="scenario-heading">Scenario</h2>

      <div className="fields single">
        <label>
          Schools
          <select value={settings.area} onChange={(event) => onChange({ ...settings, area: event.target.value })}>
            {areas.map((area) => (
              <option key={area} value={area}>
                {area === 'West Midlands' ? `All ${areas.length - 1} West Midlands authorities` : area}
              </option>
            ))}
            <option value="">Made-up schools</option>
          </select>
        </label>
      </div>
      <p className="field-help">
        {scenario?.schoolSource ? (
          <>
            Real special schools, chosen as one operator&rsquo;s cluster. Their bell times are made up, as are the
            pupils, homes, fleet and drivers. {scenario.schoolSource}
          </>
        ) : (
          'Choose an area to plan around its real special schools, then make a new scenario.'
        )}
      </p>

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
        <div className="week" role="group" aria-label="The week at a glance">
          <div className="week-labels" aria-hidden="true">
            <span />
            <span>Pupils</span>
            <span>Vehicles</span>
            <span>Cost</span>
          </div>
          {week.map(({ day, travelling, summary }) => (
            <button
              key={day}
              type="button"
              aria-pressed={day === settings.date}
              aria-label={`${formatLongDay(day)}: ${plural(travelling, 'pupil')} due to travel, ${
                summary
                  ? `planned on ${plural(summary.vehiclesUsed, 'vehicle')} for ${formatPounds(summary.dailyCost)}`
                  : 'not planned yet'
              }`}
              onClick={() => onDateChange(day)}
            >
              <span className="day">{formatShortDay(day)}</span>
              <strong>{travelling}</strong>
              <span className="figure">{summary ? summary.vehiclesUsed : '–'}</span>
              <span className="figure">{summary ? formatPounds(summary.dailyCost) : '–'}</span>
            </button>
          ))}
        </div>
      )}
      {totals.plannedDays > 0 && (
        <p className="week-total">
          {totals.plannedDays} of {days.length} days planned, costing {formatPounds(totals.cost)} between them. The
          busiest needs {plural(totals.peakVehicles, 'vehicle')}.
          {totals.notFitted > 0 && ` ${plural(totals.notFitted, 'pupil')} could not be fitted in.`}
        </p>
      )}
      <p className="field-help">
        {settings.date
          ? 'Pupils due to travel on each day of that week, with the vehicles and cost of each day once it is planned.'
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
          {planning && !weekProgress ? 'Planning routes' : saving ? 'Plan and save' : 'Plan routes'}
        </button>
      </div>
      {days.length > 0 && (
        <div className="actions">
          <button type="button" className="button" onClick={onPlanWeek} disabled={planning || !ready}>
            {weekProgress ? 'Planning the week' : saving ? 'Plan and save the whole week' : 'Plan the whole week'}
          </button>
        </div>
      )}

      {planning && (
        <div className="progress" role="status">
          <div className="progress-track">
            {/* Keyed by the day, so the bar starts again for each day of a week. */}
            <div
              key={weekProgress?.day ?? 'one-day'}
              className="progress-bar"
              style={{ '--duration': `${settings.searchSeconds}s` } as CSSProperties}
            />
          </div>
          <span>
            {weekProgress
              ? `${formatLongDay(weekProgress.day)}, day ${weekProgress.index} of ${weekProgress.total}`
              : `Searching for about ${settings.searchSeconds} seconds`}
          </span>
        </div>
      )}
    </section>
  )
}
