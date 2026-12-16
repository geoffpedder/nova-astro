import type { HorizonPoint } from './types'

// A site's own horizon: points all the way round, joined by straight lines (azimuth against altitude), the last
// back round to the first. The same as the server's LocalHorizon.AltitudeAt.

// Already 0–360 is left alone: adding and taking off 360 turns 154.9 into 154.89999….
const wrap = (degrees: number) => (degrees >= 0 && degrees < 360 ? degrees : ((degrees % 360) + 360) % 360)

/** The skyline's altitude in a direction (azimuth from north through east); 0 with no points. */
export function horizonAltitude(points: readonly HorizonPoint[], azimuth: number): number {
  if (points.length === 0) return 0
  if (points.length === 1) return points[0].altitude
  azimuth = wrap(azimuth)
  let after = 0
  while (after < points.length && points[after].azimuth < azimuth) after++
  const [a, b] = after === 0 || after === points.length ? [points[points.length - 1], points[0]] : [points[after - 1], points[after]]
  const span = wrap(b.azimuth - a.azimuth)
  if (span < 1e-9) return Math.max(a.altitude, b.altitude)
  return a.altitude + ((b.altitude - a.altitude) * wrap(azimuth - a.azimuth)) / span
}

/** Points sorted by azimuth (0–360), as the server keeps them. */
export const sortedHorizon = (points: readonly HorizonPoint[]): HorizonPoint[] =>
  points.map((p) => ({ azimuth: wrap(p.azimuth), altitude: p.altitude })).sort((a, b) => a.azimuth - b.azimuth)

const compass = ['N', 'NNE', 'NE', 'ENE', 'E', 'ESE', 'SE', 'SSE', 'S', 'SSW', 'SW', 'WSW', 'W', 'WNW', 'NW', 'NNW']
/** "SW" for 225°. */
export const compassPoint = (azimuth: number) => compass[Math.round(wrap(azimuth) / 22.5) % 16]
