import { api } from './api'
import { autoTone, preview, type Tone } from './preview.svelte'

/**
 * Stretching in the browser, so the picture follows the sliders as they move. While the Stretch panel is open each
 * viewer fetches one gently stretched version of its frame, which keeps the faint and the bright ends, along with where
 * each colour's sky and noise are. Any other stretch of the frame is then a lookup table over that, worked out here with
 * the same formulas as the server's (Preview.StretchMap). The server makes the final picture once the panel closes.
 */
export const base: Tone = { bg: autoTone.bg, black: -6, white: 1 }

/** A colour's sky background and noise, as fractions of its range. */
export interface Level {
  sky: number
  noise: number
}

export const Bins = 128
export interface Histogram {
  counts: Float64Array[]
  /** Percent of the picture fully black, and with a colour at its brightest. */
  black: number
  white: number
}

export const liveStretch = $state({
  /** The Stretch panel is open. */
  open: false,
  /** The sliders as they are now; preview.tone is what the server's pictures were last asked for. */
  tone: { ...preview.tone } as Tone,
  /** The first viewer's picture: being fetched, following the sliders, or couldn't be fetched. */
  state: 'loading' as 'loading' | 'ready' | 'failed',
})

/** What the first viewer shows now (kept out of the state above: replaced whole with every redraw). */
let histogramNow = $state.raw<Histogram | null>(null)
export const histogram = () => histogramNow
export function setHistogram(next: Histogram | null): void {
  histogramNow = next
}

const baseQuery = `&bg=${base.bg}&black=${base.black}&white=${base.white}`
// Sharp enough for a normal view and quick to fetch and redraw; a bigger preview comes back when the panel closes.
const baseSize = () => Math.min(preview.size || 1600, 1600)

export const frameBase = (image: { id: number; capturedUtc: string }) =>
  api.previewUrl(image, preview.mode, true, baseSize()) + baseQuery
export const stackBase = (stack: { key: string; version: number }) => api.liveStackUrl(stack, baseSize()) + baseQuery

/** Midtones transfer function: maps m to 0.5, keeps 0 and 1 fixed. */
export function mtf(m: number, x: number): number {
  if (x <= 0) return 0
  if (x >= 1) return 1
  if (m <= 0) return 1
  if (m >= 1) return 0
  return ((m - 1) * x) / ((2 * m - 1) * x - m)
}

/** From a level of the base picture (0 to 1) to the same pixel's level with another stretch. */
export function restretch(level: Level, tone: Tone): (shown: number) => number {
  const point = (t: Tone) => Math.min(1, Math.max(0, level.sky + t.black * level.noise))
  const from = point(base)
  const fromMid = mtf(base.bg, level.sky - from)
  const to = point(tone)
  const toMid = mtf(tone.bg, level.sky - to)
  return (v) => {
    const x = from + mtf(1 - fromMid, v) * (1 - from) // back to the data
    const clipped = to >= 1 ? 0 : (x - to) / (1 - to)
    return Math.min(1, mtf(toMid, clipped) / tone.white)
  }
}

export interface BasePicture {
  width: number
  height: number
  pixels: Uint8ClampedArray
  /** How many pixels have each of the 256 levels, for red, green and blue. */
  counts: Float64Array[]
  levels: Level[]
}

export async function loadBase(url: string, signal: AbortSignal): Promise<BasePicture> {
  const response = await fetch(url, { signal })
  if (!response.ok) throw new Error(`${response.status} ${response.statusText}`)
  const levels = (response.headers.get('X-Nova-Levels') ?? '')
    .split(';')
    .map((pair) => pair.split(',').map(Number))
    .filter((pair) => pair.length === 2 && pair.every(Number.isFinite))
    .map(([sky, noise]) => ({ sky, noise }))
  if (levels.length !== 1 && levels.length !== 3) throw new Error('No levels with the picture')
  const bitmap = await createImageBitmap(await response.blob(), { colorSpaceConversion: 'none' })
  const canvas = document.createElement('canvas')
  canvas.width = bitmap.width
  canvas.height = bitmap.height
  const c = canvas.getContext('2d', { willReadFrequently: true })
  if (!c) throw new Error('No canvas')
  c.drawImage(bitmap, 0, 0)
  bitmap.close()
  const pixels = c.getImageData(0, 0, canvas.width, canvas.height).data
  const counts = [new Float64Array(256), new Float64Array(256), new Float64Array(256)]
  for (let i = 0; i < pixels.length; i += 4) {
    counts[0][pixels[i]]++
    counts[1][pixels[i + 1]]++
    counts[2][pixels[i + 2]]++
  }
  return { width: canvas.width, height: canvas.height, pixels, counts, levels }
}

/** Draws the picture with this stretch into `out`, and says what its histogram is. */
export function render(picture: BasePicture, tone: Tone, out: ImageData): Histogram {
  const { pixels, levels } = picture
  const maps = [0, 1, 2].map((k) => restretch(levels[k] ?? levels[0], tone))
  const [r, g, b] = maps.map((map) => Uint8Array.from({ length: 256 }, (_, i) => Math.round(map(i / 255) * 255)))
  const target = new Uint32Array(out.data.buffer)
  let black = 0
  let white = 0
  for (let i = 0, p = 0; p < target.length; i += 4, p++) {
    const red = r[pixels[i]]
    const green = g[pixels[i + 1]]
    const blue = b[pixels[i + 2]]
    if ((red | green | blue) === 0) black++
    if (red === 255 || green === 255 || blue === 255) white++
    target[p] = 0xff000000 | (blue << 16) | (green << 8) | red
  }
  // Each of the 256 levels covers a stretch of the new picture's range: spread it there, so there are no gaps.
  const counts = maps.map((map, k) => {
    const bins = new Float64Array(Bins)
    picture.counts[k].forEach((n, i) => {
      if (n === 0) return
      const from = map(Math.max(0, i - 0.5) / 255) * Bins
      const to = map(Math.min(255, i + 0.5) / 255) * Bins
      const first = Math.min(Bins - 1, Math.floor(from))
      const last = Math.min(Bins - 1, Math.floor(to))
      if (first === last) bins[first] += n
      else for (let j = first; j <= last; j++) bins[j] += (n * (Math.min(to, j + 1) - Math.max(from, j))) / (to - from)
    })
    return bins
  })
  return { counts, black: (100 * black) / target.length, white: (100 * white) / target.length }
}
