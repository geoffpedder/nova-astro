// Clock times in the page: 12- or 24-hour as set in the power menu (one setting on the mini PC, for every browser),
// or "auto", where each browser's language decides.

import { nova } from './state.svelte'

export type ClockChoice = 'auto' | '12' | '24'

function withClock(options: Intl.DateTimeFormatOptions): Intl.DateTimeFormatOptions {
  const clock = nova.status?.clock ?? 'auto'
  return clock === 'auto' ? options : { ...options, hourCycle: clock === '12' ? 'h12' : 'h23' }
}

/** Hours, minutes and seconds ("21:04:37", "9:04:37 PM"). */
export function clockTime(when: string | number | Date): string {
  return new Date(when).toLocaleTimeString([], withClock({ hour: 'numeric', minute: '2-digit', second: '2-digit' }))
}

/** Hours and minutes ("21:04", "9:04 PM"). */
export function clockHM(when: string | number | Date): string {
  return new Date(when).toLocaleTimeString([], withClock({ hour: '2-digit', minute: '2-digit' }))
}

/** Day and time ("9 Dec, 21:04", "Dec 9, 9:04 PM"). */
export function clockDateTime(when: string | number | Date): string {
  return new Date(when).toLocaleString([], withClock({ month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' }))
}
