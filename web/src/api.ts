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

export interface PlanResult {
  plan: { routes: PlannedRoute[]; unassignedPupilIds: string[] }
  summary: PlanSummary
  travelSource: string
  solverStatus: string
  elapsedMilliseconds: number
  warnings: string[]
  validationIssues: string[]
}

export interface PlanningOptions {
  solverTimeLimitSeconds: number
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

export async function fetchSampleScenario(pupils: number, seed: number, signal?: AbortSignal): Promise<Scenario> {
  const response = await fetch(`/api/scenarios/sample?pupils=${pupils}&seed=${seed}`, { signal })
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
