import type { HorizonPoint } from './types'

// A site's own horizon: points all the way round, joined in azimuth and altitude, the last back round to the first:
// straight, or a cubic Bézier where a point has a handle (shortened where handles would overlap, so the curve never
// doubles back). The same as the server's LocalHorizon.AltitudeAt.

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
  const along = wrap(azimuth - a.azimuth)
  if (!curved(a) && !curved(b)) return a.altitude + ((b.altitude - a.altitude) * along) / span
  return curve(a, b, span, along)
}

export const curved = (p: HorizonPoint) => !!p.handleAz || !!p.handleAlt

const bezier = (p0: number, p1: number, p2: number, p3: number, t: number) => {
  const u = 1 - t
  return u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3
}

/** The handles of the segment from a to b as used (scaled down together if they'd overlap), in degrees. */
export function segmentHandles(a: HorizonPoint, b: HorizonPoint, span: number) {
  const outAz = Math.max(0, a.handleAz ?? 0)
  const inAz = Math.max(0, b.handleAz ?? 0)
  const scale = outAz + inAz > span ? span / (outAz + inAz) : 1
  return { outAz: outAz * scale, outAlt: (a.handleAlt ?? 0) * scale, inAz: inAz * scale, inAlt: (b.handleAlt ?? 0) * scale }
}

function curve(a: HorizonPoint, b: HorizonPoint, span: number, along: number) {
  const h = segmentHandles(a, b, span)
  const x1 = h.outAz
  const x2 = span - h.inAz
  let lo = 0
  let hi = 1
  for (let i = 0; i < 40; i++) {
    const mid = (lo + hi) / 2
    if (bezier(0, x1, x2, span, mid) < along) lo = mid
    else hi = mid
  }
  return bezier(a.altitude, a.altitude + h.outAlt, b.altitude - h.inAlt, b.altitude, (lo + hi) / 2)
}

/** Points sorted by azimuth (0–360), as the server keeps them, each with its handle (0, 0 for none). */
export const sortedHorizon = (points: readonly HorizonPoint[]): HorizonPoint[] =>
  points
    .map((p) => ({ azimuth: wrap(p.azimuth), altitude: p.altitude, handleAz: p.handleAz ?? 0, handleAlt: p.handleAlt ?? 0 }))
    .sort((a, b) => a.azimuth - b.azimuth)

const compass = ['N', 'NNE', 'NE', 'ENE', 'E', 'ESE', 'SE', 'SSE', 'S', 'SSW', 'SW', 'WSW', 'W', 'WNW', 'NW', 'NNW']
/** "SW" for 225°. */
export const compassPoint = (azimuth: number) => compass[Math.round(wrap(azimuth) / 22.5) % 16]
