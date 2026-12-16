/**
 * Night boost for the webcam view: a long exposure made in the browser. Each frame of the MJPEG stream is added to a
 * running average over the chosen time (one buffer, whatever the time), which keeps the faint light and averages the
 * noise away, then stretched so its darkest and brightest parts fill the picture. The mini PC does nothing more: it
 * sends the same stream as always.
 */

/** The frames of NOVA's webcam stream (multipart, each part with its Content-Length), as they arrive. */
export async function* mjpegFrames(url: string, signal: AbortSignal): AsyncGenerator<Blob> {
  const response = await fetch(url, { signal, cache: 'no-store' })
  if (!response.ok || !response.body) throw new Error(`The webcam stream answered ${response.status}`)
  const reader = response.body.getReader()
  let buffer = new Uint8Array(0)
  const decoder = new TextDecoder()
  try {
    while (true) {
      const part = readPart(buffer)
      if (part) {
        buffer = buffer.subarray(part.end)
        yield new Blob([part.data], { type: part.type })
        continue
      }
      const { value, done } = await reader.read()
      if (done) return
      const joined = new Uint8Array(buffer.length + value.length)
      joined.set(buffer)
      joined.set(value, buffer.length)
      buffer = joined
    }
  } finally {
    reader.cancel().catch(() => {})
  }

  // One whole part at the start of the buffer, or null until it has all arrived.
  function readPart(bytes: Uint8Array): { data: Uint8Array<ArrayBuffer>; type: string; end: number } | null {
    const headerEnd = indexOf(bytes, HEADER_END)
    if (headerEnd < 0) return null
    const headers = decoder.decode(bytes.subarray(0, headerEnd))
    const length = Number(/content-length:\s*(\d+)/i.exec(headers)?.[1])
    if (!Number.isFinite(length)) throw new Error('A webcam frame came without its length')
    const start = headerEnd + HEADER_END.length
    if (bytes.length < start + length) return null
    const type = /content-type:\s*([^\r\n]+)/i.exec(headers)?.[1].trim() ?? 'image/jpeg'
    return { data: new Uint8Array(bytes.subarray(start, start + length)), type, end: start + length }
  }
}

const HEADER_END = new Uint8Array([13, 10, 13, 10])

function indexOf(bytes: Uint8Array, pattern: Uint8Array): number {
  outer: for (let i = 0; i + pattern.length <= bytes.length; i++) {
    for (let j = 0; j < pattern.length; j++) if (bytes[i + j] !== pattern[j]) continue outer
    return i
  }
  return -1
}

/**
 * The running average of frames, and the stretched picture made from it. The average weighs the last `seconds` of
 * frames (an exponential average: each frame counts for 1/n of it, n frames in that time); until n frames have come
 * it's the plain mean of those there are, so the picture is useful from the first frame.
 */
export class FrameAverager {
  private sum: Float32Array | null = null
  private width = 0
  private height = 0
  private count = 0

  /** Adds a frame (RGBA, as getImageData gives it); a frame of another size starts again. */
  add(rgba: Uint8ClampedArray, width: number, height: number, frames: number) {
    if (!this.sum || width !== this.width || height !== this.height) {
      this.sum = new Float32Array(width * height * 3)
      this.width = width
      this.height = height
      this.count = 0
    }
    this.count++
    const weight = 1 / Math.min(this.count, Math.max(1, Math.round(frames)))
    const sum = this.sum
    for (let p = 0, q = 0; q < sum.length; p += 4, q += 3) {
      sum[q] += (rgba[p] - sum[q]) * weight
      sum[q + 1] += (rgba[p + 1] - sum[q + 1]) * weight
      sum[q + 2] += (rgba[p + 2] - sum[q + 2]) * weight
    }
  }

  get frames() {
    return this.count
  }

  /**
   * The average stretched into `out` (RGBA): the faintest 1% of the picture goes to black and the brightest 0.5% to
   * white, the same for every colour so colours stay as they were, with the shadows lifted a little (gamma).
   */
  render(out: Uint8ClampedArray) {
    const sum = this.sum
    if (!sum) return
    // Levels from the brightness of a sample of pixels: every 7th is plenty.
    const histogram = new Uint32Array(1024)
    let samples = 0
    for (let q = 0; q < sum.length; q += 21) {
      const level = (sum[q] * 0.3 + sum[q + 1] * 0.59 + sum[q + 2] * 0.11) * 4
      histogram[Math.min(1023, Math.max(0, Math.floor(level)))]++
      samples++
    }
    const black = percentile(histogram, samples, 0.01) / 4
    const white = Math.max(black + 2, percentile(histogram, samples, 0.995) / 4)
    // A lookup table from the average (in quarter steps) to the picture.
    const table = new Uint8ClampedArray(1024)
    for (let i = 0; i < 1024; i++) {
      const t = Math.min(1, Math.max(0, (i / 4 - black) / (white - black)))
      table[i] = Math.round(255 * Math.pow(t, 0.75))
    }
    for (let p = 0, q = 0; q < sum.length; p += 4, q += 3) {
      out[p] = table[Math.min(1023, (sum[q] * 4) | 0)]
      out[p + 1] = table[Math.min(1023, (sum[q + 1] * 4) | 0)]
      out[p + 2] = table[Math.min(1023, (sum[q + 2] * 4) | 0)]
      out[p + 3] = 255
    }
  }
}

function percentile(histogram: Uint32Array, total: number, fraction: number) {
  const target = total * fraction
  let seen = 0
  for (let i = 0; i < histogram.length; i++) {
    seen += histogram[i]
    if (seen >= target) return i
  }
  return histogram.length - 1
}

/** The choices offered, in seconds (0: off). */
export const boostChoices = [0, 2, 5, 10] as const

const key = 'nova.webcam.boost'
export function loadBoost(): number {
  const value = Number(localStorage.getItem(key))
  return (boostChoices as readonly number[]).includes(value) ? value : 0
}
export function saveBoost(seconds: number) {
  localStorage.setItem(key, String(seconds))
}
