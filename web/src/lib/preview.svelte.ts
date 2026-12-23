import { api } from './api'
import type { PreviewMode } from './types'

/**
 * How frames are shown, the same in every viewer (the Image tab, its pop-out, the compact layout): debayered or
 * not, stretched or linear, and how big a preview to fetch. Remembered per browser.
 */
export const previewModes: { value: PreviewMode; label: string }[] = [
  { value: 'auto', label: 'Colour (auto)' },
  { value: 'mono', label: 'Mono (raw)' },
  { value: 'RGGB', label: 'Colour: RGGB' },
  { value: 'BGGR', label: 'Colour: BGGR' },
  { value: 'GRBG', label: 'Colour: GRBG' },
  { value: 'GBRG', label: 'Colour: GBRG' },
]

/** Preview resolution: the longest side in pixels, 0 = full sensor resolution. */
export const previewSizes = [
  { value: 800, label: '800 px', note: 'fastest' },
  { value: 1200, label: '1200 px', note: '' },
  { value: 1600, label: '1600 px', note: 'default' },
  { value: 2400, label: '2400 px', note: '' },
  { value: 0, label: 'Full resolution', note: 'slow over Wi-Fi' },
]

function load(key: string): string | null {
  try {
    return localStorage.getItem(key)
  } catch {
    return null
  }
}

function save(key: string, value: string): void {
  try {
    localStorage.setItem(key, value)
  } catch {
    // just for this visit
  }
}

function loadMode(): PreviewMode {
  const saved = load('nova.previewMode')
  return previewModes.some((m) => m.value === saved) ? (saved as PreviewMode) : 'auto'
}

function loadSize(): number {
  const saved = Number(load('nova.previewSize') ?? 1600)
  return previewSizes.some((s) => s.value === saved) ? saved : 1600
}

/** How the auto stretch is adjusted: sky brightness, black point (in noise from the sky) and white point. */
export interface Tone {
  bg: number
  black: number
  white: number
}
export const autoTone: Tone = { bg: 0.25, black: -2.8, white: 1 }
export const isAutoTone = (t: Tone) => t.bg === autoTone.bg && t.black === autoTone.black && t.white === autoTone.white

function loadTone(): Tone {
  try {
    const saved = JSON.parse(load('nova.previewTone') ?? '{}')
    const pick = (part: keyof Tone) => (Number.isFinite(saved?.[part]) ? (saved[part] as number) : autoTone[part])
    return { bg: pick('bg'), black: pick('black'), white: pick('white') }
  } catch {
    return { ...autoTone }
  }
}

export const preview = $state({
  /** "auto" debayers whenever the camera reports a Bayer pattern. */
  mode: loadMode(),
  stretch: load('nova.previewStretch') !== '0',
  tone: loadTone(),
  size: loadSize(),
})

export function setPreviewMode(mode: PreviewMode): void {
  preview.mode = mode
  save('nova.previewMode', mode)
}

export function setPreviewStretch(stretch: boolean): void {
  preview.stretch = stretch
  save('nova.previewStretch', stretch ? '1' : '0')
}

/** Asks the server for pictures with this stretch from now on. */
export function setPreviewTone(tone: Tone): void {
  preview.tone = tone
  saveTone(tone)
}

/** Just remembers it (while the page is stretching the picture itself). */
export function saveTone(tone: Tone): void {
  save('nova.previewTone', JSON.stringify(tone))
}

export function setPreviewSize(size: number): void {
  preview.size = size
  save('nova.previewSize', String(size))
}

/** A frame's preview address with this browser's choices; size overrides the chosen resolution (a small pop-out). */
export function previewSrc(image: { id: number; capturedUtc: string }, size = preview.size): string {
  return api.previewUrl(image, preview.mode, preview.stretch, size) + (preview.stretch ? toneQuery() : '')
}

/** The live stack's picture address, with this browser's stretch. */
export function stackSrc(stack: { key: string; version: number }, size = preview.size): string {
  return api.liveStackUrl(stack, size) + toneQuery()
}

const toneQuery = () =>
  isAutoTone(preview.tone) ? '' : `&bg=${preview.tone.bg}&black=${preview.tone.black}&white=${preview.tone.white}`
