import { useEffect, useRef, useState } from 'react'
import { fetchSampleScenario, requestPlan, type PlanResult, type Scenario } from './api'
import Comparison from './components/Comparison'
import Controls from './components/Controls'
import RouteList from './components/RouteList'
import RouteMap from './components/RouteMap'

export interface ScenarioSettings {
  pupils: number
  seed: number
  searchSeconds: number
}

const defaults: ScenarioSettings = { pupils: 60, seed: 42, searchSeconds: 15 }

export default function App() {
  const [settings, setSettings] = useState(defaults)
  const [scenario, setScenario] = useState<Scenario | null>(null)
  const [result, setResult] = useState<PlanResult | null>(null)
  const [selectedRoute, setSelectedRoute] = useState<number | null>(null)
  const [planning, setPlanning] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const request = useRef<AbortController | null>(null)

  async function loadScenario(pupils: number, seed: number) {
    request.current?.abort()
    const controller = new AbortController()
    request.current = controller

    setError(null)
    setResult(null)
    setSelectedRoute(null)
    setPlanning(false)
    try {
      setScenario(await fetchSampleScenario(pupils, seed, controller.signal))
    } catch (cause) {
      if (!controller.signal.aborted) setError(describe(cause))
    }
  }

  // First load: fetch the default scenario straight away.
  useEffect(() => {
    const controller = new AbortController()
    request.current = controller
    fetchSampleScenario(defaults.pupils, defaults.seed, controller.signal)
      .then(setScenario)
      .catch((cause: unknown) => {
        if (!controller.signal.aborted) setError(describe(cause))
      })
    return () => controller.abort()
  }, [])

  async function planRoutes() {
    if (!scenario) return

    request.current?.abort()
    const controller = new AbortController()
    request.current = controller

    setError(null)
    setPlanning(true)
    setSelectedRoute(null)
    try {
      setResult(await requestPlan(scenario, { solverTimeLimitSeconds: settings.searchSeconds }, controller.signal))
    } catch (cause) {
      if (!controller.signal.aborted) setError(describe(cause))
    } finally {
      if (!controller.signal.aborted) setPlanning(false)
    }
  }

  return (
    <div className="app">
      <aside className="panel">
        <header className="masthead">
          <h1>Home to School</h1>
          <p>Plans shared school runs for pupils with special educational needs and disabilities.</p>
          <p className="notice">Every pupil, address and price here is made up.</p>
        </header>

        <Controls
          settings={settings}
          onChange={setSettings}
          onNewScenario={() => void loadScenario(settings.pupils, settings.seed)}
          onPlan={() => void planRoutes()}
          planning={planning}
          ready={scenario !== null}
        />

        {error && (
          <p className="alert" role="alert">
            {error}
          </p>
        )}

        {result && scenario && (
          <>
            <Comparison result={result} />
            <RouteList
              scenario={scenario}
              result={result}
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
          <RouteMap scenario={scenario} result={result} selectedRoute={selectedRoute} onSelect={setSelectedRoute} />
        ) : (
          <p className="map-placeholder">{error ? 'The map will appear once the API can be reached.' : 'Loading scenario'}</p>
        )}
      </main>
    </div>
  )
}

function describe(cause: unknown): string {
  if (cause instanceof TypeError) {
    return 'Could not reach the API. Check it is running on port 5080, then try again.'
  }
  return cause instanceof Error ? cause.message : 'Something went wrong.'
}
