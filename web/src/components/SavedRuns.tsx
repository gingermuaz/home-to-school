import { useEffect, useState } from 'react'
import { deleteRun, fetchInfo, fetchRun, fetchRuns, type SavedRun, type SavedRunSummary } from '../api'
import { formatDateTime, formatNumber, formatPounds, plural } from '../format'
import { boardLink } from '../sheet'
import { describe } from '../usePlanner'

interface Props {
  onOpen: (run: SavedRun) => void
  onGoToPlanner: () => void
}

/** The most the API returns in one list. */
const listLimit = 50

export default function SavedRuns({ onOpen, onGoToPlanner }: Props) {
  const [runs, setRuns] = useState<SavedRunSummary[] | null>(null)
  const [store, setStore] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [busy, setBusy] = useState<string | null>(null)
  const [confirming, setConfirming] = useState<string | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    Promise.all([fetchRuns(controller.signal), fetchInfo(controller.signal)])
      .then(([list, info]) => {
        setRuns(list)
        setStore(info.runStore)
      })
      .catch((cause: unknown) => {
        if (!controller.signal.aborted) setError(describe(cause))
      })
    return () => controller.abort()
  }, [])

  async function open(run: SavedRunSummary) {
    setError(null)
    setNotice(null)
    setBusy(run.id)
    try {
      onOpen(await fetchRun(run.id))
    } catch (cause) {
      setError(describe(cause))
      setBusy(null)
    }
  }

  async function remove(run: SavedRunSummary) {
    setError(null)
    setNotice(null)
    setBusy(run.id)
    try {
      await deleteRun(run.id)
      setRuns((current) => current?.filter((item) => item.id !== run.id) ?? null)
      setNotice(`Deleted “${run.name}”.`)
    } catch (cause) {
      setError(describe(cause))
    } finally {
      setBusy(null)
      setConfirming(null)
    }
  }

  return (
    <div className="page">
      <header className="masthead">
        <p>Runs you chose to keep, each with the scenario and settings that produced it.</p>
        <p className="notice">Every pupil, address and price here is made up.</p>
      </header>

      {error && (
        <p className="alert" role="alert">
          {error}
        </p>
      )}

      {!runs && !error && <p className="hint">Loading saved runs</p>}

      {runs && (
        <section className="section" aria-labelledby="runs-heading">
          <h2 id="runs-heading">{runs.length === 0 ? 'No saved runs yet' : plural(runs.length, 'saved run')}</h2>

          {store === 'in-memory' && (
            <p className="store-note">
              <span className="chip warn">
                <span aria-hidden="true">!</span> Kept in memory
              </span>
              <span>Runs are lost when the app restarts. Start it with a database to keep them.</span>
            </p>
          )}
          {store !== null && store !== 'in-memory' && <p className="store-note">Runs are kept in {store}.</p>}

          <p className="notice-line" role="status">
            {notice}
          </p>

          {runs.length === 0 ? (
            <div className="empty">
              <p>On the route planner, name a run before planning it and it will be listed here.</p>
              <button type="button" className="button" onClick={onGoToPlanner}>
                Go to the route planner
              </button>
            </div>
          ) : (
            <>
              <p className="caveat">
                Savings are measured against every pupil travelling alone, a worst case used as a yardstick, so real
                savings will be smaller. Where travel times are an estimate, the figures are not based on real roads.
              </p>

              <div className="runs-head" aria-hidden="true">
                <span>Run</span>
                <span>Pupils planned</span>
                <span className="number">Vehicles</span>
                <span className="number">Cost a day</span>
                <span className="number">Saving a day</span>
                <span>Travel times</span>
              </div>

              <ul className="runs">
                {runs.map((run) => (
                  <li key={run.id} className="run">
                    <div className="run-name">
                      <strong>{run.name}</strong>
                      <span>{formatDateTime(run.createdAtUtc)}</span>
                    </div>

                    <dl className="run-figures">
                      <div>
                        <dt>Pupils planned</dt>
                        <dd className="pupils">
                          {formatNumber(run.pupilsAssigned)} of {formatNumber(run.pupils)}
                          {run.pupilsAssigned < run.pupils && (
                            <span className="chip warn">
                              <span aria-hidden="true">!</span> {formatNumber(run.pupils - run.pupilsAssigned)} left out
                            </span>
                          )}
                        </dd>
                      </div>
                      <div className="number">
                        <dt>Vehicles</dt>
                        <dd>{formatNumber(run.vehiclesUsed)}</dd>
                      </div>
                      <div className="number">
                        <dt>Cost a day</dt>
                        <dd>{formatPounds(run.dailyCost)}</dd>
                      </div>
                      <div className="number">
                        <dt>Saving a day</dt>
                        <dd>{formatPounds(run.dailySaving)}</dd>
                      </div>
                      <div className="travel">
                        <dt>Travel times</dt>
                        <dd>{describeTravel(run.travelSource)}</dd>
                      </div>
                    </dl>

                    {confirming === run.id ? (
                      <div className="run-actions">
                        <span className="confirm">Delete this run?</span>
                        <button
                          type="button"
                          className="button small danger"
                          disabled={busy === run.id}
                          onClick={() => void remove(run)}
                        >
                          Delete
                        </button>
                        <button
                          type="button"
                          className="button small"
                          disabled={busy === run.id}
                          // Focus moves to the safe choice, since the button just pressed has gone.
                          ref={(button) => button?.focus()}
                          onClick={() => setConfirming(null)}
                        >
                          Keep
                        </button>
                      </div>
                    ) : (
                      <div className="run-actions">
                        <button
                          type="button"
                          className="button small"
                          disabled={busy !== null}
                          aria-label={`Open ${run.name}`}
                          onClick={() => void open(run)}
                        >
                          {busy === run.id ? 'Opening' : 'Open'}
                        </button>
                        <a className="button small" href={boardLink(run.id)} aria-label={`Progress of ${run.name}`}>
                          Progress
                        </a>
                        <button
                          type="button"
                          className="button small"
                          disabled={busy !== null}
                          aria-label={`Delete ${run.name}`}
                          onClick={() => setConfirming(run.id)}
                        >
                          Delete
                        </button>
                      </div>
                    )}
                  </li>
                ))}
              </ul>

              {runs.length >= listLimit && (
                <p className="field-help">Showing the {listLimit} most recent runs.</p>
              )}
            </>
          )}
        </section>
      )}
    </div>
  )
}

/** "straight-line estimate" becomes "Straight-line estimate"; OSRM is named as real roads. */
function describeTravel(source: string): string {
  if (source === 'OSRM') return 'Real roads (OSRM)'
  return source.charAt(0).toUpperCase() + source.slice(1)
}
