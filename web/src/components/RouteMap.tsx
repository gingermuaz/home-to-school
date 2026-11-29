import L, { type FitBoundsOptions, type LatLngBoundsExpression, type LatLngTuple } from 'leaflet'
import { Fragment, useEffect, useMemo } from 'react'
import { CircleMarker, MapContainer, Marker, Polyline, TileLayer, Tooltip, useMap } from 'react-leaflet'
import type { GeoPoint, PlanResult, Scenario } from '../api'
import { formatShortDay, travelsOn } from '../dates'
import { formatNumber, formatTime, plural, vehicleClassLabel, vehicleClassOf, type VehicleClass } from '../format'

interface Props {
  scenario: Scenario
  result: PlanResult | null
  /** The day being planned, as "2026-11-30", or empty for none. */
  date: string
  selectedRoute: number | null
  onSelect: (route: number | null) => void
}

// The two data colours, checked for colour-blind separation. Keep in step with styles.css.
const colours: Record<VehicleClass, string> = { standard: '#257de0', accessible: '#f47230' }
const surface = '#ffffff'
const ink = '#12303f'

const toLatLng = (point: GeoPoint): LatLngTuple => [point.latitude, point.longitude]

// Extra room at the bottom keeps stops clear of the map key.
const fit: FitBoundsOptions = { paddingTopLeft: [32, 32], paddingBottomRight: [32, 88] }

const depotIcon = L.divIcon({ className: 'map-depot', html: '<span></span>', iconSize: [18, 18] })

const schoolIcon = (letter: string) =>
  L.divIcon({ className: 'map-school', html: `<span>${letter}</span>`, iconSize: [24, 24] })

