import { useEffect, useRef, useState } from 'react'
import { fetchAreas, fetchSampleScenario, requestPlan, saveRun, type PlanResult, type SavedRun, type Scenario } from './api'
import { formatDayMonth, nextSchoolDay, schoolWeek, withAbsence } from './dates'

export interface ScenarioSettings {
  pupils: number
  seed: number
  searchSeconds: number
  /** The day to plan for, as "2026-11-30". Empty plans for everyone, whatever their travel days. */
  date: string
  /** The area whose real special schools to plan around. Empty makes the schools up as well. */
  area: string
}

/** Present when a plan is one that has been saved. */
export interface SavedMark {
  id: string
  name: string
  createdAtUtc: string
}

/** The plan for one day, with the mark of the saved run it belongs to, if it was saved. */
export interface DayPlan {
  result: PlanResult
  saved: SavedMark | null
}

/** Which day a week's planning has reached. */
export interface WeekProgress {
  day: string
  index: number
  total: number
}

/** The area a first scenario is built around, when the API has real schools for it. */
const homeArea = 'Birmingham'

const defaults: ScenarioSettings = { pupils: 60, seed: 42, searchSeconds: 15, date: nextSchoolDay(), area: '' }

/**
 * Everything the planner view shows and does. It lives above the views, so a plan
 * is still there after a look at another tab, and a saved run can be handed to it.
 */
export function usePlanner() {
  const [settings, setSettings] = useState(defaults)
  const [areas, setAreas] = useState<string[]>([])
  const [runName, setRunName] = useState('')
  const [scenario, setScenario] = useState<Scenario | null>(null)
  // Plans are kept by the day they are for ("" when no date was given), so a week can be looked across.
  const [plans, setPlans] = useState<Partial<Record<string, DayPlan>>>({})
  const [selectedRoute, setSelectedRoute] = useState<number | null>(null)
  const [planning, setPlanning] = useState(false)
  const [weekProgress, setWeekProgress] = useState<WeekProgress | null>(null)
  const [error, setError] = useState<string | null>(null)
  const request = useRef<AbortController | null>(null)

  const current = plans[settings.date] ?? null

  // First load: find which areas have real schools, then fetch a scenario around Birmingham's.
  useEffect(() => {
    const controller = new AbortController()
    request.current = controller
    fetchAreas(controller.signal)
      .then(({ areas }) => {
        const area = areas.includes(homeArea) ? homeArea : ''
        setAreas(areas)
        setSettings((all) => ({ ...all, area }))
        return fetchSampleScenario(defaults.pupils, defaults.seed, defaults.date, area, controller.signal)
      })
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
    setPlanning(false)
    setWeekProgress(null)
    return controller
  }

  async function loadScenario() {
    const controller = startRequest()

    setError(null)
    setPlans({})
    setSelectedRoute(null)
    try {
      setScenario(await fetchSampleScenario(settings.pupils, settings.seed, settings.date, settings.area, controller.signal))
    } catch (cause) {
      if (!controller.signal.aborted) setError(describe(cause))
    }
  }

  /** Plans the day on screen. With a name in the save field, the run is kept as well. */
  async function planRoutes() {
    if (!scenario) return

    const controller = startRequest()
    const date = settings.date
    const name = runName.trim()

    setError(null)
    setPlanning(true)
    setSelectedRoute(null)
    try {
      const plan = await planDay(scenario, settings.searchSeconds, date, name, controller.signal)
      setPlans((all) => ({ ...all, [date]: plan }))
      if (name) setRunName('')
    } catch (cause) {
      if (!controller.signal.aborted) setError(describe(cause))
    } finally {
      if (!controller.signal.aborted) setPlanning(false)
    }
  }

  /**
   * Plans Monday to Friday of the week on screen, one day after another, so each day's
   * plan appears as it is ready. With a name, every day is saved under that name and its date.
   */
  async function planWeek() {
    if (!scenario || !settings.date) return

    const controller = startRequest()
    const days = schoolWeek(settings.date)
    const name = runName.trim()

    setError(null)
    setPlanning(true)
    setSelectedRoute(null)
    try {
      for (const [index, day] of days.entries()) {
        setWeekProgress({ day, index: index + 1, total: days.length })
        const dayName = name ? `${name}, ${formatDayMonth(day)}` : ''
        const plan = await planDay(scenario, settings.searchSeconds, day, dayName, controller.signal)
        setPlans((all) => ({ ...all, [day]: plan }))
      }
      if (name) setRunName('')
    } catch (cause) {
      if (!controller.signal.aborted) setError(describe(cause))
    } finally {
      if (!controller.signal.aborted) {
        setPlanning(false)
        setWeekProgress(null)
      }
    }
  }

  /** Looks at another day. Each day keeps its own plan, so nothing is lost by looking. */
  function setDate(date: string) {
    if (date === settings.date) return

    setSettings((all) => ({ ...all, date }))
    setSelectedRoute(null)
  }

  /**
   * Marks a pupil away on the day on screen, or cancels that. That day's plan no longer
   * fits, so it is dropped. Other days are untouched, because an absence is for one date.
   */
  function setAway(pupilId: string, away: boolean) {
    const date = settings.date
    if (!scenario || !date) return

    // Anything still being planned was asked for with the scenario as it was.
    if (planning) startRequest()

    setScenario(withAbsence(scenario, pupilId, date, away))
    setPlans((all) => ({ ...all, [date]: undefined }))
    setSelectedRoute(null)
  }

  /** Puts a saved run on screen exactly as it was saved. */
  function showRun(run: SavedRun) {
    startRequest()

    const date = run.options.serviceDate ?? ''
    setScenario(run.scenario)
    setPlans({ [date]: { result: run.result, saved: { id: run.id, name: run.name, createdAtUtc: run.createdAtUtc } } })
    setSettings((all) => ({ ...all, pupils: run.scenario.pupils.length, date }))
    setRunName('')
    setSelectedRoute(null)
    setError(null)
  }

  return {
    settings,
    setSettings,
    areas,
    setDate,
    setAway,
    runName,
    setRunName,
    scenario,
    plans,
    result: current?.result ?? null,
    saved: current?.saved ?? null,
    selectedRoute,
    setSelectedRoute,
    planning,
    weekProgress,
    error,
    loadScenario,
    planRoutes,
    planWeek,
    showRun,
  }
}

export type Planner = ReturnType<typeof usePlanner>

/** Plans one day, and saves it when a name is given. What comes back is exactly what the API worked out. */
async function planDay(scenario: Scenario, searchSeconds: number, date: string, name: string, signal: AbortSignal): Promise<DayPlan> {
  const options = { solverTimeLimitSeconds: searchSeconds, serviceDate: date || null }

  if (name) {
    const run = await saveRun(name, scenario, options, signal)
    return { result: run.result, saved: { id: run.id, name: run.name, createdAtUtc: run.createdAtUtc } }
  }

  return { result: await requestPlan(scenario, options, signal), saved: null }
}

export function describe(cause: unknown): string {
  if (cause instanceof TypeError) {
    return 'Could not reach the API. Check it is running on port 5080, then try again.'
  }
  return cause instanceof Error ? cause.message : 'Something went wrong.'
}
