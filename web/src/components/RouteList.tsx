import type { PlanResult, PlannedRoute, Scenario } from '../api'
import { formatNumber, formatPounds, formatTime, plural, vehicleClassLabel, vehicleClassOf } from '../format'
import DriverLink from './DriverLink'

interface Props {
  scenario: Scenario
  result: PlanResult
  /** The saved run this plan belongs to, if it was saved. Only a saved run has run sheets to link to. */
  savedRunId: string | null
  selectedRoute: number | null
  onSelect: (route: number | null) => void
}

export default function RouteList({ scenario, result, savedRunId, selectedRoute, onSelect }: Props) {
  const routes = result.plan.routes

  return (
    <section className="section" aria-labelledby="routes-heading">
      <h2 id="routes-heading">{plural(routes.length, 'route')}</h2>
      <p className="field-help">Choose a route to see its timetable and pick it out on the map.</p>

      <ol className="routes">
        {routes.map((route) => {
          const selected = route.number === selectedRoute
          const vehicleClass = vehicleClassOf(route, scenario)
          return (
            <li key={route.number} className={selected ? 'route selected' : 'route'}>
              <button
                type="button"
                className="route-button"
                aria-expanded={selected}
                onClick={() => onSelect(selected ? null : route.number)}
              >
                <span className={`line-swatch ${vehicleClass}`} title={vehicleClassLabel[vehicleClass]} />
                <span className="route-name">
                  <strong>Route {route.number}</strong>
                  <span>
                    {route.vehicleType}
                    {route.hasPassengerAssistant ? ' with assistant' : ''}
                  </span>
                  {route.driverName && (
                    <span className="route-driver">
                      {route.driverName} · call sign {route.callSign}
                    </span>
                  )}
                </span>
                <span className="route-figures">
                  <strong>{plural(route.rides.length, 'pupil')}</strong>
                  <span>{formatPounds(route.dailyCost)} a day</span>
                </span>
              </button>

              {selected && <Timetable route={route} vehicleClass={vehicleClass} savedRunId={savedRunId} />}
            </li>
          )
        })}
      </ol>
    </section>
  )
}

function Timetable({ route, vehicleClass, savedRunId }: { route: PlannedRoute; vehicleClass: string; savedRunId: string | null }) {
  const longest = Math.max(...route.rides.map((ride) => ride.rideMinutes))

  return (
    <div className="timetable">
      <p className="timetable-summary">
        {route.vehicleId}, {formatNumber(route.distanceKm)} km in {route.durationMinutes} minutes. Longest time on board{' '}
        {longest} minutes.
      </p>
      <ol className={`stops ${vehicleClass}`}>
        {route.stops.map((stop, index) => (
          <li key={index} className={`stop ${stop.kind.toLowerCase()}`}>
            <time>{formatTime(stop.arrival)}</time>
            <span className="stop-mark" aria-hidden="true" />
            <span className="stop-text">
              <strong>{stop.kind === 'Pickup' ? `Pick up ${stop.pupilIds.join(', ')}` : stop.label}</strong>
              {stop.kind === 'School' && <span>Drop off {stop.pupilIds.join(', ')}</span>}
              {stop.kind === 'Pickup' && <span>{stop.onBoardAfter} on board</span>}
              {stop.kind === 'Depot' && <span>{index === 0 ? 'Leave the depot' : 'Back at the depot'}</span>}
            </span>
          </li>
        ))}
      </ol>
      {savedRunId ? (
        <DriverLink key={`${savedRunId}/${route.number}`} runId={savedRunId} routeNumber={route.number} />
      ) : (
        <p className="sheet-link">Save this run to get a run sheet a driver can open on a phone.</p>
      )}
    </div>
  )
}
