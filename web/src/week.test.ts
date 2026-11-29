import { describe, expect, it } from 'vitest'
import type { PlanResult } from './api'
import { weekTotals } from './week'

const week = ['2026-11-30', '2026-12-01', '2026-12-02', '2026-12-03', '2026-12-04']

/** A plan reduced to the figures the week's totals read. */
const plan = (pupils: number, pupilsAssigned: number, vehiclesUsed: number, dailyCost: number) => ({
  result: { summary: { pupils, pupilsAssigned, vehiclesUsed, dailyCost } } as PlanResult,
})

describe('the week in total', () => {
  it('is nothing at all before any day is planned', () => {
    expect(weekTotals(week, {})).toEqual({ plannedDays: 0, cost: 0, peakVehicles: 0, notFitted: 0 })
  })

  it('adds up the planned days and leaves the others out', () => {
    const totals = weekTotals(week, {
      '2026-11-30': plan(54, 54, 16, 3124.5),
      '2026-12-02': plan(49, 49, 14, 2890.25),
    })

    expect(totals).toEqual({ plannedDays: 2, cost: 6014.75, peakVehicles: 16, notFitted: 0 })
  })

  it('counts pupils who could not be fitted in, across the days', () => {
    const totals = weekTotals(week, {
      '2026-11-30': plan(54, 52, 16, 3000),
      '2026-12-01': plan(51, 50, 15, 2900),
    })

    expect(totals.notFitted).toBe(3)
  })

  it('ignores a plan for a day outside the week', () => {
    const totals = weekTotals(week, { '2026-12-07': plan(54, 54, 16, 3000), '': plan(60, 60, 17, 3300) })

    expect(totals.plannedDays).toBe(0)
  })

  it('does not pick up a stray fraction of a penny', () => {
    const totals = weekTotals(week, {
      '2026-11-30': plan(1, 1, 1, 0.1),
      '2026-12-01': plan(1, 1, 1, 0.2),
    })

    expect(totals.cost).toBe(0.3)
  })
})
