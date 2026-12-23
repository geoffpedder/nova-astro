<script lang="ts">
  /**
   * How the picture is stretched for the screen: a histogram of what's shown, and the auto stretch's black point,
   * brightness and white point. They're relative to each frame's sky and noise, so they suit the next frame too.
   */
  import { onMount } from 'svelte'
  import { autoTone, isAutoTone, preview, saveTone, setPreviewStretch, setPreviewTone, type Tone } from '../lib/preview.svelte'
  import { Bins, histogram, liveStretch, setHistogram, type Histogram } from '../lib/liveStretch.svelte'

  let { picture, loads, stack, onclose }: {
    /** The picture on screen, and a number that changes each time it's a new one. */
    picture: () => HTMLImageElement | null
    loads: number
    /** The live stack is shown: always stretched. */
    stack: boolean
    onclose: () => void
  } = $props()

  const on = $derived(preview.stretch || stack)
  const tone = $derived(liveStretch.tone)

  // While this is open the viewer stretches the picture itself, as the sliders move; the server makes the final one
  // when it closes. If the viewer couldn't fetch what that needs, the server is asked a moment after each change.
  let timer: ReturnType<typeof setTimeout> | undefined
  function set(next: Tone) {
    liveStretch.tone = next
    clearTimeout(timer)
    timer = setTimeout(() => {
      if (liveStretch.state === 'failed') setPreviewTone($state.snapshot(next))
      else saveTone(next)
    }, 250)
  }
  const change = (part: keyof Tone, value: number) => set({ ...tone, [part]: value })
  onMount(() => {
    liveStretch.tone = { ...preview.tone }
    setHistogram(null)
    liveStretch.open = true
    return () => {
      clearTimeout(timer)
      const chosen = $state.snapshot(liveStretch.tone)
      if ((['bg', 'black', 'white'] as const).some((k) => chosen[k] !== preview.tone[k])) setPreviewTone(chosen)
      liveStretch.open = false
    }
  })

  let canvas = $state<HTMLCanvasElement | null>(null)
  // The one worked out with the live picture; without it (shown linearly, or still fetching) from the picture on screen.
  let measured = $state.raw<Histogram | null>(null)
  $effect(() => {
    void loads
    measured = measure(picture())
  })
  const current = $derived(on && liveStretch.state === 'ready' ? (histogram() ?? measured) : measured)
  $effect(() => {
    if (canvas) draw(canvas, current)
  })

  function measure(img: HTMLImageElement | null): Histogram | null {
    if (!img?.complete || !img.naturalWidth) return null
    // A sample of the picture's own pixels (not averaged, which would narrow the histogram).
    const ratio = Math.min(1, 500 / Math.max(img.naturalWidth, img.naturalHeight))
    const small = document.createElement('canvas')
    small.width = Math.max(1, Math.round(img.naturalWidth * ratio))
    small.height = Math.max(1, Math.round(img.naturalHeight * ratio))
    const s = small.getContext('2d', { willReadFrequently: true })
    if (!s) return null
    s.imageSmoothingEnabled = false
    s.drawImage(img, 0, 0, small.width, small.height)
    const { data } = s.getImageData(0, 0, small.width, small.height)
    const counts = [new Float64Array(Bins), new Float64Array(Bins), new Float64Array(Bins)]
    let black = 0
    let white = 0
    for (let i = 0; i < data.length; i += 4) {
      for (let k = 0; k < 3; k++) counts[k][(data[i + k] * Bins) >> 8]++
      if (data[i] === 0 && data[i + 1] === 0 && data[i + 2] === 0) black++
      if (data[i] === 255 || data[i + 1] === 255 || data[i + 2] === 255) white++
    }
    const pixels = data.length / 4
    return { counts, black: (100 * black) / pixels, white: (100 * white) / pixels }
  }

  function draw(target: HTMLCanvasElement, shown: Histogram | null) {
    const c = target.getContext('2d')
    if (!c) return
    const { width: w, height: h } = target
    c.globalCompositeOperation = 'source-over'
    c.clearRect(0, 0, w, h)
    if (!shown) return
    // Square root, so the few bright pixels show beside the sky; the ends (clipped pixels) don't set the scale.
    const top = Math.sqrt(Math.max(1, ...shown.counts.flatMap((n) => [...n.subarray(1, Bins - 1)])))
    c.globalCompositeOperation = 'lighter'
    const colours = ['rgb(150 25 25)', 'rgb(25 130 25)', 'rgb(25 35 150)']
    shown.counts.forEach((n, k) => {
      c.fillStyle = colours[k]
      c.beginPath()
      c.moveTo(0, h)
      n.forEach((v, i) => {
        const y = h - Math.min(1, Math.sqrt(v) / top) * (h - 3)
        c.lineTo((i * w) / Bins, y)
        c.lineTo(((i + 1) * w) / Bins, y)
      })
      c.lineTo(w, h)
      c.fill()
    })
  }
  const percent = (n: number) => `${n > 0 && n < 0.1 ? '<0.1' : n.toFixed(1)}%`
