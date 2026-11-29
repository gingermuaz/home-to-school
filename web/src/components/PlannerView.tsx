import { formatDateTime } from '../format'
import type { Planner } from '../usePlanner'
import Comparison from './Comparison'
import Controls from './Controls'
import DayNote from './DayNote'
import RouteList from './RouteList'
import RouteMap from './RouteMap'

interface Props {
  planner: Planner
  onShowRuns: () => void
}

export default function PlannerView({ planner, onShowRuns }: Props) {
  const { scenario, result, saved, selectedRoute, setSelectedRoute, planning, error } = planner
  const date = planner.settings.date

  return (
    <div className="app">
      <aside className="panel">
        <header className="masthead">
          <p>Plans shared school runs for pupils with special educational needs and disabilities.</p>
          <p className="notice">
            {scenario?.schoolSource
              ? 'The schools are real. Every pupil, home, driver and price here is made up.'
              : 'Every pupil, address and price here is made up.'}
          </p>
        </header>

        <Controls
          settings={planner.settings}
          areas={planner.areas}
          onChange={planner.setSettings}
          onDateChange={planner.setDate}
          scenario={scenario}
          plans={planner.plans}
          runName={planner.runName}
          onRunNameChange={planner.setRunName}
          onNewScenario={() => void planner.loadScenario()}
          onPlan={() => void planner.planRoutes()}
          onPlanWeek={() => void planner.planWeek()}
          planning={planning}
          weekProgress={planner.weekProgress}
          ready={scenario !== null}
        />

        {error && (
          <p className="alert" role="alert">
            {error}
          </p>
        )}

        {saved && result && (
          <p className="saved-note" role="status">
            <span className="chip ok">
              <span aria-hidden="true">✓</span> Saved
            </span>
            <span>
              “{saved.name}”, {formatDateTime(saved.createdAtUtc)}
            </span>
            <button type="button" className="link" onClick={onShowRuns}>
              See saved runs
            </button>
          </p>
        )}

        {/* Keyed by the date, so what was last said about one day is not carried over to another. */}
        {date && scenario && (
          <DayNote key={date} date={date} scenario={scenario} result={result} onSetAway={planner.setAway} />
        )}

        {result && scenario && result.summary.pupils > 0 && (
          <>
            <Comparison result={result} />
            <RouteList
              scenario={scenario}
              result={result}
              savedRunId={saved?.id ?? null}
              selectedRoute={selectedRoute}
              onSelect={setSelectedRoute}
            />
          </>
        )}

        {!result && scenario && !planning && !error && (
          <p className="hint">
            The map shows {scenario.pupils.length} homes, {scenario.schools.length} schools and the depot. Plan routes to
            see who can share a vehicle.
          </p>
        )}
      </aside>

      <main className="map-area">
        {scenario ? (
          <RouteMap
            scenario={scenario}
            result={result}
            date={date}
            selectedRoute={selectedRoute}
            onSelect={setSelectedRoute}
          />
        ) : (
          <p className="map-placeholder">{error ? 'The map will appear once the API can be reached.' : 'Loading scenario'}</p>
        )}
      </main>
    </div>
  )
}
