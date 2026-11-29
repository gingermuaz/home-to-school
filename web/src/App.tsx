import { useEffect, useState } from 'react'
import type { SavedRun } from './api'
import ComplianceDashboard from './components/ComplianceDashboard'
import DispatchBoard from './components/DispatchBoard'
import PlannerView from './components/PlannerView'
import RunSheet from './components/RunSheet'
import SavedRuns from './components/SavedRuns'
import { readBoardLink, readSheetLink } from './sheet'
import { usePlanner } from './usePlanner'

type View = 'planner' | 'runs' | 'compliance'

const views: { id: View; label: string }[] = [
  { id: 'planner', label: 'Route planner' },
  { id: 'runs', label: 'Saved runs' },
  { id: 'compliance', label: 'Fleet compliance' },
]

export default function App() {
  const [view, setView] = useState<View>('planner')
  // Held here, above the views, so a plan is still there after a look at another tab.
  const planner = usePlanner()

  // A driver's run sheet and a run's progress board have addresses of their own, kept in
  // the page's hash, so each can be sent as a link and comes back after a reload.
  const [hash, setHash] = useState(() => window.location.hash)
  const sheet = readSheetLink(hash)
  const board = readBoardLink(hash)

  useEffect(() => {
    const onHashChange = () => setHash(window.location.hash)
    window.addEventListener('hashchange', onHashChange)
    return () => window.removeEventListener('hashchange', onHashChange)
  }, [])

  /** Goes back to the tabs, with a clean address. */
  function leaveLink() {
    if (window.location.hash) {
      window.history.pushState(null, '', window.location.pathname + window.location.search)
    }
    setHash('')
  }

  function show(next: View) {
    leaveLink()
    setView(next)
  }

  function openRun(run: SavedRun) {
    planner.showRun(run)
    show('planner')
  }

  // The run sheet stands alone: it is for a driver's phone, not for the office.
  if (sheet) {
    return <RunSheet key={`${sheet.runId}/${sheet.routeNumber}`} runId={sheet.runId} routeNumber={sheet.routeNumber} onBack={leaveLink} />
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
      </nav>

      {board && <DispatchBoard key={board.runId} runId={board.runId} />}
      {!board && view === 'planner' && <PlannerView planner={planner} onShowRuns={() => show('runs')} />}
      {!board && view === 'runs' && <SavedRuns onOpen={openRun} onGoToPlanner={() => show('planner')} />}
      {!board && view === 'compliance' && <ComplianceDashboard />}
    </div>
  )
}
