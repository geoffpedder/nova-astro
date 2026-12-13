import { api } from './api'
import { act, nova } from './state.svelte'

/**
 * Taking a frame by hand, from the Camera panel or the Image tab's toolbar: one set of settings for both, so the
 * toolbar's Expose takes exactly what the Camera panel shows.
 */
export const exposure = $state({ duration: 5, save: true, loop: false })

/**
 * lastImageId: the image that was latest when the last exposure started (the next one starts when a newer one arrives).
 * active: this browser started the frames being taken (Expose, the shutter), and they haven't been stopped: only then
 * does a new frame start another, so a sequence's frames, or another device's, never do.
 */
/**
 * An exposure as the exposure boxes show it: a camera's own label when it's one of its shutter speeds ("1/250"),
 * otherwise 1/N for short ones that are exactly that, otherwise seconds.
 */
export function exposureText(seconds: number, speeds?: { label: string; seconds: number }[] | null): string {
  const known = speeds?.find((p) => Math.abs(p.seconds - seconds) < 1e-6)
  if (known) return known.label
  const n = 1 / seconds
  return seconds > 0 && seconds < 0.2 && Math.abs(n - Math.round(n)) < 1e-6 ? `1/${Math.round(n)}` : String(seconds)
}

/** What's typed in an exposure box, in seconds: "5", "0.5", or a shutter speed "1/250"; null when it isn't one. */
export function parseExposure(text: string, speeds?: { label: string; seconds: number }[] | null): number | null {
  const t = text.trim().replace(/\s*s$/i, '')
  const known = speeds?.find((p) => p.label === t)
  if (known) return known.seconds
  const fraction = /^1\/(\d+(?:\.\d+)?)$/.exec(t)
  const seconds = fraction ? 1 / Number(fraction[1]) : t === '' ? NaN : Number(t)
  return Number.isFinite(seconds) && seconds > 0 && seconds <= 3600 ? seconds : null
}

export const looping = { lastImageId: undefined as number | undefined, active: false }

/** Live stacking is on (the Image tab's switch, the compact layout's mode): it takes frame after frame by itself. */
export const liveStacking = () => !!nova.status?.liveStack?.enabled

/** Whether a frame is followed by another: Loop is on, or live stacking (a stack of one frame isn't one). */
export const repeats = () => exposure.loop || liveStacking()

export function expose(): void {
  looping.lastImageId = nova.image?.id
  looping.active = true
  act(() => api.expose(exposure.duration, exposure.save))
}

export function abortExposure(): void {
  exposure.loop = false
  looping.active = false
  act(api.abortExposure)
}
