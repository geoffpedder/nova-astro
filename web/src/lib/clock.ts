// Clock times in the page: 12- or 24-hour as set in the power menu (one setting on the mini PC, for every browser),
// or "auto", where each browser's language decides.

import { nova } from './state.svelte'

export type ClockChoice = 'auto' | '12' | '24'

function withClock(options: Intl.DateTimeFormatOptions): Intl.DateTimeFormatOptions {
  // Always an explicit cycle, and no leading zero on a 12-hour clock ("9:30 PM", "09:30" on a 24-hour one).
  return uses12h() ? { ...options, hour: 'numeric', hourCycle: 'h12' } : { ...options, hour: '2-digit', hourCycle: 'h23' }
}

/** Hours, minutes and seconds ("21:04:37", "9:04:37 PM"). */
export function clockTime(when: string | number | Date): string {
  return new Date(when).toLocaleTimeString([], withClock({ minute: '2-digit', second: '2-digit' }))
}

/** Hours and minutes ("21:04", "9:04 PM"). */
export function clockHM(when: string | number | Date): string {
  return new Date(when).toLocaleTimeString([], withClock({ minute: '2-digit' }))
}

/** Day and time ("9 Dec, 21:04", "Dec 9, 9:04 PM"). */
export function clockDateTime(when: string | number | Date): string {
  return new Date(when).toLocaleString([], withClock({ month: 'short', day: 'numeric', minute: '2-digit' }))
}

/** Whether times show with AM/PM: the setting, or with "auto" this browser's language. */
export function uses12h(): boolean {
  const clock = nova.status?.clock ?? 'auto'
  if (clock !== 'auto') return clock === '12'
  const cycle = new Intl.DateTimeFormat([], { hour: 'numeric' }).resolvedOptions().hourCycle
  return cycle === 'h11' || cycle === 'h12'
}

/** A short hour for chart labels: "18:00", or "6 PM" on a 12-hour clock. */
export function clockHour(when: string | number | Date): string {
  const d = new Date(when)
  return uses12h() ? d.toLocaleTimeString([], { hour: 'numeric', hourCycle: 'h12' }) : `${pad(d.getHours())}:00`
}

const pad = (n: number) => String(n).padStart(2, '0')

/** "21:30" (what plans store) as the clock shows it: "21:30" or "9:30 PM". */
export function formatTimeOfDay(value: string): string {
  const [h, m] = value.split(':').map(Number)
  if (!Number.isFinite(h) || !Number.isFinite(m)) return value
  if (!uses12h()) return `${pad(h)}:${pad(m)}`
  return new Date(2000, 0, 1, h, m).toLocaleTimeString([], { hour: 'numeric', minute: '2-digit', hourCycle: 'h12' })
}

/** A typed time ("21:30", "2130", "9:30 pm", "9pm") as "HH:mm", or null when it isn't one. */
export function parseTimeOfDay(text: string): string | null {
  const m = text
    .trim()
    .toLowerCase()
    .replace(/\./g, '')
    .match(/^(\d{1,2})(?:[:h ]?(\d{2}))?\s*(am|pm|a|p)?$/)
  if (!m) return null
  let hours = Number(m[1])
  const minutes = m[2] ? Number(m[2]) : 0
  if (minutes > 59) return null
  if (m[3]) {
    if (hours < 1 || hours > 12) return null
    hours = (hours % 12) + (m[3].startsWith('p') ? 12 : 0)
  } else if (hours > 23) return null
  return `${pad(hours)}:${pad(minutes)}`
}
