import { formatLongDay, travelsOn } from '../dates'
import { formatDateTime, plural } from '../format'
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
  const dueToTravel = scenario && date ? scenario.pupils.filter((pupil) => travelsOn(pupil, date)).length : 0

  return (
    <div className="app">
      <aside className="panel">
        <header className="masthead">
          <p>Plans shared school runs for pupils with special educational needs and disabilities.</p>
          <p className="notice">Every pupil, address and price here is made up.</p>
        </header>

        <Controls
          settings={planner.settings}
          onChange={planner.setSettings}
          onDateChange={planner.setDate}
          scenario={scenario}
          runName={planner.runName}
          onRunNameChange={planner.setRunName}
          onNewScenario={() => void planner.loadScenario()}
          onPlan={() => void planner.planRoutes()}
          planning={planning}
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

        {result && scenario && (
          <>
            {date && <DayNote date={date} scenario={scenario} result={result} />}
            {result.summary.pupils > 0 && (
              <>
                <Comparison result={result} />
                <RouteList scenario={scenario} result={result} selectedRoute={selectedRoute} onSelect={setSelectedRoute} />
              </>
            )}
          </>
        )}

        {!result && scenario && !planning && !error && (
          <p className="hint">
            The map shows {scenario.pupils.length} homes, {scenario.schools.length} schools and the depot.{' '}
            {date && `${plural(dueToTravel, 'pupil')} ${dueToTravel === 1 ? 'is' : 'are'} due to travel on ${formatLongDay(date)}. `}
            Plan routes to see who can share a vehicle.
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
