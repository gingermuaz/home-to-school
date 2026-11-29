// Types mirror the JSON the API returns (see src/HomeToSchool.Core in the repo root).

export interface GeoPoint {
  latitude: number
  longitude: number
}

export interface School {
  id: string
  name: string
  location: GeoPoint
  bellTime: string
}

export interface Pupil {
  id: string
  home: GeoPoint
  schoolId: string
  usesWheelchair: boolean
  needsPassengerAssistant: boolean
  mustTravelAlone: boolean
  maxRideMinutes: number
  /** Days of the week the pupil travels, as "Monday" and so on. Empty means every school day. */
  travelDays: string[]
  /** Dates the pupil is away, as "2026-11-30". */
  absences: string[]
}

export interface Vehicle {
  id: string
  typeName: string
  seats: number
  wheelchairSpaces: number
  hasPassengerAssistant: boolean
  dailyFixedCost: number
  costPerKm: number
}

export interface Scenario {
  name: string
  depot: { name: string; location: GeoPoint }
  schools: School[]
  pupils: Pupil[]
  fleet: Vehicle[]
}

export type StopKind = 'Depot' | 'Pickup' | 'School'

export interface RouteStop {
  kind: StopKind
  label: string
  location: GeoPoint
  arrival: string
  departure: string
  pupilIds: string[]
  onBoardAfter: number
}

export interface PupilRide {
  pupilId: string
  schoolId: string
  pickupTime: string
  arrivalTime: string
  rideMinutes: number
  directMinutes: number
}

export interface PlannedRoute {
  number: number
  vehicleId: string
  vehicleType: string
  hasPassengerAssistant: boolean
  stops: RouteStop[]
  rides: PupilRide[]
  distanceKm: number
  durationMinutes: number
  dailyCost: number
  path: GeoPoint[]
}

export interface PlanSummary {
  pupils: number
  pupilsAssigned: number
  vehiclesUsed: number
  baselineVehicles: number
  passengerAssistants: number
  baselinePassengerAssistants: number
  soloRoutes: number
  averagePupilsPerVehicle: number
  dailyCost: number
  baselineDailyCost: number
  dailySaving: number
  annualSaving: number
  savingPercent: number
  annualCostPerPupil: number
  baselineAnnualCostPerPupil: number
  distanceKm: number
  baselineDistanceKm: number
  averageRideMinutes: number
  longestRideMinutes: number
  baselineAverageRideMinutes: number
}

export type NotTravellingReason = 'NotATravelDay' | 'Absent'

export interface PlanResult {
  plan: { routes: PlannedRoute[]; unassignedPupilIds: string[] }
  /** Pupils left out because they are not travelling on the plan's date. */
  notTravelling: { pupilId: string; reason: NotTravellingReason }[]
  summary: PlanSummary
  travelSource: string
  solverStatus: string
  elapsedMilliseconds: number
  warnings: string[]
  validationIssues: string[]
}

export interface PlanningOptions {
  solverTimeLimitSeconds: number
  /** The day the plan is for, as "2026-11-30". Without one, every pupil is planned. */
  serviceDate?: string | null
}

/** A saved run as it appears in a list: headline figures only. */
export interface SavedRunSummary {
  id: string
  createdAtUtc: string
  name: string
  pupils: number
  pupilsAssigned: number
  vehiclesUsed: number
  dailyCost: number
  dailySaving: number
  travelSource: string
}

/** A saved run in full: what was asked for and what came back. */
export interface SavedRun {
  id: string
  createdAtUtc: string
  name: string
  scenario: Scenario
  options: PlanningOptions
  result: PlanResult
}

export interface ApiInfo {
  name: string
  travelTimeSource: string
  maxPupils: number
  /** Where saved runs are kept: "in-memory" or "PostgreSQL". */
  runStore: string
}

export type RouteStatus = 'NotStarted' | 'OnTheRoad' | 'Finished'