</script>

<div class="stretch">
  <div class="top">
    <label class="on" title="Off shows the data linearly: 0 is black, the sensor's full scale is white">
      <input type="checkbox" checked={on} disabled={stack} onchange={(e) => setPreviewStretch(e.currentTarget.checked)} />
      Stretch the picture
    </label>
    <button class="secondary small" onclick={onclose} aria-label="Close" title="Close (Esc)">✕</button>
  </div>
  <canvas bind:this={canvas} class="frame" width="512" height="176" aria-label="Histogram of the picture on screen"></canvas>
  <div class="ends muted mono">
    <span title="Pixels shown fully black">Black {current ? percent(current.black) : '–'}</span>
    <span title="Pixels with a colour at its brightest">White {current ? percent(current.white) : '–'}</span>
  </div>
  <label title="How far below the sky background black starts, in units of the noise. Further right hides the faint noise, and faint detail with it.">
    <span>Black point</span><output class="mono">{tone.black.toFixed(1)} σ</output>
    <input type="range" min="-6" max="-0.2" step="0.1" value={tone.black} disabled={!on} oninput={(e) => change('black', Number(e.currentTarget.value))} />
  </label>
  <label title="How bright the sky background is shown. Higher brings out faint detail, and the noise.">
    <span>Brightness</span><output class="mono">{Math.round(tone.bg * 100)}%</output>
    <input type="range" min="0.02" max="0.7" step="0.01" value={tone.bg} disabled={!on} oninput={(e) => change('bg', Number(e.currentTarget.value))} />
  </label>
  <label title="The level shown as white. Lower brightens the bright parts, and clips them sooner.">
    <span>White point</span><output class="mono">{Math.round(tone.white * 100)}%</output>
    <input type="range" min="0.2" max="1" step="0.01" value={tone.white} disabled={!on} oninput={(e) => change('white', Number(e.currentTarget.value))} />
  </label>
  <div class="foot">
    <span class="muted"
      >{on && liveStretch.state === 'loading' ? 'Fetching the frame, then it follows the sliders…' : "Only how it's shown: saved frames don't change."}</span
    >
    <button class="secondary small" disabled={!on || isAutoTone(tone)} onclick={() => set({ ...autoTone })} title="Back to the automatic stretch">Auto</button>
  </div>
</div>

<style>
  .stretch {
    display: grid;
    gap: 10px;
    padding: 6px;
    font-size: var(--fs-label);
  }
  label {
    display: grid;
    grid-template-columns: 1fr auto;
    gap: 4px;
  }
  label input[type='range'] {
    grid-column: 1 / -1;
    width: 100%;
    margin: 0;
  }
  label.on {
    display: flex;
    align-items: center;
    gap: 6px;
    font-size: var(--fs-body);
  }
  canvas {
    display: block;
    width: 100%;
    height: 88px;
    background: #000;
    border: 1px solid var(--panel-border);
    border-radius: var(--radius);
    box-sizing: border-box;
  }
  .ends {
    display: flex;
    justify-content: space-between;
    margin-top: -6px;
    font-size: var(--fs-small);
  }
  .top {
    display: flex;
    align-items: center;
    justify-content: space-between;
  }
  .foot {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 10px;
    font-size: var(--fs-small);
  }
</style>
