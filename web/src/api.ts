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
  drivers: Driver[]
  /** Where the schools come from when they are real, for the attribution; null when they are made up. */
  schoolSource?: string | null
}

/** The areas a sample scenario can be built around, and where their real schools come from. */
export interface AreaList {
  areas: string[]
  source: string
}

/** A driver, linked to a vehicle and its routes by a call sign. The name is made up. */
export interface Driver {
  id: string
  name: string
  callSign: string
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
  /** The call sign the route runs under, empty when drivers are not in use. */
  callSign: string
  /** The driver on the call sign, or null when drivers are not in use. */
  driverName: string | null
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
  callSign: string | null
  driverName: string | null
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

/** Sent to the window when the API says the office is not signed in, so the app can show the sign-in page. */
export const signedOutEvent = 'home-to-school:signed-out'

/** A request made as the office. If the session has ended, the app is told and the caller gets a plain message. */
async function ask(input: string, init?: RequestInit): Promise<Response> {
  const response = await fetch(input, init)
  if (response.status === 401) {
    window.dispatchEvent(new Event(signedOutEvent))
    throw new Error('You are signed out. Sign in to carry on.')
  }
  return response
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

/**
 * With a date, a few pupils are given made-up absences in the fortnight from that week's Monday.
 * With an area, the schools are real special schools there; empty makes the schools up too.
 */
export async function fetchSampleScenario(
  pupils: number,
  seed: number,
  weekOf: string,
  area: string,
  signal?: AbortSignal,
): Promise<Scenario> {
  const week = weekOf ? `&weekOf=${weekOf}` : ''
  const where = area ? `&area=${encodeURIComponent(area)}` : ''
  const response = await ask(`/api/scenarios/sample?pupils=${pupils}&seed=${seed}${week}${where}`, { signal })
  if (!response.ok) throw await failure(response)
  return response.json()
}

export async function fetchAreas(signal?: AbortSignal): Promise<AreaList> {
  const response = await ask('/api/areas', { signal })
  if (!response.ok) throw await failure(response)
  return response.json()
}

export async function requestPlan(scenario: Scenario, options: PlanningOptions, signal?: AbortSignal): Promise<PlanResult> {
  const response = await ask('/api/plans', {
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
  const response = await ask('/api/runs', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ name, scenario, options }),
    signal,
  })
  if (!response.ok) throw await failure(response)
  return response.json()
}

export async function fetchRuns(signal?: AbortSignal): Promise<SavedRunSummary[]> {
  const response = await ask('/api/runs', { signal })
  if (!response.ok) throw await failure(response)
  return response.json()
}

export async function fetchRun(id: string, signal?: AbortSignal): Promise<SavedRun> {
  const response = await ask(`/api/runs/${id}`, { signal })
  if (response.status === 404) throw new Error('That run is no longer saved. It may have been deleted.')
  if (!response.ok) throw await failure(response)
  return response.json()
}

/** A run that has already gone counts as deleted. */
export async function deleteRun(id: string): Promise<void> {
  const response = await ask(`/api/runs/${id}`, { method: 'DELETE' })
  if (!response.ok && response.status !== 404) throw await failure(response)
}

export async function fetchInfo(signal?: AbortSignal): Promise<ApiInfo> {
  const response = await ask('/api/info', { signal })
  if (!response.ok) throw await failure(response)
  return response.json()
}

export async function fetchProgress(runId: string, signal?: AbortSignal): Promise<RunProgress> {
  const response = await ask(`/api/runs/${runId}/progress`, { signal })
  if (response.status === 404) throw new Error('That run is no longer saved. It may have been deleted.')
  if (!response.ok) throw await failure(response)
  return response.json()
}

/** One line of a driver's run sheet, as the API sets it out. */
export interface SheetStop {
  index: number
  time: string
  kind: StopKind
  title: string
  detail: string
  needs: string[]
  done: boolean
}

/** Everything a driver needs for one route. The API builds it, and sends nothing about any other route. */
export interface DriverSheet {
  runName: string
  routeNumber: number
  date: string | null
  callSign: string | null
  driverName: string | null
  vehicle: string
  vehicleId: string
  pupils: number
  schools: number
  leaves: string
  back: string
  timesAreEstimates: boolean
  stops: SheetStop[]
}

// A driver has no account. The token in their link is what the API goes by, so these
// two calls are made as nobody in particular and do not use ask().

export async function fetchSheet(token: string, signal?: AbortSignal): Promise<DriverSheet> {
  const response = await fetch(`/api/sheets/${token}`, { signal })
  if (response.status === 404) throw new Error('This link does not open a run sheet. It may have expired, or the run may have been deleted. Ask the office for a new one.')
  if (!response.ok) throw await failure(response)
  return response.json()
}

/** Marks a stop on the driver's own route as done, or as not done after all. */
export async function markSheetStop(token: string, stopIndex: number, done: boolean): Promise<void> {
  const response = await fetch(`/api/sheets/${token}/stops/${stopIndex}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ done }),
  })
  if (!response.ok) throw await failure(response)
}

/** Makes a new link to one route's run sheet. The token comes back once, here, and cannot be asked for again. */
export async function createSheetLink(runId: string, routeNumber: number): Promise<{ token: string; expiresAtUtc: string }> {
  const response = await ask(`/api/runs/${runId}/routes/${routeNumber}/sheet-link`, { method: 'POST' })
  if (!response.ok) throw await failure(response)
  return response.json()
}

// Signing in and out. These talk about the session itself, so they do not use ask().

/** Who is signed in, or null if nobody is. */
export async function fetchSession(signal?: AbortSignal): Promise<{ username: string } | null> {
  const response = await fetch('/api/session', { signal })
  if (!response.ok) throw await failure(response)

  const session = (await response.json()) as { username: string | null }
  return session.username ? { username: session.username } : null
}

export async function signIn(username: string, password: string): Promise<{ username: string }> {
  const response = await fetch('/api/session', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ username, password }),
  })
  if (response.status === 401) throw new Error('That username or password is not right.')
  if (response.status === 429) throw new Error('Too many tries. Wait a minute, then try again.')
  if (!response.ok) throw await failure(response)
  return response.json()
}

export async function signOut(): Promise<void> {
  await fetch('/api/session', { method: 'DELETE' })
}
