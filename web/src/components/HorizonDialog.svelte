<script lang="ts">
  import { portal } from '../lib/portal'
  // Site → Horizon…: the site's own horizon (trees, houses). Points from where the telescope points, from a file
  // (N.I.N.A., Stellarium), typed in, or clicked on the chart and dragged there; a point's handles curve the line
  // through it. Labels ("House", "Big oak") go anywhere on it, to help find your way. Saved with the site.
  import { onDestroy, onMount, untrack } from 'svelte'
  import { api } from '../lib/api'
  import { ask } from '../lib/confirm.svelte'
  import { compassPoint, curved, horizonAltitude, sortedHorizon } from '../lib/horizon'
  import type { HorizonLabel, HorizonPoint, Site } from '../lib/types'

  let { site, onclose }: { site: Site; onclose: () => void } = $props()

  // Edited here, saved together (Save), so trying things out doesn't change the night's plans until then.
  // The site as it was when the dialog opened (it isn't followed while editing).
  const initial = untrack(() => ({
    points: sortedHorizon(site.horizon ?? []),
    margin: site.horizonMargin ?? 0,
    labels: (site.horizonLabels ?? []).map((l) => ({ ...l })),
  }))
  let points = $state<HorizonPoint[]>(initial.points)
  let labels = $state<HorizonLabel[]>(initial.labels)
  let selectedLabel = $state<number | null>(null)
  let placing = $state(false) // Add label pressed: the next click on the chart puts it there
  let focusLabel = $state<number | null>(null)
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

  const original = JSON.stringify([initial.points, initial.margin, initial.labels])
  const changed = $derived(JSON.stringify([points, margin, labels]) !== original)

  function setPoints(next: HorizonPoint[], keep?: HorizonPoint) {
    points = sortedHorizon(next).map((p) => ({ ...p, azimuth: round(p.azimuth), altitude: round(p.altitude), handleAz: round(p.handleAz ?? 0), handleAlt: round(p.handleAlt ?? 0) }))
    selected = keep ? points.findIndex((p) => p.azimuth === round(((keep.azimuth % 360) + 360) % 360) && p.altitude === round(keep.altitude)) : null
    if (selected === -1) selected = null
  }
  const round = (v: number) => Math.round(v * 10) / 10

  function add(p: HorizonPoint) {
    setPoints([...points, p], p)
    selectedLabel = null
    error = null
  }

  // ---- Labels: names anywhere on the chart ----
  function placeLabel(at: HorizonPoint) {
    labels = [...labels, { text: '', azimuth: round(at.azimuth), altitude: round(at.altitude) }]
    selectedLabel = labels.length - 1
    focusLabel = selectedLabel
    selected = null
    placing = false
    error = null
  }
  function removeLabel(i: number) {
    labels = labels.filter((_, k) => k !== i)
    selectedLabel = null
  }
  function updateLabel(i: number, patch: Partial<HorizonLabel>) {
    labels = labels.map((l, k) => (k === i ? { ...l, ...patch } : l))
  }
  /** Puts the cursor in a new label's name box. */
  function focusWhenNew(node: HTMLInputElement, i: number) {
    if (focusLabel === i) {
      node.focus()
      focusLabel = null
    }
  }
  function remove(i: number) {
    setPoints(points.filter((_, k) => k !== i))
  }
  /** Back to straight lines either side of a point. */
  function straighten(i: number) {
    const p = { ...points[i], handleAz: 0, handleAlt: 0 }
    setPoints(points.map((q, k) => (k === i ? p : q)), p)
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
      const named = labels.filter((l) => l.text.trim())
      await api.setHorizon(site.name, points, margin, named)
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
    if (e.key === 'Escape') {
      if (placing) placing = false
      else close()
    }
    // Delete removes the chosen point or label (not while typing in a box).
    else if ((e.key === 'Delete' || e.key === 'Backspace') && !(e.target instanceof HTMLInputElement)) {
      if (selected !== null) {
        e.preventDefault()
        remove(selected)
      } else if (selectedLabel !== null) {
        e.preventDefault()
        removeLabel(selectedLabel)
      }
    }
  }

  // ---- The chart: azimuth across (north at both ends), altitude up ----
  const W = 720
  const H = 230
  const PAD = { left: 34, right: 10, top: 12, bottom: 26 }
  const top = $derived(Math.min(90, Math.max(30, Math.ceil((Math.max(0, ...points.map((p) => p.altitude), scope?.altitude ?? 0) + margin + 8) / 10) * 10)))
  const x = (az: number) => PAD.left + (az / 360) * (W - PAD.left - PAD.right)
  const y = (alt: number) => H - PAD.bottom - (Math.max(-5, alt) / top) * (H - PAD.top - PAD.bottom)
  const ticks = $derived(Array.from({ length: Math.floor(top / 10) + 1 }, (_, i) => i * 10).filter((t) => t <= top))
  // Every half degree, so curves look smooth.
  const sample = (lift: number) => Array.from({ length: 721 }, (_, i) => [i / 2, horizonAltitude(points, i / 2) + lift] as const)
  const ground = $derived(
    points.length
      ? `M${x(0)},${y(0)} ` + sample(0).map(([az, alt]) => `L${x(az).toFixed(1)},${y(alt).toFixed(1)}`).join(' ') + ` L${x(360)},${y(0)} Z`
      : '',
  )
  const marginLine = $derived(
    points.length && margin > 0 ? sample(margin).map(([az, alt], i) => `${i ? 'L' : 'M'}${x(az).toFixed(1)},${y(alt).toFixed(1)}`).join(' ') : '',
  )

  // Dragging a point: azimuth and altitude follow the pointer. Dragging one of the chosen point's handles curves the
  // line through it (the other handle mirrors it). Clicking empty chart adds a point there.
  let svg = $state<SVGSVGElement | null>(null)
  let dragging = $state<number | null>(null)
  let handle = $state<{ i: number; side: 1 | -1 } | null>(null)
  let movingLabel = $state<number | null>(null)
  let pressed: { x: number; y: number } | null = null
  const azScale = () => (W - PAD.left - PAD.right) / 360 // chart units a degree of azimuth
  const altScale = () => (H - PAD.top - PAD.bottom) / top
  /** Where the pointer is, in degrees, not held to the chart. */
  function toChart(e: PointerEvent): HorizonPoint {
    const box = svg!.getBoundingClientRect()
    const px = ((e.clientX - box.left) / box.width) * W
    const py = ((e.clientY - box.top) / box.height) * H
    return { azimuth: (px - PAD.left) / azScale(), altitude: (H - PAD.bottom - py) / altScale() }
  }
  function toSky(e: PointerEvent): HorizonPoint {
    const p = toChart(e)
    return { azimuth: Math.max(0, Math.min(359.9, p.azimuth)), altitude: Math.max(-5, Math.min(90, p.altitude)) }
  }
  function grab(e: PointerEvent, i: number) {
    e.stopPropagation()
    dragging = i
    selected = i
    selectedLabel = null
    ;(e.currentTarget as Element).setPointerCapture(e.pointerId)
  }
  function grabHandle(e: PointerEvent, i: number, side: 1 | -1) {
    e.stopPropagation()
    handle = { i, side }
    ;(e.currentTarget as Element).setPointerCapture(e.pointerId)
  }
  function grabLabel(e: PointerEvent, i: number) {
    e.stopPropagation()
    movingLabel = i
    selectedLabel = i
    selected = null
    ;(e.currentTarget as Element).setPointerCapture(e.pointerId)
  }
  function press(e: PointerEvent) {
    pressed = { x: e.clientX, y: e.clientY }
  }
  function drag(e: PointerEvent) {
    if (movingLabel !== null) {
      const at = toSky(e)
      updateLabel(movingLabel, { azimuth: round(at.azimuth), altitude: round(at.altitude) })
      return
    }
    if (handle) {
      const p = points[handle.i]
      const at = toChart(e)
      let dAz = (at.azimuth - p.azimuth) * handle.side
      let dAlt = (at.altitude - p.altitude) * handle.side
      // Pulled back past the point, it's the other handle that's being pulled.
      if (dAz < 0) [dAz, dAlt] = [-dAz, -dAlt]
      // Right back on the point: straight again.
      if (Math.hypot(dAz * azScale(), dAlt * altScale()) < 4) [dAz, dAlt] = [0, 0]
      const next = { ...p, handleAz: round(Math.min(180, dAz)), handleAlt: round(Math.max(-90, Math.min(90, dAlt))) }
      points = points.map((q, k) => (k === handle!.i ? next : q))
      return
    }
    if (dragging === null) return
    const p = toSky(e)
    const moved = { ...points[dragging], azimuth: round(p.azimuth), altitude: round(p.altitude) }
    const next = points.map((q, k) => (k === dragging ? moved : q))
    points = sortedHorizon(next)
    dragging = points.findIndex((q) => q.azimuth === moved.azimuth && q.altitude === moved.altitude)
    selected = dragging
  }
  function drop(e: PointerEvent) {
    if (dragging !== null) setPoints(points, points[dragging])
    else if (handle) setPoints(points, points[handle.i])
    else if (pressed && e.type === 'pointerup' && Math.hypot(e.clientX - pressed.x, e.clientY - pressed.y) < 4) {
      if (placing) placeLabel(toSky(e))
      else add(toSky(e))
    }
    dragging = null
    movingLabel = null
    handle = null
    pressed = null
  }
  /** The chosen point's handle ends, in chart units: where its handles are, or tucked either side of it when it has none. */
  const knobs = $derived.by(() => {
    if (selected === null || dragging !== null || !points[selected]) return null
    const p = points[selected]
    const px = x(p.azimuth)
    const py = y(p.altitude)
    if (!curved(p)) return { px, py, out: [px + 18, py], back: [px - 18, py], resting: true }
    const dx = (p.handleAz ?? 0) * azScale()
    const dy = (p.handleAlt ?? 0) * altScale()
    return { px, py, out: [px + dx, py - dy], back: [px - dx, py + dy], resting: false }
  })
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
    target to come out. Add points all the way round (click the chart to add one there); between two points the skyline runs straight. To round
    it off, choose a point and drag one of its handles out; double-click the point to make it straight again. Labels ("House", "Big oak") go
    anywhere, to help find your way on the sky chart.
  </p>

  <svg bind:this={svg} viewBox="0 0 {W} {H}" class="chart" class:placing role="img" aria-label="The horizon all the way round, north at both ends"
    onpointerdown={press} onpointermove={drag} onpointerup={drop} onpointercancel={drop}>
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
    {#if knobs && selected !== null}
      {@const i = selected}
      <g class="handles" class:resting={knobs.resting}>
        {#if !knobs.resting}
          <line x1={knobs.back[0]} y1={knobs.back[1]} x2={knobs.out[0]} y2={knobs.out[1]} />
        {/if}
        <circle class="knob" cx={knobs.out[0]} cy={knobs.out[1]} r="4.5" role="button" tabindex="-1"
          aria-label="Curve handle" onpointerdown={(e) => grabHandle(e, i, 1)}><title>Drag to curve the line through this point</title></circle>
        <circle class="knob" cx={knobs.back[0]} cy={knobs.back[1]} r="4.5" role="button" tabindex="-1"
          aria-label="Curve handle" onpointerdown={(e) => grabHandle(e, i, -1)}><title>Drag to curve the line through this point</title></circle>
      </g>
    {/if}
    {#each labels as l, i (i)}
      {#if l.altitude <= top}
        <g class="label" class:on={selectedLabel === i} transform="translate({x(l.azimuth)},{y(l.altitude)})"
          role="button" tabindex="-1" aria-label="Label {l.text || '(no name yet)'}" onpointerdown={(e) => grabLabel(e, i)}>
          <circle r="3" />
          <text y="-7" text-anchor="middle">{l.text || '…'}</text>
        </g>
      {/if}
    {/each}
    {#each points as p, i (i)}
      <circle class="point" class:on={selected === i} class:curved={curved(p)} cx={x(p.azimuth)} cy={y(p.altitude)} r={selected === i ? 6 : 4.5}
        role="button" tabindex="-1" aria-label="Point at {p.azimuth}°, {p.altitude}°" onpointerdown={(e) => grab(e, i)}
        ondblclick={() => curved(p) && straighten(i)} />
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
    <button class="secondary" class:on={placing} aria-pressed={placing} onclick={() => (placing = !placing)}
      title="A name on the sky (House, Big oak, Street light): then click the chart where it goes">{placing ? 'Click the chart…' : 'Add label'}</button>
    <button class="secondary" onclick={() => fileInput?.click()} title="A N.I.N.A. or Stellarium horizon file: azimuth and altitude on each line">Import…</button>
    <input bind:this={fileInput} type="file" accept=".hrz,.txt,.csv,text/plain" hidden onchange={importFile} />
    <button class="secondary" disabled={!points.length} onclick={clear}>Clear</button>
  </div>

  <div class="points">
    <table>
      <thead><tr><th>Azimuth (°)</th><th></th><th>Altitude (°)</th><th></th><th></th></tr></thead>
      <tbody>
        {#each points as p, i (i)}
          <tr class:on={selected === i} onclick={() => (selected = i)}>
            <td><input class="mono" type="number" min="0" max="360" step="0.1" value={p.azimuth} aria-label="Azimuth"
              onchange={(e) => update(i, 'azimuth', Number(e.currentTarget.value))} /></td>
            <td class="muted">{compassPoint(p.azimuth)}</td>
            <td><input class="mono" type="number" min="-5" max="90" step="0.1" value={p.altitude} aria-label="Altitude"
              onchange={(e) => update(i, 'altitude', Number(e.currentTarget.value))} /></td>
            <td>
              {#if curved(p)}<button class="secondary small" onclick={() => straighten(i)} title="Straight lines either side of this point again">Straighten</button>{/if}
            </td>
            <td><button class="secondary small" onclick={() => remove(i)} aria-label="Delete the point at {p.azimuth}°">✕</button></td>
          </tr>
        {:else}
          <tr><td colspan="5" class="muted empty">No points: a level horizon. Click the chart to add one.</td></tr>
        {/each}
        {#if labels.length}
          <tr class="section"><th colspan="5">Labels</th></tr>
          {#each labels as l, i (i)}
            <tr class:on={selectedLabel === i} onclick={() => ((selectedLabel = i), (selected = null))}>
              <td colspan="2"><input class="name" type="text" maxlength="40" placeholder="Name it (House, Big oak…)" value={l.text} aria-label="Label"
                use:focusWhenNew={i} oninput={(e) => updateLabel(i, { text: e.currentTarget.value })} /></td>
              <td colspan="2" class="muted mono small">{l.azimuth.toFixed(1)}° {compassPoint(l.azimuth)}, {l.altitude.toFixed(1)}° up</td>
              <td><button class="secondary small" onclick={() => removeLabel(i)} aria-label="Delete the label {l.text}">✕</button></td>
            </tr>
          {/each}
        {/if}
        <tr class="manual">
          <td><input class="mono" type="number" min="0" max="360" step="0.1" placeholder="az" bind:value={manualAz} aria-label="New point's azimuth" /></td>
          <td></td>
          <td><input class="mono" type="number" min="-5" max="90" step="0.1" placeholder="alt" bind:value={manualAlt} aria-label="New point's altitude" /></td>
          <td></td>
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
    font-size: var(--fs-label);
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
    font-size: var(--fs-small);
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
  .point.curved:not(.on) {
    stroke: var(--accent);
  }
  .chart {
    cursor: crosshair;
  }
  .handles line {
    stroke: var(--accent);
    stroke-width: 1;
  }
  .label {
    cursor: grab;
  }
  .label circle {
    fill: var(--text);
  }
  .label text {
    fill: var(--text);
    font-size: 12px;
    font-weight: 600;
    paint-order: stroke;
    stroke: var(--bg, #000);
    stroke-width: 3px;
  }
  .label.on circle,
  .label.on text {
    fill: var(--accent);
  }
  .chart.placing {
    cursor: copy;
  }
  button.on {
    color: var(--accent);
    border-color: var(--accent);
  }
  tr.section th {
    padding-top: 10px;
  }
  td input.name {
    width: 100%;
  }
  .knob {
    fill: var(--panel);
    stroke: var(--accent);
    stroke-width: 1.5;
    cursor: grab;
  }
  .handles.resting .knob {
    stroke-dasharray: 2 2;
    opacity: 0.8;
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
    font-size: var(--fs-label);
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
    font-size: var(--fs-label);
  }
  .keep input {
    width: 4.5em;
    padding: 2px 6px;
  }
  .bad {
    color: var(--danger);
  }
</style>
