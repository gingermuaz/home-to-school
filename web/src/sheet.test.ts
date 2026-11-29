import { describe, expect, it } from 'vitest'
import type { PlannedRoute, Pupil, SavedRun } from './api'
import { boardLink, buildRunSheet, readBoardLink, readSheetLink, sheetLink } from './sheet'

const runId = '3f2b8c1e-5a47-4d09-9e6b-0c1d2e3f4a5b'
const home = { latitude: 52.49, longitude: -1.89 }

const pupil = (id: string, needs: Partial<Pupil> = {}): Pupil => ({
  id,
  home,
  schoolId: 'SCH-A',
  usesWheelchair: false,
  needsPassengerAssistant: false,
  mustTravelAlone: false,
  maxRideMinutes: 75,
  travelDays: [],
  absences: [],
  ...needs,
})

const route: PlannedRoute = {
  number: 2,
  vehicleId: 'WAV-PA-01',
  vehicleType: 'Wheelchair-accessible vehicle',
  hasPassengerAssistant: true,
  distanceKm: 18.4,
  durationMinutes: 71,
  dailyCost: 234.5,
  path: [],
  stops: [
    { kind: 'Depot', label: 'Operator depot', location: home, arrival: '07:40:00', departure: '07:42:00', pupilIds: [], onBoardAfter: 0 },
    { kind: 'Pickup', label: 'Home of P-001', location: home, arrival: '07:55:00', departure: '08:00:00', pupilIds: ['P-001'], onBoardAfter: 1 },
    { kind: 'Pickup', label: 'Home of P-002, P-003', location: home, arrival: '08:10:00', departure: '08:14:00', pupilIds: ['P-002', 'P-003'], onBoardAfter: 3 },
    { kind: 'School', label: 'Demo School A', location: home, arrival: '08:32:00', departure: '08:38:00', pupilIds: ['P-001', 'P-002', 'P-003'], onBoardAfter: 0 },
    { kind: 'Depot', label: 'Operator depot', location: home, arrival: '08:51:00', departure: '08:51:00', pupilIds: [], onBoardAfter: 0 },
  ],
  rides: ['P-001', 'P-002', 'P-003'].map((pupilId) => ({
    pupilId,
    schoolId: 'SCH-A',
    pickupTime: '07:55:00',
    arrivalTime: '08:32:00',
    rideMinutes: 37,
    directMinutes: 20,
  })),
}

const run = (travelSource = 'straight-line estimate', serviceDate: string | null = '2026-11-30'): SavedRun =>
  ({
    id: runId,
    createdAtUtc: '2026-11-29T06:00:00Z',
    name: 'Monday morning',
    scenario: {
      name: 'Test scenario',
      depot: { name: 'Operator depot', location: home },
      schools: [{ id: 'SCH-A', name: 'Demo School A', location: home, bellTime: '08:45:00' }],
      pupils: [
        pupil('P-001', { usesWheelchair: true, needsPassengerAssistant: true }),
        pupil('P-002'),
        pupil('P-003', { mustTravelAlone: true }),
      ],
      fleet: [],
    },
    options: { solverTimeLimitSeconds: 5, serviceDate },
    result: { plan: { routes: [route], unassignedPupilIds: [] }, travelSource },
  }) as unknown as SavedRun

describe('a run sheet', () => {
  it('sets out the route in the order it is driven, with when to leave and when to be back', () => {
    const sheet = buildRunSheet(run(), 2)!

    expect(sheet.stops.map((stop) => `${stop.time} ${stop.title}`)).toEqual([
      '07:42 Leave the depot',
      '07:55 Pick up P-001',
      '08:10 Pick up P-002, P-003',
      '08:32 Demo School A',
      '08:51 Back at the depot',
    ])
    expect(sheet.leaves).toBe('07:42')
    expect(sheet.back).toBe('08:51')
  })

  it('says what the driver needs to know about a pupil where they board, and nothing for the others', () => {
    const sheet = buildRunSheet(run(), 2)!

    expect(sheet.stops[1].needs).toEqual(['P-001: wheelchair, needs the assistant'])
    expect(sheet.stops[2].needs).toEqual(['P-003: travels alone'])
    expect(sheet.stops[3].needs).toEqual([])
  })

  it('says who gets off at a school and when it starts', () => {
    expect(buildRunSheet(run(), 2)!.stops[3].detail).toBe('Drop off P-001, P-002, P-003. School starts at 08:45.')
  })

  it('names the vehicle, its crew, the day and the size of the run', () => {
    const sheet = buildRunSheet(run(), 2)!

    expect(sheet.vehicle).toBe('Wheelchair-accessible vehicle with passenger assistant')
    expect(sheet.vehicleId).toBe('WAV-PA-01')
    expect(sheet.date).toBe('2026-11-30')
    expect(sheet.pupils).toBe(3)
    expect(sheet.schools).toBe(1)
  })

  it('owns up when its times are estimates, and only then', () => {
    expect(buildRunSheet(run('straight-line estimate'), 2)!.timesAreEstimates).toBe(true)
    expect(buildRunSheet(run('OSRM'), 2)!.timesAreEstimates).toBe(false)
  })

  it('has no date when the run was planned without one', () => {
    expect(buildRunSheet(run('OSRM', null), 2)!.date).toBeNull()
  })

  it('is nothing for a route the run does not have', () => {
    expect(buildRunSheet(run(), 9)).toBeNull()
  })
})

describe('a run sheet link', () => {
  it('reads back what it was made from', () => {
    expect(sheetLink(runId, 2)).toBe(`#/sheet/${runId}/2`)
    expect(readSheetLink(sheetLink(runId, 2))).toEqual({ runId, routeNumber: 2 })
    expect(readSheetLink(sheetLink(runId.toUpperCase(), 14))).toEqual({ runId, routeNumber: 14 })
  })

  it('is not read out of anything else', () => {
    for (const hash of ['', '#', '#/sheet', `#/sheet/${runId}`, `#/sheet/${runId}/0`, `#/sheet/${runId}/x`, '#/sheet/not-a-run/1', `#/other/${runId}/1`, `#/sheet/${runId}/1/extra`]) {
      expect(readSheetLink(hash)).toBeNull()
    }
  })
})

describe('a progress board link', () => {
  it('reads back what it was made from', () => {
    expect(boardLink(runId)).toBe(`#/board/${runId}`)
    expect(readBoardLink(boardLink(runId))).toEqual({ runId })
    expect(readBoardLink(boardLink(runId.toUpperCase()))).toEqual({ runId })
  })

  it('is not read out of anything else, a run sheet link included', () => {
    for (const hash of ['', '#/board', '#/board/not-a-run', `#/board/${runId}/1`, sheetLink(runId, 1)]) {
      expect(readBoardLink(hash)).toBeNull()
    }
    expect(readSheetLink(boardLink(runId))).toBeNull()
  })
})