/** How far one route has got, going by the stops its driver has marked as done. */
export interface RouteProgress {
  number: number
  vehicleId: string
  vehicleType: string
  hasPassengerAssistant: boolean
  pupils: number
  stops: number
  stopsDone: number
  /** Places on the route of the stops marked as done, counting from 0 at the depot. */
  doneStops: number[]
  status: RouteStatus
  /** The earliest stop still to do, with the time the plan has the vehicle there. */
  next: { stopIndex: number; plannedTime: string; label: string } | null
  lastDoneAtUtc: string | null
}

export interface RunProgress {
  runId: string
  name: string
  serviceDate: string | null
  routes: RouteProgress[]
  routesNotStarted: number
  routesOnTheRoad: number
  routesFinished: number
}

/** Turns an API error response into one readable message. */
async function failure(response: Response): Promise<Error> {
  try {
    const problem = await response.json()
    const details = Object.values(problem.errors ?? {}).flat().join(' ')
    return new Error(details || problem.title || `The server answered ${response.status}.`)
  } catch {
    if (response.status === 429) {
      return new Error('The planner is busy with other requests. Try again in a moment.')
    }
    return new Error(`The server answered ${response.status}.`)
  }
}

/** With a date, a few pupils are given made-up absences in the fortnight from that week's Monday. */
export async function fetchSampleScenario(pupils: number, seed: number, weekOf: string, signal?: AbortSignal): Promise<Scenario> {
  const week = weekOf ? `&weekOf=${weekOf}` : ''
  const response = await fetch(`/api/scenarios/sample?pupils=${pupils}&seed=${seed}${week}`, { signal })
  if (!response.ok) throw await failure(response)
  return response.json()
}

export async function requestPlan(scenario: Scenario, options: PlanningOptions, signal?: AbortSignal): Promise<PlanResult> {
  const response = await fetch('/api/plans', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ scenario, options }),
    signal,
  })
  if (!response.ok) throw await failure(response)
  return response.json()
}

/** Plans the scenario and keeps the result under a name. What comes back is exactly what was saved. */
export async function saveRun(name: string, scenario: Scenario, options: PlanningOptions, signal?: AbortSignal): Promise<SavedRun> {
  const response = await fetch('/api/runs', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ name, scenario, options }),
    signal,
  })
  if (!response.ok) throw await failure(response)
  return response.json()
}

export async function fetchRuns(signal?: AbortSignal): Promise<SavedRunSummary[]> {
  const response = await fetch('/api/runs', { signal })
  if (!response.ok) throw await failure(response)
  return response.json()
}

export async function fetchRun(id: string, signal?: AbortSignal): Promise<SavedRun> {
  const response = await fetch(`/api/runs/${id}`, { signal })
  if (response.status === 404) throw new Error('That run is no longer saved. It may have been deleted.')
  if (!response.ok) throw await failure(response)
  return response.json()
}

/** A run that has already gone counts as deleted. */
export async function deleteRun(id: string): Promise<void> {
  const response = await fetch(`/api/runs/${id}`, { method: 'DELETE' })
  if (!response.ok && response.status !== 404) throw await failure(response)
}

export async function fetchInfo(signal?: AbortSignal): Promise<ApiInfo> {
  const response = await fetch('/api/info', { signal })
  if (!response.ok) throw await failure(response)
  return response.json()
}

export async function fetchProgress(runId: string, signal?: AbortSignal): Promise<RunProgress> {
  const response = await fetch(`/api/runs/${runId}/progress`, { signal })
  if (response.status === 404) throw new Error('That run is no longer saved. It may have been deleted.')
  if (!response.ok) throw await failure(response)
  return response.json()
}

/** Marks a stop on a route as done, or as not done after all. */
export async function setStopDone(runId: string, routeNumber: number, stopIndex: number, done: boolean): Promise<void> {
  const response = await fetch(`/api/runs/${runId}/routes/${routeNumber}/stops/${stopIndex}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ done }),
  })
  if (!response.ok) throw await failure(response)
}
