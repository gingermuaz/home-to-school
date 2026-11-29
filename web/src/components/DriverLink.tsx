import { useState } from 'react'
import { createSheetLink } from '../api'
import { formatDateTime } from '../format'
import { sheetUrl } from '../sheet'
import { describe } from '../usePlanner'

interface Props {
  runId: string
  routeNumber: number
  /** In a list of routes, where the route is already named beside it, the button says less. */
  compact?: boolean
}

/**
 * Makes a private link to one route's run sheet, for the office to send to its driver.
 * A link is made only when asked for, because each one is a key: whoever holds it can
 * open that route's sheet and mark its stops.
 */
export default function DriverLink({ runId, routeNumber, compact = false }: Props) {
  const [link, setLink] = useState<{ url: string; expiresAtUtc: string } | null>(null)
  const [making, setMaking] = useState(false)
  const [copied, setCopied] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function make() {
    setMaking(true)
    setError(null)
    try {
      const made = await createSheetLink(runId, routeNumber)
      setLink({ url: sheetUrl(made.token), expiresAtUtc: made.expiresAtUtc })
    } catch (cause) {
      setError(describe(cause))
    } finally {
      setMaking(false)
    }
  }

  async function copy() {
    if (!link) return
    try {
      await navigator.clipboard.writeText(link.url)
      setCopied(true)
    } catch {
      setError('Could not copy the link. Select it and copy it by hand.')
    }
  }

  if (!link) {
    return (
      <div className="driver-link">
        <button
          type="button"
          className="button small"
          disabled={making}
          aria-label={`Make a link for the driver of route ${routeNumber}`}
          onClick={() => void make()}
        >
          {making ? 'Making the link' : compact ? 'Driver link' : `Make a link for the driver of route ${routeNumber}`}
        </button>
        {error && (
          <p className="alert" role="alert">
            {error}
          </p>
        )}
      </div>
    )
  }

  return (
    <div className="driver-link made">
      <label>
        Link for the driver of route {routeNumber}
        <input type="text" readOnly value={link.url} onFocus={(event) => event.target.select()} />
      </label>
      <div className="driver-link-actions">
        <button type="button" className="button small" onClick={() => void copy()}>
          {copied ? 'Copied' : 'Copy the link'}
        </button>
        <a className="button small" href={link.url} target="_blank" rel="noreferrer">
          Open the run sheet
        </a>
      </div>
      <p className="field-help" role="status">
        Send it to the driver and nobody else. Whoever has it can open this route’s run sheet and mark its stops,
        without signing in, until {formatDateTime(link.expiresAtUtc)}.
      </p>
      {error && (
        <p className="alert" role="alert">
          {error}
        </p>
      )}
    </div>
  )
}
