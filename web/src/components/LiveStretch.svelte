<script lang="ts">
  /**
   * Over a viewer's picture: the same frame stretched here in the browser, following the Stretch panel's sliders as
   * they move (lib/liveStretch). It stays until the server's picture with the chosen stretch has arrived underneath.
   */
  import { onDestroy } from 'svelte'
  import { liveStretch, loadBase, render, setHistogram, type BasePicture } from '../lib/liveStretch.svelte'

  let { url, under, first }: {
    /** The frame's base picture. */
    url: string
    /** The server's picture below. */
    under: string
    /** This viewer's picture is the one the panel's histogram is of. */
    first: boolean
  } = $props()

  let canvas = $state<HTMLCanvasElement | null>(null)
  let picture = $state.raw<BasePicture | null>(null)
  let showing = $state(false)
  let out: ImageData | null = null

  $effect(() => {
    if (!liveStretch.open) return
    const from = url
    const stop = new AbortController()
    if (first) liveStretch.state = 'loading'
    loadBase(from, stop.signal).then(
      (loaded) => {
        if (stop.signal.aborted) return
        picture = loaded
        if (first) liveStretch.state = 'ready'
      },
      () => {
        if (stop.signal.aborted) return
        picture = null
        showing = false
        if (first) liveStretch.state = 'failed'
      },
    )
    return () => stop.abort()
  })

  // Redrawn at most once a screen refresh, with the sliders as they are by then. One that's waiting is never cancelled
  // for a newer change: during a drag there's always a newer one, and nothing would be drawn until it paused.
  let queued = 0
  $effect(() => {
    void [liveStretch.tone, picture, canvas]
    if (liveStretch.open && !queued) queued = requestAnimationFrame(redraw)
  })
  onDestroy(() => cancelAnimationFrame(queued))

  function redraw() {
    queued = 0
    if (!picture || !canvas || !liveStretch.open) return
    if (!out || out.width !== picture.width || out.height !== picture.height) {
      out = new ImageData(picture.width, picture.height)
      canvas.width = picture.width
      canvas.height = picture.height
    }
    const histogram = render(picture, { ...liveStretch.tone }, out)
    canvas.getContext('2d')?.putImageData(out, 0, 0)
    showing = true
    if (first) setHistogram(histogram)
  }

  // The panel has closed: keep this until the server's picture is there, then let the memory go.
  $effect(() => {
    if (liveStretch.open || !picture) return
    const waiting = new Image()
    let dropped = false
    const done = () => {
      if (dropped) return
      showing = false
      picture = null
      out = null
    }
    waiting.src = under
    waiting.decode().then(done, done)
    return () => {
      dropped = true
    }
  })
</script>

<canvas bind:this={canvas} class="frame" class:showing></canvas>

<style>
  canvas {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
    visibility: hidden;
  }
  canvas.showing {
    visibility: visible;
  }
</style>
