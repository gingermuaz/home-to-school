// Types mirror the compliance report the API returns (see src/HomeToSchool.Core/Compliance).

export type ComplianceStatus = 'Valid' | 'ExpiringSoon' | 'Expired' | 'NotRecorded'
export type ComplianceSubject = 'Vehicle' | 'Crew'

export interface CheckStatus {
  kind: string
  label: string
  subject: ComplianceSubject
  expiresOn: string | null
  daysRemaining: number | null
  status: ComplianceStatus
}

export interface VehicleComplianceReport {
  vehicleId: string
  vehicleType: string
  overall: ComplianceStatus
  usable: boolean
  checks: CheckStatus[]
}

export interface ComplianceReport {
  asOf: string
  warnWithinDays: number
  vehicles: VehicleComplianceReport[]
  valid: number
  expiringSoon: number
  expired: number
  notFullyRecorded: number
  unusable: number
}

export interface ComplianceQuery {
  vehicles: number
  seed: number
  asOf: string
  warnWithinDays: number
}

export async function fetchComplianceReport(query: ComplianceQuery, signal?: AbortSignal): Promise<ComplianceReport> {
  const params = new URLSearchParams({
    vehicles: String(query.vehicles),
    seed: String(query.seed),
    asOf: query.asOf,
    warnWithinDays: String(query.warnWithinDays),
  })

  const response = await fetch(`/api/compliance/sample?${params}`, { signal })
  if (!response.ok) {
    try {
      const problem = await response.json()
      const details = Object.values(problem.errors ?? {}).flat().join(' ')
      throw new Error(details || problem.title || `The server answered ${response.status}.`)
    } catch {
      throw new Error(`The server answered ${response.status}.`)
    }
  }

  return response.json()
}

// How severe each status is, worst first, for sorting and for picking a vehicle's headline problem.
export const severity: Record<ComplianceStatus, number> = {
  Expired: 0,
  NotRecorded: 1,
  ExpiringSoon: 2,
  Valid: 3,
}

export const statusLabel: Record<ComplianceStatus, string> = {
  Valid: 'In date',
  ExpiringSoon: 'Expiring soon',
  Expired: 'Expired',
  NotRecorded: 'Not recorded',
}

/** A short glyph shown with the colour, so status never relies on colour alone. */
export const statusGlyph: Record<ComplianceStatus, string> = {
  Valid: '✓',
  ExpiringSoon: '!',
  Expired: '✕',
  NotRecorded: '?',
}
