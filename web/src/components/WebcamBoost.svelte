<script lang="ts">
  import { onDestroy } from 'svelte'
  import { FrameAverager, mjpegFrames } from '../lib/nightBoost'

  // The webcam's stream with Night boost: frames averaged over `seconds` and brightened, on a canvas in place of the
  // live <img>. It reads the stream itself, so the connection closes (and the webcam can stop) when it goes.
  let { src, seconds, canvas = $bindable() }: { src: string; seconds: number; canvas?: HTMLCanvasElement } = $props()

  let error = $state<string | null>(null)
  const averager = new FrameAverager()
  let frameRate = 5 // measured from the frames' arrival
  let lastFrame = 0
  const abort = new AbortController()

  async function run() {
    const scratch = document.createElement('canvas')
    const scratchContext = scratch.getContext('2d', { willReadFrequently: true })!
    let output: ImageData | null = null
    try {
      for await (const blob of mjpegFrames(src, abort.signal)) {
        const now = performance.now()
        if (lastFrame) frameRate = frameRate * 0.8 + (1000 / Math.max(1, now - lastFrame)) * 0.2
        lastFrame = now
        let bitmap: ImageBitmap
        try {
          bitmap = await createImageBitmap(blob)
        } catch {
          continue // a damaged frame: skip it
        }
        const { width, height } = bitmap
        if (scratch.width !== width || scratch.height !== height) {
          scratch.width = width
          scratch.height = height
        }
        scratchContext.drawImage(bitmap, 0, 0)
        bitmap.close()
        averager.add(scratchContext.getImageData(0, 0, width, height).data, width, height, frameRate * seconds)
        if (!canvas) continue
        if (canvas.width !== width || canvas.height !== height || !output) {
          canvas.width = width
          canvas.height = height
          output = new ImageData(width, height)
        }
        averager.render(output.data)
        canvas.getContext('2d')!.putImageData(output, 0, 0)
        error = null
      }
    } catch (e) {
      if (!abort.signal.aborted) error = e instanceof Error ? e.message : String(e)
    }
  }
  run()
  onDestroy(() => abort.abort())
</script>

<canvas class="frame" bind:this={canvas} aria-label="The webcam's live view, night boosted"></canvas>
{#if error}<p class="bad">{error}</p>{/if}

<style>
  canvas {
    max-width: 100%;
    max-height: 100%;
    object-fit: contain;
  }
  .bad {
    color: var(--danger);
    padding: 16px;
    text-align: center;
  }
</style>
