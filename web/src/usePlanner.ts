import { useEffect, useRef, useState } from 'react'
import { fetchSampleScenario, requestPlan, saveRun, type PlanResult, type SavedRun, type Scenario } from './api'
import { nextSchoolDay, withAbsence } from './dates'

export interface ScenarioSettings {
  pupils: number
  seed: number
  searchSeconds: number
  /** The day to plan for, as "2026-11-30". Empty plans for everyone, whatever their travel days. */
  date: string
}

/** Present when the plan on screen is one that has been saved. */
export interface SavedMark {
  id: string
  name: string
  createdAtUtc: string
}

const defaults: ScenarioSettings = { pupils: 60, seed: 42, searchSeconds: 15, date: nextSchoolDay() }

/**
 * Everything the planner view shows and does. It lives above the views, so a plan
 * is still there after a look at another tab, and a saved run can be handed to it.
 */
export function usePlanner() {
  const [settings, setSettings] = useState(defaults)
  const [runName, setRunName] = useState('')
  const [scenario, setScenario] = useState<Scenario | null>(null)
  const [result, setResult] = useState<PlanResult | null>(null)
  const [saved, setSaved] = useState<SavedMark | null>(null)
  const [selectedRoute, setSelectedRoute] = useState<number | null>(null)
  const [planning, setPlanning] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const request = useRef<AbortController | null>(null)

  // First load: fetch the default scenario straight away.
  useEffect(() => {
    const controller = new AbortController()
    request.current = controller
    fetchSampleScenario(defaults.pupils, defaults.seed, defaults.date, controller.signal)
      .then(setScenario)
      .catch((cause: unknown) => {
        if (!controller.signal.aborted) setError(describe(cause))
      })
    return () => controller.abort()
  }, [])

  /** Cancels whatever is in flight and hands back a controller for the next request. */
  function startRequest(): AbortController {
    request.current?.abort()
    const controller = new AbortController()
    request.current = controller
    return controller
  }

  async function loadScenario() {
    const controller = startRequest()

    setError(null)
    setResult(null)
    setSaved(null)
    setSelectedRoute(null)
    setPlanning(false)
    try {
      setScenario(await fetchSampleScenario(settings.pupils, settings.seed, settings.date, controller.signal))
    } catch (cause) {
      if (!controller.signal.aborted) setError(describe(cause))
    }
  }

  /** Plans the scenario on screen. With a name in the save field, the run is kept as well. */
  async function planRoutes() {
    if (!scenario) return

    const controller = startRequest()
    const name = runName.trim()
    const options = { solverTimeLimitSeconds: settings.searchSeconds, serviceDate: settings.date || null }

    setError(null)
    setPlanning(true)
    setSelectedRoute(null)
    try {
      if (name) {
        const run = await saveRun(name, scenario, options, controller.signal)
        setResult(run.result)
        setSaved({ id: run.id, name: run.name, createdAtUtc: run.createdAtUtc })
        setRunName('')
      } else {
        setResult(await requestPlan(scenario, options, controller.signal))
        setSaved(null)
      }
    } catch (cause) {
      if (!controller.signal.aborted) setError(describe(cause))
    } finally {
      if (!controller.signal.aborted) setPlanning(false)
    }
  }

  /** Takes the plan off the screen, and stops one that is still being worked out, because it no longer fits. */
  function clearPlan() {
    if (planning) {
      startRequest()
      setPlanning(false)
    }

    setResult(null)
    setSaved(null)
    setSelectedRoute(null)
  }

  /** A plan is for one day, so choosing another day clears the plan on screen. */
  function setDate(date: string) {
    if (date === settings.date) return

    clearPlan()
    setSettings((current) => ({ ...current, date }))
  }

  /** Marks a pupil away on the day being planned, or cancels that. Either way the plan has to be made again. */
  function setAway(pupilId: string, away: boolean) {
    if (!scenario || !settings.date) return

    clearPlan()
    setScenario(withAbsence(scenario, pupilId, settings.date, away))
  }

  /** Puts a saved run on screen exactly as it was saved. */
  function showRun(run: SavedRun) {
    startRequest()

    setScenario(run.scenario)
    setResult(run.result)
    setSaved({ id: run.id, name: run.name, createdAtUtc: run.createdAtUtc })
    setSettings((current) => ({
      ...current,
      pupils: run.scenario.pupils.length,
      date: run.options.serviceDate ?? '',
    }))
    setRunName('')
    setSelectedRoute(null)
    setPlanning(false)
    setError(null)
  }

  return {
    settings,
    setSettings,
    setDate,
    setAway,
    runName,
    setRunName,
    scenario,
    result,
    saved,
    selectedRoute,
    setSelectedRoute,
    planning,
    error,
    loadScenario,
    planRoutes,
    showRun,
  }
}

export type Planner = ReturnType<typeof usePlanner>

export function describe(cause: unknown): string {
  if (cause instanceof TypeError) {
    return 'Could not reach the API. Check it is running on port 5080, then try again.'
  }
  return cause instanceof Error ? cause.message : 'Something went wrong.'
}
