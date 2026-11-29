import type { PlannedRoute, Scenario } from './api'

const pounds = new Intl.NumberFormat('en-GB', { style: 'currency', currency: 'GBP', maximumFractionDigits: 0 })
const number = new Intl.NumberFormat('en-GB', { maximumFractionDigits: 0 })

export const formatPounds = (value: number) => pounds.format(value)

export const formatNumber = (value: number) => number.format(value)

/** "07:35:03" from the API becomes "07:35". */
export const formatTime = (time: string) => time.slice(0, 5)

const dateTime = new Intl.DateTimeFormat('en-GB', {
  day: 'numeric',
  month: 'short',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
})

/** "2026-11-29T04:10:00Z" becomes "29 Nov 2026, 04:10", in the reader's own time zone. */
export const formatDateTime = (iso: string) => dateTime.format(new Date(iso))

const clock = new Intl.DateTimeFormat('en-GB', { hour: '2-digit', minute: '2-digit', second: '2-digit' })

/** A moment as a time of day on the reader's own clock: "07:16:33". */
export const formatClock = (moment: Date) => clock.format(moment)

/** Large sums in words a person would say: £529,654 becomes "£530,000". */
export function formatRoundPounds(value: number): string {
  const step = Math.abs(value) >= 100_000 ? 10_000 : 1_000
  return pounds.format(Math.round(value / step) * step)
}

export const plural = (count: number, singular: string, pluralForm = `${singular}s`) =>
  `${formatNumber(count)} ${count === 1 ? singular : pluralForm}`

export type VehicleClass = 'standard' | 'accessible'

/** Routes are coloured by whether the vehicle can carry a wheelchair user. */
export function vehicleClassOf(route: PlannedRoute, scenario: Scenario): VehicleClass {
  const vehicle = scenario.fleet.find((v) => v.id === route.vehicleId)
  return vehicle && vehicle.wheelchairSpaces > 0 ? 'accessible' : 'standard'
}

export const vehicleClassLabel: Record<VehicleClass, string> = {
  standard: 'Standard vehicle',
  accessible: 'Wheelchair-accessible vehicle',
}
