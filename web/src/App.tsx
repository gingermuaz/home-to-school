import { useState } from 'react'
import type { SavedRun } from './api'
import ComplianceDashboard from './components/ComplianceDashboard'
import PlannerView from './components/PlannerView'
import SavedRuns from './components/SavedRuns'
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

  function openRun(run: SavedRun) {
    planner.showRun(run)
    setView('planner')
  }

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
              aria-selected={view === item.id}
              className={view === item.id ? 'tab active' : 'tab'}
              onClick={() => setView(item.id)}
            >
              {item.label}
            </button>
          ))}
        </div>
      </nav>

      {view === 'planner' && <PlannerView planner={planner} onShowRuns={() => setView('runs')} />}
      {view === 'runs' && <SavedRuns onOpen={openRun} onGoToPlanner={() => setView('planner')} />}
      {view === 'compliance' && <ComplianceDashboard />}
    </div>
  )
}
