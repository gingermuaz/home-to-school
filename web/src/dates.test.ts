import { describe, expect, it } from 'vitest'
import type { Pupil, Scenario } from './api'
import {
  addDays,
  dayName,
  formatDayMonth,
  formatLongDay,
  formatShortDay,
  fromIsoDate,
  hasTravelDay,
  isWeekend,
  nextSchoolDay,
  notTravellingOn,
  schoolWeek,
  toIsoDate,
  travelsOn,
  withAbsence,
} from './dates'

// 30 November 2026 is a Monday.
const monday = '2026-11-30'
const tuesday = '2026-12-01'
const saturday = '2026-12-05'

const pupil = (id: string, travelDays: string[] = [], absences: string[] = []): Pupil => ({
  id,
  home: { latitude: 52.49, longitude: -1.89 },
  schoolId: 'SCH-A',
  usesWheelchair: false,
  needsPassengerAssistant: false,
  mustTravelAlone: false,
  maxRideMinutes: 75,
  travelDays,
  absences,
})

const scenario = (...pupils: Pupil[]): Scenario => ({
  name: 'Test scenario',
  depot: { name: 'Depot', location: { latitude: 52.48, longitude: -1.9 } },
  schools: [],
  pupils,
  fleet: [],
  drivers: [],
})

describe('calendar dates', () => {
  it('reads and writes a date without moving it', () => {
    expect(toIsoDate(fromIsoDate(monday))).toBe(monday)
    expect(toIsoDate(new Date(2026, 0, 5))).toBe('2026-01-05')
  })

  it('adds days across the end of a month, the end of a year and a clock change', () => {
    expect(addDays(monday, 1)).toBe(tuesday)
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01')
    expect(addDays('2026-03-01', -1)).toBe('2026-02-28')
    // The clocks go back on 25 October 2026 and forward on 28 March 2027 in the UK.
    expect(addDays('2026-10-24', 2)).toBe('2026-10-26')
    expect(addDays('2027-03-27', 2)).toBe('2027-03-29')
  })

  it('names the day of the week as the API does', () => {
    expect(dayName(monday)).toBe('Monday')
    expect(dayName(saturday)).toBe('Saturday')
    expect(isWeekend(saturday)).toBe(true)
    expect(isWeekend('2026-12-06')).toBe(true)
    expect(isWeekend(monday)).toBe(false)
  })

  it('gives Monday to Friday of the week a date falls in', () => {
    const week = ['2026-11-30', '2026-12-01', '2026-12-02', '2026-12-03', '2026-12-04']

    expect(schoolWeek(monday)).toEqual(week)
    expect(schoolWeek('2026-12-02')).toEqual(week)
    expect(schoolWeek(saturday)).toEqual(week)
    // A Sunday belongs to the week before it, not the week after.
    expect(schoolWeek('2026-12-06')).toEqual(week)
  })

  it('picks today on a weekday and the Monday after at a weekend', () => {
    expect(nextSchoolDay(fromIsoDate('2026-12-04'))).toBe('2026-12-04')
    expect(nextSchoolDay(fromIsoDate(saturday))).toBe('2026-12-07')
    expect(nextSchoolDay(fromIsoDate('2026-12-06'))).toBe('2026-12-07')
  })

  it('writes a day out for a reader', () => {
    expect(formatShortDay(monday)).toBe('Mon 30')
    expect(formatDayMonth(monday)).toBe('Mon 30 Nov')
    expect(formatLongDay(monday)).toBe('Monday 30 November 2026')
  })
})

describe('who is due to travel', () => {
  it('has a pupil with no pattern travel every weekday and never at the weekend', () => {
    const everyDay = pupil('P-001')

    for (const day of schoolWeek(monday)) {
      expect(travelsOn(everyDay, day)).toBe(true)
    }
    expect(travelsOn(everyDay, saturday)).toBe(false)
  })

  it('has a pupil with a pattern travel only on those days', () => {
    const partWeek = pupil('P-001', ['Monday', 'Wednesday'])

    expect(travelsOn(partWeek, monday)).toBe(true)
    expect(travelsOn(partWeek, tuesday)).toBe(false)
    expect(hasTravelDay(partWeek, tuesday)).toBe(false)
  })

  it('takes a pupil out for the date of an absence only', () => {
    const away = pupil('P-001', [], [tuesday])

    expect(travelsOn(away, monday)).toBe(true)
    expect(travelsOn(away, tuesday)).toBe(false)
    expect(hasTravelDay(away, tuesday)).toBe(true)
    expect(travelsOn(away, addDays(tuesday, 7))).toBe(true)
  })

  it('lists who is left out of a day, with the reason, in scenario order', () => {
    const day = scenario(pupil('P-001', ['Tuesday']), pupil('P-002'), pupil('P-003', [], [monday]))

    expect(notTravellingOn(day, monday)).toEqual([
      { pupilId: 'P-001', reason: 'NotATravelDay' },
      { pupilId: 'P-003', reason: 'Absent' },
    ])
    expect(notTravellingOn(day, tuesday)).toEqual([])
  })
})

describe('marking a pupil away', () => {
  const before = scenario(pupil('P-001'), pupil('P-002', [], ['2026-12-03']))

  it('adds the date to that pupil alone and leaves the original untouched', () => {
    const after = withAbsence(before, 'P-001', monday, true)

    expect(after.pupils[0].absences).toEqual([monday])
    expect(after.pupils[1]).toBe(before.pupils[1])
    expect(before.pupils[0].absences).toEqual([])
    expect(travelsOn(after.pupils[0], monday)).toBe(false)
  })

  it('keeps absences in date order and never lists a date twice', () => {
    const once = withAbsence(before, 'P-002', monday, true)
    const twice = withAbsence(once, 'P-002', monday, true)

    expect(twice.pupils[1].absences).toEqual([monday, '2026-12-03'])
  })

  it('cancels an absence for that date only', () => {
    const marked = withAbsence(before, 'P-002', monday, true)
    const cancelled = withAbsence(marked, 'P-002', monday, false)

    expect(cancelled.pupils[1].absences).toEqual(['2026-12-03'])
    expect(travelsOn(cancelled.pupils[1], monday)).toBe(true)
  })

  it('changes nothing for a pupil who is not in the scenario', () => {
    expect(withAbsence(before, 'P-999', monday, true).pupils).toEqual(before.pupils)
  })
})
