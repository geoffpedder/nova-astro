<script lang="ts">
  import { portal } from '../lib/portal'
  // Site → Horizon…: the site's own horizon (trees, houses). Points from where the telescope points, from a file
  // (N.I.N.A., Stellarium), typed in or dragged on the chart; saved with the site.
  import { onDestroy, onMount, untrack } from 'svelte'
  import { api } from '../lib/api'
  import { ask } from '../lib/confirm.svelte'
  import { compassPoint, horizonAltitude, sortedHorizon } from '../lib/horizon'
  import type { HorizonPoint, Site } from '../lib/types'

  let { site, onclose }: { site: Site; onclose: () => void } = $props()

  // Edited here, saved together (Save), so trying things out doesn't change the night's plans until then.
  // The site as it was when the dialog opened (it isn't followed while editing).
  const initial = untrack(() => ({ points: sortedHorizon(site.horizon ?? []), margin: site.horizonMargin ?? 0 }))
  let points = $state<HorizonPoint[]>(initial.points)
  let margin = $state(initial.margin)
  let error = $state<string | null>(null)
  let busy = $state(false)
  let selected = $state<number | null>(null)
  let manualAz = $state<number | null>(null)
  let manualAlt = $state<number | null>(null)
  let fileInput = $state<HTMLInputElement | null>(null)

  // Where the telescope points, every couple of seconds (null when it can't say: no mount, no site).
  let scope = $state<HorizonPoint | null>(null)
  let scopeProblem = $state<string | null>('Looking for the mount…')
  let poll: ReturnType<typeof setInterval> | undefined
  async function look() {
    try {
      scope = await api.horizonFromScope()
      scopeProblem = null
    } catch (e) {
      scope = null
      scopeProblem = e instanceof Error ? e.message : String(e)
    }
  }
  onMount(() => {
    look()
    poll = setInterval(look, 2000)
  })
  onDestroy(() => clearInterval(poll))

  const original = JSON.stringify([initial.points, initial.margin])
  const changed = $derived(JSON.stringify([points, margin]) !== original)

  function setPoints(next: HorizonPoint[], keep?: HorizonPoint) {
    points = sortedHorizon(next).map((p) => ({ azimuth: round(p.azimuth), altitude: round(p.altitude) }))
    selected = keep ? points.findIndex((p) => p.azimuth === round(((keep.azimuth % 360) + 360) % 360) && p.altitude === round(keep.altitude)) : null
    if (selected === -1) selected = null
  }
  const round = (v: number) => Math.round(v * 10) / 10

  function add(p: HorizonPoint) {
    setPoints([...points, p], p)
    error = null
  }
  function remove(i: number) {
    setPoints(points.filter((_, k) => k !== i))
  }
  function update(i: number, key: 'azimuth' | 'altitude', value: number) {
    if (!Number.isFinite(value)) return
    const p = { ...points[i], [key]: key === 'altitude' ? Math.max(-5, Math.min(90, value)) : value }
    setPoints(points.map((q, k) => (k === i ? p : q)), p)
  }
  function addManual() {
    if (manualAz === null || manualAlt === null) return
    if (!(manualAz >= 0 && manualAz <= 360)) {
      error = 'Azimuth is 0 to 360° (north 0, east 90, south 180, west 270)'
      return
    }
    add({ azimuth: manualAz, altitude: Math.max(-5, Math.min(90, manualAlt)) })
    manualAz = manualAlt = null
  }

  async function importFile(e: Event) {
    const file = (e.currentTarget as HTMLInputElement).files?.[0]
    ;(e.currentTarget as HTMLInputElement).value = ''
    if (!file) return
    error = null
    try {
      const read = await api.parseHorizon(await file.text())
      if (points.length && !(await ask(`Replace ${points.length === 1 ? 'the point' : `the ${points.length} points`} with the ${read.length} in ${file.name}?`, { confirm: 'Replace' }))) return
      setPoints(read)
    } catch (err) {
      error = err instanceof Error ? err.message : String(err)
    }
  }

  async function clear() {
    if (points.length && !(await ask('Clear the horizon?', { message: 'Back to a level horizon (once saved).', confirm: 'Clear', danger: true }))) return
    setPoints([])
  }

  async function save() {
    busy = true
    error = null
    try {
      await api.setHorizon(site.name, points, margin)
      onclose()
    } catch (e) {
      error = e instanceof Error ? e.message : String(e)
    } finally {
      busy = false
    }
  }

  async function close() {
    if (changed && !(await ask('Close without saving the horizon?', { confirm: 'Close', danger: true }))) return
    onclose()
  }
  function keydown(e: KeyboardEvent) {
    if (e.key === 'Escape') close()
  }

  // ---- The chart: azimuth across (north at both ends), altitude up ----
  const W = 720
  const H = 230
  const PAD = { left: 34, right: 10, top: 12, bottom: 26 }
  const top = $derived(Math.min(90, Math.max(30, Math.ceil((Math.max(0, ...points.map((p) => p.altitude), scope?.altitude ?? 0) + margin + 8) / 10) * 10)))
  const x = (az: number) => PAD.left + (az / 360) * (W - PAD.left - PAD.right)
  const y = (alt: number) => H - PAD.bottom - (Math.max(-5, alt) / top) * (H - PAD.top - PAD.bottom)
  const ticks = $derived(Array.from({ length: Math.floor(top / 10) + 1 }, (_, i) => i * 10).filter((t) => t <= top))
  const sample = (lift: number) => Array.from({ length: 361 }, (_, az) => [az, horizonAltitude(points, az) + lift] as const)
  const ground = $derived(
    points.length
      ? `M${x(0)},${y(0)} ` + sample(0).map(([az, alt]) => `L${x(az).toFixed(1)},${y(alt).toFixed(1)}`).join(' ') + ` L${x(360)},${y(0)} Z`
      : '',
  )
  const marginLine = $derived(
    points.length && margin > 0 ? sample(margin).map(([az, alt], i) => `${i ? 'L' : 'M'}${x(az).toFixed(1)},${y(alt).toFixed(1)}`).join(' ') : '',
  )

  // Dragging a point: azimuth and altitude follow the pointer.
  let svg = $state<SVGSVGElement | null>(null)
  let dragging = $state<number | null>(null)
  function toSky(e: PointerEvent): HorizonPoint {
    const box = svg!.getBoundingClientRect()
    const px = ((e.clientX - box.left) / box.width) * W
    const py = ((e.clientY - box.top) / box.height) * H
    const az = ((px - PAD.left) / (W - PAD.left - PAD.right)) * 360
    const alt = ((H - PAD.bottom - py) / (H - PAD.top - PAD.bottom)) * top
    return { azimuth: Math.max(0, Math.min(359.9, az)), altitude: Math.max(-5, Math.min(90, alt)) }
  }
  function grab(e: PointerEvent, i: number) {
    dragging = i
    selected = i
    ;(e.currentTarget as Element).setPointerCapture(e.pointerId)
  }
  function drag(e: PointerEvent) {
    if (dragging === null) return
    const p = toSky(e)
    const moved = { azimuth: round(p.azimuth), altitude: round(p.altitude) }
    const next = points.map((q, k) => (k === dragging ? moved : q))
    points = sortedHorizon(next)
    dragging = points.findIndex((q) => q === moved || (q.azimuth === moved.azimuth && q.altitude === moved.altitude))
    selected = dragging
  }
  function drop() {
    if (dragging !== null) setPoints(points, points[dragging])
    dragging = null
  }
