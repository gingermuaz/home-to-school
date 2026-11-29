import { useState } from 'react'
import ComplianceDashboard from './components/ComplianceDashboard'
import PlannerView from './components/PlannerView'

type View = 'planner' | 'compliance'

const views: { id: View; label: string }[] = [
  { id: 'planner', label: 'Route planner' },
  { id: 'compliance', label: 'Fleet compliance' },
]

export default function App() {
  const [view, setView] = useState<View>('planner')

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

      {view === 'planner' ? <PlannerView /> : <ComplianceDashboard />}
    </div>
  )
}
