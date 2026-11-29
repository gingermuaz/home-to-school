import { useEffect, useState } from 'react'
import { fetchSession, signedOutEvent, signOut, type SavedRun } from './api'
import ComplianceDashboard from './components/ComplianceDashboard'
import DispatchBoard from './components/DispatchBoard'
import PlannerView from './components/PlannerView'
import RunSheet from './components/RunSheet'
import SavedRuns from './components/SavedRuns'
import SignIn from './components/SignIn'
import { readBoardLink, readSheetLink } from './sheet'
import { describe, usePlanner } from './usePlanner'

type Session = { username: string }
type View = 'planner' | 'runs' | 'compliance'

const views: { id: View; label: string }[] = [
  { id: 'planner', label: 'Route planner' },
  { id: 'runs', label: 'Saved runs' },
  { id: 'compliance', label: 'Fleet compliance' },
]

/**
 * Decides who is looking. A driver's link opens their run sheet with no sign-in.
 * Everything else is the office's, and waits behind the sign-in page.
 */
export default function App() {
  // A run sheet and a progress board have addresses of their own, kept in the page's hash.
  const [hash, setHash] = useState(() => window.location.hash)
  const sheet = readSheetLink(hash)

  // "checking" until the API has said whether the office is signed in. Null once it has said no.
  const [session, setSession] = useState<Session | null | 'checking'>('checking')
  const [problem, setProblem] = useState<string | null>(null)

  useEffect(() => {
    const onHashChange = () => setHash(window.location.hash)
    window.addEventListener('hashchange', onHashChange)
    return () => window.removeEventListener('hashchange', onHashChange)
  }, [])

  // A driver's page never asks who is signed in: it is none of its business.
  const isDriver = sheet !== null
  useEffect(() => {
    if (isDriver) return

    const controller = new AbortController()
    fetchSession(controller.signal)
      .then(setSession)
      .catch((cause: unknown) => {
        if (!controller.signal.aborted) {
          setProblem(describe(cause))
          setSession(null)
        }
      })

    // Any request that finds the session has ended brings the sign-in page back.
    const onSignedOut = () => setSession(null)
    window.addEventListener(signedOutEvent, onSignedOut)
    return () => {
      controller.abort()
      window.removeEventListener(signedOutEvent, onSignedOut)
    }
  }, [isDriver])

  if (sheet) return <RunSheet key={sheet.token} token={sheet.token} />

  if (session === 'checking') return <p className="hint">Loading</p>

  if (!session) {
    return (
      <>
        {problem && (
          <p className="alert" role="alert">
            {problem}
          </p>
        )}
        <SignIn
          onSignedIn={(signedIn) => {
            setProblem(null)
            setSession(signedIn)
          }}
        />
      </>
    )
  }

  return (
    <Office
      session={session}
      hash={hash}
      onLeaveLink={() => setHash('')}
      onSignOut={() => {
        void signOut().finally(() => setSession(null))
      }}
    />
  )
}

interface OfficeProps {
  session: Session
  hash: string
  onLeaveLink: () => void
  onSignOut: () => void
}

/** The office's app: the planner, the saved runs with their progress boards, and fleet compliance. */
function Office({ session, hash, onLeaveLink, onSignOut }: OfficeProps) {
  const [view, setView] = useState<View>('planner')
  // Held here, above the views, so a plan is still there after a look at another tab.
  // It starts only once the office has signed in, because loading a scenario needs that.
  const planner = usePlanner()
  const board = readBoardLink(hash)

  /** Goes back to the tabs, with a clean address. */
  function show(next: View) {
    if (window.location.hash) {
      window.history.pushState(null, '', window.location.pathname + window.location.search)
    }
    onLeaveLink()
    setView(next)
  }

  function openRun(run: SavedRun) {
    planner.showRun(run)
    show('planner')
  }

  // A progress board belongs with the saved runs it is reached from.
  const active: View = board ? 'runs' : view

  return (
    <div className="shell">
      <nav className="topnav">
        <span className="wordmark">Home to School</span>
        <div className="tabs" role="tablist" aria-label="Views">
          {views.map((item) => (
            <button
              key={item.id}
              type="button"
              role="tab"
              aria-selected={active === item.id}
              className={active === item.id ? 'tab active' : 'tab'}
              onClick={() => show(item.id)}
            >
              {item.label}
            </button>
          ))}
        </div>
        <button type="button" className="sign-out" onClick={onSignOut} aria-label={`Sign out ${session.username}`}>
          Sign out
        </button>
      </nav>

      {board && <DispatchBoard key={board.runId} runId={board.runId} />}
      {!board && view === 'planner' && <PlannerView planner={planner} onShowRuns={() => show('runs')} />}
      {!board && view === 'runs' && <SavedRuns onOpen={openRun} onGoToPlanner={() => show('planner')} />}
      {!board && view === 'compliance' && <ComplianceDashboard />}
    </div>
  )
}
