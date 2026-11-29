import type { NotTravellingReason, Pupil, Scenario } from './api'

// Dates travel as "2026-11-30" strings, the same form the API uses. They are always
// read as local calendar days, never as moments in time, so no time zone can shift them.

const dayNames = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday']

const pad = (value: number) => String(value).padStart(2, '0')

export const toIsoDate = (date: Date) => `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`

export function fromIsoDate(iso: string): Date {
  const [year, month, day] = iso.split('-').map(Number)
  return new Date(year, month - 1, day)
}

export function addDays(iso: string, days: number): string {
  const date = fromIsoDate(iso)
  date.setDate(date.getDate() + days)
  return toIsoDate(date)
}

/** The day of the week as the API names it: "Monday". */
export const dayName = (iso: string) => dayNames[fromIsoDate(iso).getDay()]

export const isWeekend = (iso: string) => [0, 6].includes(fromIsoDate(iso).getDay())

/** Monday to Friday of the week the date falls in. */
export function schoolWeek(iso: string): string[] {
  const sinceMonday = (fromIsoDate(iso).getDay() + 6) % 7
  const monday = addDays(iso, -sinceMonday)
  return [0, 1, 2, 3, 4].map((offset) => addDays(monday, offset))
}

/** Today if it is a weekday, otherwise the Monday after. */
export function nextSchoolDay(today = new Date()): string {
  const iso = toIsoDate(today)
  const day = today.getDay()
  if (day === 6) return addDays(iso, 2)
  if (day === 0) return addDays(iso, 1)
  return iso
}

const shortDay = new Intl.DateTimeFormat('en-GB', { weekday: 'short', day: 'numeric' })
const longDay = new Intl.DateTimeFormat('en-GB', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })

/** "Mon 30" */
export const formatShortDay = (iso: string) => shortDay.format(fromIsoDate(iso)).replace(',', '')

const dayMonth = new Intl.DateTimeFormat('en-GB', { weekday: 'short', day: 'numeric', month: 'short' })

/** "Mon 30 Nov" */
export const formatDayMonth = (iso: string) => dayMonth.format(fromIsoDate(iso)).replace(',', '')

/** "Monday 30 November 2026" */
export const formatLongDay = (iso: string) => longDay.format(fromIsoDate(iso)).replace(',', '')

// The three functions below mirror Pupil.HasTravelDay, Pupil.TravelsOn and Attendance.NotTravelling
// in the API. They are used to show a day at a glance before planning. The plan itself is
// always decided by the API.

/** Whether the date falls on one of the days of the week the pupil travels. */
export const hasTravelDay = (pupil: Pupil, iso: string) =>
  pupil.travelDays.length === 0 ? !isWeekend(iso) : pupil.travelDays.includes(dayName(iso))

/** Whether a pupil is due to travel on a date: it is one of their days and they are not away. */
export const travelsOn = (pupil: Pupil, iso: string) => hasTravelDay(pupil, iso) && !pupil.absences.includes(iso)

/** Who is left out of a day's plan, and why. */
export function notTravellingOn(scenario: Scenario, iso: string): { pupilId: string; reason: NotTravellingReason }[] {
  return scenario.pupils
    .filter((pupil) => !travelsOn(pupil, iso))
    .map((pupil) => ({ pupilId: pupil.id, reason: hasTravelDay(pupil, iso) ? 'Absent' : 'NotATravelDay' }))
}

/**
 * The same scenario with one pupil marked away on a date, or with that absence cancelled.
 * Nothing else changes, and the scenario passed in is left as it was.
 */
export function withAbsence(scenario: Scenario, pupilId: string, iso: string, away: boolean): Scenario {
  return {
    ...scenario,
    pupils: scenario.pupils.map((pupil) => {
      if (pupil.id !== pupilId) return pupil

      const others = pupil.absences.filter((date) => date !== iso)
      return { ...pupil, absences: away ? [...others, iso].sort() : others }
    }),
  }
}
