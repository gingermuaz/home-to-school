import { describe, expect, it } from 'vitest'
import { boardLink, readBoardLink, readSheetLink, sheetLink } from './sheet'

const runId = '3f2b8c1e-5a47-4d09-9e6b-0c1d2e3f4a5b'
// The shape of a real token: 32 characters that are safe in a web address. Not a real one.
const token = 'Ab3_dE6-hI9kL2nO5qR8tU1wX4zA7cF0'

describe('a run sheet link', () => {
  it('reads back the token it was made from, exactly as it was', () => {
    expect(sheetLink(token)).toBe(`#/sheet/${token}`)
    expect(readSheetLink(sheetLink(token))).toEqual({ token })
  })

  it('is not read out of anything that is not a token', () => {
    const notTokens = ['', '#', '#/sheet', '#/sheet/', `#/sheet/${token.slice(1)}`, `#/sheet/${token}x`, `#/sheet/${token}/1`]
    const wrongLetters = [`#/sheet/${token.slice(1)}+`, `#/sheet/${token.slice(1)}/`, `#/sheet/${token.slice(1)}%`]
    const somethingElse = [`#/sheet/${runId}/1`, `#/other/${token}`, boardLink(runId)]

    for (const hash of [...notTokens, ...wrongLetters, ...somethingElse]) {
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
    for (const hash of ['', '#/board', '#/board/not-a-run', `#/board/${runId}/1`, sheetLink(token)]) {
      expect(readBoardLink(hash)).toBeNull()
    }
  })
})
