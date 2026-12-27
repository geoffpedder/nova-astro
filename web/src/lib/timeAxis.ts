// The time axis every chart of the Monitoring tab shares, so that they line up under one another.

import { clockHM, uses12h } from './clock'

/** Room beside the plot: the numbers on the left, half a time's width on the right. */
export const Left = 46
export const Right = 10

const plotWidth = (width: number) => Math.max(40, width - Left - Right)

/** Across the chart, in pixels. */
export const xOf = (t: number, [from, to]: [number, number], width: number) => Left + ((t - from) / Math.max(1, to - from)) * plotWidth(width)

/** The time at a place across the chart, kept within it. */
export const timeAt = (x: number, [from, to]: [number, number], width: number) =>
  from + Math.max(0, Math.min(1, (x - Left) / plotWidth(width))) * (to - from)

const Minute = 60_000
const Steps = [1, 2, 5, 10, 15, 30, 60, 120, 180, 240, 360, 720].map((m) => m * Minute)

const Day = 24 * 60 * Minute
/** "Sat " for a time that a clock time alone could be a day out about, else nothing. */
export const dayOf = (t: number, latest: number) => (latest - t > 0.8 * Day ? `${new Date(t).toLocaleDateString([], { weekday: 'short' })} ` : '')

/** Round times (by the wall clock) far enough apart to read; with the day, over more than one. */
export function timeTicks(range: [number, number], width: number): { t: number; text: string }[] {
  const days = range[1] - range[0] > Day
  const room = (uses12h() ? 68 : 52) + (days ? 30 : 0)
  const perMs = plotWidth(width) / Math.max(1, range[1] - range[0])
  const step = Steps.find((s) => s * perMs >= room) ?? Steps[Steps.length - 1]
  const offset = new Date(range[0]).getTimezoneOffset() * Minute
  const ticks = []
  for (let t = Math.ceil((range[0] - offset) / step) * step + offset; t <= range[1]; t += step) ticks.push({ t, text: (days ? dayOf(t, Infinity) : '') + clockHM(t) })
  return ticks
}

/** Two to five round values covering a scale, or every so much. */
export function valueTicks(low: number, high: number, every?: number): number[] {
  const rough = (high - low) / 3
  const power = 10 ** Math.floor(Math.log10(rough))
  const step = every ?? [1, 2, 2.5, 5, 10].map((m) => m * power).find((s) => s >= rough * 0.999) ?? 10 * power
  const ticks = []
  for (let i = Math.ceil(low / step - 1e-9); i * step <= high + step * 1e-9; i++) ticks.push(i * step || 0) // never -0
  return ticks
}