export default function RouteMap({ scenario, result, date, selectedRoute, onSelect }: Props) {
  const routes = result?.plan.routes ?? []
  const selected = routes.find((route) => route.number === selectedRoute) ?? null

  // Pupils not travelling that day: from the plan once there is one, worked out here before then.
  const leftOut = useMemo(() => {
    if (result) return new Set(result.notTravelling.map((pupil) => pupil.pupilId))
    if (!date) return new Set<string>()
    return new Set(scenario.pupils.filter((pupil) => !travelsOn(pupil, date)).map((pupil) => pupil.id))
  }, [scenario, result, date])

  const bounds = useMemo<LatLngBoundsExpression>(() => {
    const points = selected
      ? selected.stops.map((stop) => stop.location)
      : [scenario.depot.location, ...scenario.schools.map((s) => s.location), ...scenario.pupils.map((p) => p.home)]
    return points.map(toLatLng)
  }, [scenario, selected])

  return (
    <div className="map-wrap">
      <MapContainer bounds={bounds} boundsOptions={fit} className="map" scrollWheelZoom>
        <TileLayer
          attribution='&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
          url="https://tile.openstreetmap.org/{z}/{x}/{y}.png"
        />
        <FitBounds bounds={bounds} />

        {/* Before planning: every home due to travel as a quiet dot. */}
        {!result &&
          scenario.pupils
            .filter((pupil) => !leftOut.has(pupil.id))
            .map((pupil) => (
              <CircleMarker
                key={pupil.id}
                center={toLatLng(pupil.home)}
                radius={4.5}
                pathOptions={{ color: surface, weight: 2, fillColor: ink, fillOpacity: 0.75 }}
              >
                <Tooltip>{pupil.id}</Tooltip>
              </CircleMarker>
            ))}

        {/* Homes not travelling that day: a hollow ring, told apart by shape as well as shade. */}
        {!selected &&
          scenario.pupils
            .filter((pupil) => leftOut.has(pupil.id))
            .map((pupil) => (
              <CircleMarker
                key={`away-${pupil.id}`}
                center={toLatLng(pupil.home)}
                radius={4}
                pathOptions={{ color: ink, weight: 1.5, opacity: 0.6, fillColor: surface, fillOpacity: 0.9 }}
              >
                <Tooltip>
                  {pupil.id}, not travelling{date ? ` on ${formatShortDay(date)}` : ''}
                </Tooltip>
              </CircleMarker>
            ))}

        {routes.map((route) => {
          const vehicleClass = vehicleClassOf(route, scenario)
          const dimmed = selected !== null && selected.number !== route.number
          const isSelected = selected?.number === route.number
          const path = route.path.map(toLatLng)
          const select = { click: () => onSelect(isSelected ? null : route.number) }

          return (
            // The key remounts a route when it is chosen, which draws it on top of the others.
            <Fragment key={`${route.number}-${isSelected}`}>
              {/* A white casing keeps crossing routes readable. */}
              <Polyline positions={path} pathOptions={{ color: surface, weight: isSelected ? 9 : 6, opacity: dimmed ? 0 : 0.9 }} interactive={false} />
              <Polyline
                positions={path}
                pathOptions={{ color: colours[vehicleClass], weight: isSelected ? 5 : 3, opacity: dimmed ? 0.2 : 1 }}
                eventHandlers={select}
              >
                <Tooltip sticky>
                  Route {route.number}: {route.vehicleType}
                  {route.hasPassengerAssistant ? ' with assistant' : ''}, {plural(route.rides.length, 'pupil')},{' '}
                  {formatNumber(route.distanceKm)} km
                </Tooltip>
              </Polyline>

              {!dimmed &&
                route.stops
                  .filter((stop) => stop.kind === 'Pickup')
                  .map((stop) => (
                    <CircleMarker
                      key={`${stop.pupilIds[0]}-${isSelected}`}
                      center={toLatLng(stop.location)}
                      radius={isSelected ? 7 : 5}
                      pathOptions={{ color: surface, weight: 2, fillColor: colours[vehicleClass], fillOpacity: 1 }}
                      eventHandlers={select}
                    >
                      <Tooltip>
                        {stop.pupilIds.join(', ')}, picked up {formatTime(stop.arrival)} on route {route.number}
                      </Tooltip>
                    </CircleMarker>
                  ))}
            </Fragment>
          )
        })}

        {scenario.schools.map((school) => (
          <Marker key={school.id} position={toLatLng(school.location)} icon={schoolIcon(school.id.slice(-1))} keyboard={false}>
            <Tooltip>
              {school.name}, starts {formatTime(school.bellTime)}
            </Tooltip>
          </Marker>
        ))}

        <Marker position={toLatLng(scenario.depot.location)} icon={depotIcon} keyboard={false}>
          <Tooltip>{scenario.depot.name}</Tooltip>
        </Marker>
      </MapContainer>

      <ul className="map-key" aria-label="Map key">
        {result ? (
          (Object.keys(colours) as VehicleClass[]).map((vehicleClass) => (
            <li key={vehicleClass}>
              <span className={`line-swatch ${vehicleClass}`} /> {vehicleClassLabel[vehicleClass]}
            </li>
          ))
        ) : (
          <li>
            <span className="key-home" /> Home
          </li>
        )}
        {leftOut.size > 0 && (
          <li>
            <span className="key-away" /> Not travelling
          </li>
        )}
        <li>
          <span className="key-school" /> School
        </li>
        <li>
          <span className="key-depot" /> Depot
        </li>
      </ul>
    </div>
  )
}

/** Moves the map when the thing being looked at changes: a new scenario or a selected route. */
function FitBounds({ bounds }: { bounds: LatLngBoundsExpression }) {
  const map = useMap()

  useEffect(() => {
    map.fitBounds(bounds, fit)
  }, [map, bounds])

  // Leaflet does not notice its container changing size, for example when a phone is rotated.
  useEffect(() => {
    const observer = new ResizeObserver(() => {
      map.invalidateSize()
      map.fitBounds(bounds, { ...fit, animate: false })
    })
    observer.observe(map.getContainer())
    return () => observer.disconnect()
  }, [map, bounds])

  return null
}