</script>

<svelte:window onkeydown={keydown} />

<div use:portal class="backdrop" role="presentation" onclick={close}></div>
<div use:portal class="dialog panel" role="dialog" aria-modal="true" aria-labelledby="horizon-title">
  <header>
    <h3 id="horizon-title">Horizon: {site.name}</h3>
    <span class="spacer"></span>
    <button class="secondary" onclick={close} aria-label="Close">✕</button>
  </header>
  <p class="muted small">
    Trees and houses round this site. Targets behind them don't count as up: in Tonight's list, the altitude chart and sequences, which wait for a
    target to come out. Add points all the way round; between two points the skyline runs straight from one to the other.
  </p>

  <svg bind:this={svg} viewBox="0 0 {W} {H}" class="chart" role="img" aria-label="The horizon all the way round, north at both ends"
    onpointermove={drag} onpointerup={drop} onpointercancel={drop}>
    {#each ticks as t (t)}
      <line class="grid" x1={PAD.left} x2={W - PAD.right} y1={y(t)} y2={y(t)} />
      <text class="axis" x={PAD.left - 6} y={y(t) + 4} text-anchor="end">{t}°</text>
    {/each}
    {#each [0, 45, 90, 135, 180, 225, 270, 315, 360] as az (az)}
      <line class="grid" x1={x(az)} x2={x(az)} y1={PAD.top} y2={H - PAD.bottom} />
      <text class="axis" x={x(az)} y={H - 8} text-anchor="middle">{compassPoint(az)}</text>
    {/each}
    {#if ground}<path class="ground" d={ground} />{/if}
    {#if marginLine}<path class="margin" d={marginLine} />{/if}
    <line class="level" x1={PAD.left} x2={W - PAD.right} y1={y(0)} y2={y(0)} />
    {#if scope && scope.altitude > -5 && scope.altitude <= top}
      <g class="scope" transform="translate({x(scope.azimuth)},{y(scope.altitude)})">
        <circle r="7" /><line x1="-11" x2="-4" /><line x1="4" x2="11" /><line y1="-11" y2="-4" /><line y1="4" y2="11" />
      </g>
    {/if}
    {#each points as p, i (i)}
      <circle class="point" class:on={selected === i} cx={x(p.azimuth)} cy={y(p.altitude)} r={selected === i ? 6 : 4.5}
        role="button" tabindex="-1" aria-label="Point at {p.azimuth}°, {p.altitude}°" onpointerdown={(e) => grab(e, i)} />
    {/each}
  </svg>

  <div class="row tools">
    <button disabled={!scope} onclick={() => scope && add(scope)}
      title={scope ? 'Point the telescope at the top of a tree or roof, then add where it points' : scopeProblem ?? ''}>
      Add where the scope points
    </button>
    <span class="muted small scope-at">
      {#if scope}Scope: {scope.azimuth.toFixed(1)}° {compassPoint(scope.azimuth)}, {scope.altitude.toFixed(1)}° up{:else}{scopeProblem}{/if}
    </span>
    <span class="spacer"></span>
    <button class="secondary" onclick={() => fileInput?.click()} title="A N.I.N.A. or Stellarium horizon file: azimuth and altitude on each line">Import…</button>
    <input bind:this={fileInput} type="file" accept=".hrz,.txt,.csv,text/plain" hidden onchange={importFile} />
    <button class="secondary" disabled={!points.length} onclick={clear}>Clear</button>
  </div>

  <div class="points">
    <table>
      <thead><tr><th>Azimuth (°)</th><th></th><th>Altitude (°)</th><th></th></tr></thead>
      <tbody>
        {#each points as p, i (i)}
          <tr class:on={selected === i} onclick={() => (selected = i)}>
            <td><input class="mono" type="number" min="0" max="360" step="0.1" value={p.azimuth} aria-label="Azimuth"
              onchange={(e) => update(i, 'azimuth', Number(e.currentTarget.value))} /></td>
            <td class="muted">{compassPoint(p.azimuth)}</td>
            <td><input class="mono" type="number" min="-5" max="90" step="0.1" value={p.altitude} aria-label="Altitude"
              onchange={(e) => update(i, 'altitude', Number(e.currentTarget.value))} /></td>
            <td><button class="secondary small" onclick={() => remove(i)} aria-label="Delete the point at {p.azimuth}°">✕</button></td>
          </tr>
        {:else}
          <tr><td colspan="4" class="muted empty">No points: a level horizon.</td></tr>
        {/each}
        <tr class="manual">
          <td><input class="mono" type="number" min="0" max="360" step="0.1" placeholder="az" bind:value={manualAz} aria-label="New point's azimuth" /></td>
          <td></td>
          <td><input class="mono" type="number" min="-5" max="90" step="0.1" placeholder="alt" bind:value={manualAlt} aria-label="New point's altitude" /></td>
          <td><button class="secondary small" disabled={manualAz === null || manualAlt === null} onclick={addManual}>Add</button></td>
        </tr>
      </tbody>
    </table>
  </div>

  <footer>
    <label class="keep" title="Set up in a slightly different spot each time? Keep targets this far above the trees">
      Keep <input class="mono" type="number" min="0" max="20" step="0.5" bind:value={margin} aria-label="Margin above the horizon (degrees)" />° clear
    </label>
    {#if error}<span class="bad small">{error}</span>{/if}
    <span class="spacer"></span>
    <button class="secondary" onclick={close}>Cancel</button>
    <button disabled={busy || !changed || !(margin >= 0 && margin <= 20)} onclick={save}>Save</button>
  </footer>
</div>

<style>
  .backdrop {
    position: fixed;
    inset: 0;
    background: rgb(0 0 0 / 0.55);
    z-index: 60;
  }
  .dialog {
    position: fixed;
    z-index: 61;
    inset: 6vh max(12px, calc(50vw - 380px));
    display: flex;
    flex-direction: column;
    gap: 8px;
    padding: 14px 16px;
    box-shadow: 0 12px 32px rgb(0 0 0 / 0.45);
  }
  header,
  footer,
  .tools {
    display: flex;
    align-items: center;
    gap: 10px;
    flex-wrap: wrap;
  }
  h3 {
    margin: 0;
    font-size: 16px;
  }
  .spacer {
    flex: 1;
  }
  .small {
    font-size: 12px;
  }
  p {
    margin: 0;
  }
  .chart {
    width: 100%;
    height: auto;
    flex: none;
    touch-action: none;
    user-select: none;
  }
  .grid {
    stroke: var(--panel-border);
    stroke-width: 1;
  }
  .axis {
    fill: var(--muted);
    font-size: 11px;
  }
  .level {
    stroke: var(--muted);
    stroke-width: 1;
  }
  .ground {
    fill: color-mix(in srgb, var(--ok) 28%, transparent);
    stroke: var(--ok);
    stroke-width: 1.5;
  }
  .margin {
    fill: none;
    stroke: var(--warn);
    stroke-width: 1;
    stroke-dasharray: 4 4;
  }
  .point {
    fill: var(--ok);
    stroke: var(--bg, #000);
    stroke-width: 1.5;
    cursor: grab;
  }
  .point.on {
    fill: var(--accent);
  }
  .scope circle,
  .scope line {
    fill: none;
    stroke: var(--danger);
    stroke-width: 1.5;
  }
  .scope-at {
    font-variant-numeric: tabular-nums;
  }
  .points {
    flex: 1;
    min-height: 80px;
    overflow: auto;
    border-top: 1px solid var(--panel-border);
  }
  table {
    border-collapse: collapse;
    width: 100%;
    font-size: 12px;
  }
  th {
    text-align: left;
    font-weight: 600;
    color: var(--muted);
    padding: 4px 6px;
    position: sticky;
    top: 0;
    background: var(--panel);
  }
  td {
    padding: 2px 6px;
  }
  tr.on td {
    background: color-mix(in srgb, var(--accent) 12%, transparent);
  }
  td input {
    width: 6em;
    padding: 2px 6px;
  }
  .empty {
    padding: 8px 6px;
  }
  .manual td {
    padding-top: 6px;
  }
  .keep {
    display: flex;
    align-items: center;
    gap: 4px;
    font-size: 12px;
  }
  .keep input {
    width: 4.5em;
    padding: 2px 6px;
  }
  .bad {
    color: var(--danger);
  }
</style>
