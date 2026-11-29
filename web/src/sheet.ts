import type { SavedRun, StopKind } from './api'
import { formatTime } from './format'

/** One line of a driver's run sheet. */
export interface SheetStop {
  /** When to be there, as "07:42". For the first stop it is when to leave. */
  time: string
  kind: StopKind
  title: string
  detail: string
  /** What the driver needs to know about a pupil boarding here, for example "P-014: wheelchair". */
  needs: string[]
}

/** Everything a driver needs for one route of a saved run. */
export interface RunSheet {
  runName: string
  routeNumber: number
  /** The day the plan is for, as "2026-11-30", or null if it was planned without one. */
  date: string | null
  vehicle: string
  vehicleId: string
  pupils: number
  schools: number
  leaves: string
  back: string
  /** True when the plan was made without real road times, so every time here is an estimate. */
  timesAreEstimates: boolean
  stops: SheetStop[]
}

/** Builds the run sheet for one route of a saved run, or null if the run has no such route. */
export function buildRunSheet(run: SavedRun, routeNumber: number): RunSheet | null {
  const route = run.result.plan.routes.find((candidate) => candidate.number === routeNumber)
  if (!route || route.stops.length < 2) return null

  const pupilsById = new Map(run.scenario.pupils.map((pupil) => [pupil.id, pupil]))
  const schoolsById = new Map(run.scenario.schools.map((school) => [school.id, school]))
  const schoolOf = new Map(route.rides.map((ride) => [ride.pupilId, ride.schoolId]))
  const last = route.stops.length - 1

  const stops = route.stops.map((stop, index): SheetStop => {
    if (stop.kind === 'Depot') {
      return index === 0
        ? { time: formatTime(stop.departure), kind: stop.kind, title: 'Leave the depot', detail: stop.label, needs: [] }
        : { time: formatTime(stop.arrival), kind: stop.kind, title: 'Back at the depot', detail: stop.label, needs: [] }
    }

    if (stop.kind === 'Pickup') {
      return {
        time: formatTime(stop.arrival),
        kind: stop.kind,
        title: `Pick up ${stop.pupilIds.join(', ')}`,
        detail: `${stop.onBoardAfter} on board after this stop`,
        needs: stop.pupilIds.flatMap((id) => {
          const pupil = pupilsById.get(id)
          const needs = [
            pupil?.usesWheelchair && 'wheelchair',
            pupil?.needsPassengerAssistant && 'needs the assistant',
            pupil?.mustTravelAlone && 'travels alone',
          ].filter((need) => typeof need === 'string')
          return needs.length > 0 ? [`${id}: ${needs.join(', ')}`] : []
        }),
      }
    }

    const school = schoolsById.get(schoolOf.get(stop.pupilIds[0]) ?? '')
    return {
      time: formatTime(stop.arrival),
      kind: stop.kind,
      title: stop.label,
      detail: `Drop off ${stop.pupilIds.join(', ')}.${school ? ` School starts at ${formatTime(school.bellTime)}.` : ''}`,
      needs: [],
    }
  })

  return {
    runName: run.name,
    routeNumber,
    date: run.options.serviceDate ?? null,
    vehicle: `${route.vehicleType}${route.hasPassengerAssistant ? ' with passenger assistant' : ''}`,
    vehicleId: route.vehicleId,
    pupils: route.rides.length,
    schools: new Set(route.rides.map((ride) => ride.schoolId)).size,
    leaves: stops[0].time,
    back: stops[last].time,
    timesAreEstimates: run.result.travelSource !== 'OSRM',
    stops,
  }
}

/** The address of a run sheet inside the web app. A driver can be sent it as a link. */
export const sheetLink = (runId: string, routeNumber: number) => `#/sheet/${runId}/${routeNumber}`

const runIdPattern = '[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}'

/** The address of a saved run's progress board inside the web app. */
export const boardLink = (runId: string) => `#/board/${runId}`

/** Reads a progress board's address back out of the page's hash, or null if the hash is something else. */
export function readBoardLink(hash: string): { runId: string } | null {
  const match = new RegExp(`^#/board/(${runIdPattern})$`, 'i').exec(hash)
  return match ? { runId: match[1].toLowerCase() } : null
}

/** Reads a run sheet's address back out of the page's hash, or null if the hash is something else. */
export function readSheetLink(hash: string): { runId: string; routeNumber: number } | null {
  const match = new RegExp(`^#/sheet/(${runIdPattern})/([1-9]\\d{0,2})$`, 'i').exec(hash)
  return match ? { runId: match[1].toLowerCase(), routeNumber: Number(match[2]) } : null
}
