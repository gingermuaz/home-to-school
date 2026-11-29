import type { PlanResult } from './api'

export interface WeekTotals {
  /** How many of the week's days have a plan. */
  plannedDays: number
  /** What those days cost together, in pounds. */
  cost: number
  /** The most vehicles any one planned day needs. */
  peakVehicles: number
  /** Pupils due to travel who could not be fitted in, added up over the planned days. */
  notFitted: number
}

/**
 * Adds up the days of a week that have been planned. A day with no plan yet counts
 * for nothing, so the totals are for the planned days only and must be shown as such.
 */
export function weekTotals(week: string[], plans: Partial<Record<string, { result: PlanResult }>>): WeekTotals {
  const totals: WeekTotals = { plannedDays: 0, cost: 0, peakVehicles: 0, notFitted: 0 }

  for (const day of week) {
    const summary = plans[day]?.result.summary
    if (!summary) continue

    totals.plannedDays += 1
    totals.cost += summary.dailyCost
    totals.peakVehicles = Math.max(totals.peakVehicles, summary.vehiclesUsed)
    totals.notFitted += summary.pupils - summary.pupilsAssigned
  }

  // Money is added as pence, so a week of days does not pick up a stray fraction of a penny.
  totals.cost = Math.round(totals.cost * 100) / 100
  return totals
}
