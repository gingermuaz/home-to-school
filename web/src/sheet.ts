// The addresses of the two pages that can be opened by a link: a driver's run sheet
// and a saved run's progress board. Both live in the page's hash.

const runIdPattern = '[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}'
const tokenPattern = '[A-Za-z0-9_-]{32}'

/**
 * The address of a run sheet inside the web app. The token is the secret in it: whoever
 * has the link can open that one route's sheet, so it is sent to the driver and nobody else.
 */
export const sheetLink = (token: string) => `#/sheet/${token}`

/** The same address in full, ready to be sent to a driver. */
export const sheetUrl = (token: string) => `${window.location.origin}${window.location.pathname}${sheetLink(token)}`

/** Reads a run sheet's token back out of the page's hash, or null if the hash is something else. */
export function readSheetLink(hash: string): { token: string } | null {
  const match = new RegExp(`^#/sheet/(${tokenPattern})$`).exec(hash)
  return match ? { token: match[1] } : null
}

/** The address of a saved run's progress board inside the web app. */
export const boardLink = (runId: string) => `#/board/${runId}`

/** Reads a progress board's address back out of the page's hash, or null if the hash is something else. */
export function readBoardLink(hash: string): { runId: string } | null {
  const match = new RegExp(`^#/board/(${runIdPattern})$`, 'i').exec(hash)
  return match ? { runId: match[1].toLowerCase() } : null
}
