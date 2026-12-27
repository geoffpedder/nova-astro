<script lang="ts" module>
  interface ChartLine {
    /** The reading's name in the history. */
    key: string
    label: string
    /** Which of the three line colours (and in night mode, which dashes). */
    color: 1 | 2 | 3
  }

  /** What a chart shows; all of it on one scale. */
  export interface ChartSpec {
    id: string
    title: string
    unit: string
    decimals: number
    lines?: ChartLine[]
    /** A dot per saved frame, of this measurement. */
    frames?: 'hfr' | 'stars'
    /** The scale's ends, where they're known (a percentage); otherwise it fits what's shown. */
    scale?: [number, number]
    /** How far apart the scale's lines are, where round numbers aren't the natural ones (degrees). */
    every?: number
    /** From zero up. */
    zero?: boolean
    /** The least the scale covers, so noise doesn't look like a trend. */
    least?: number
    /** Which happenings are marked along the top. */
    marks?: { kind: HistoryEvent['kind']; label: string }[]
  }

  /** A shape for each filter: told apart without colour, which night mode doesn't have. */
  const Shapes = [
    'm-3.5,0a3.5,3.5 0 1,0 7,0a3.5,3.5 0 1,0 -7,0z',
    'm-3.2,-3.2h6.4v6.4h-6.4z',
    'm0,-4.4l4.2,7.4h-8.4z',
    'm0,-4.8l4.2,4.8l-4.2,4.8l-4.2,-4.8z',
    'm0,4.4l4.2,-7.4h-8.4z',
    'm-1.3,-4h2.6v2.7h2.7v2.6h-2.7v2.7h-2.6v-2.7h-2.7v-2.6h2.7z',
    'm-4.4,-1.6h8.8v3.2h-8.8z',
    'm-1.6,-4.4h3.2v8.8h-3.2z',
  ]
  const MarkShapes: Partial<Record<HistoryEvent['kind'], string>> = {
    dither: 'm-3,0h6l-3,5z',
    lost: 'm-3,0l6,6m0,-6l-6,6',
    autofocus: 'm0,-1l3.5,4l-3.5,4l-3.5,-4z',
  }
</script>

<script lang="ts">
  import { frameAt, indexAt, MaxGap, monitoring, type SessionHistory } from '../lib/monitoring.svelte'
  import { Left, Right, timeAt, timeTicks, valueTicks, xOf } from '../lib/timeAxis'
  import type { HistoryEvent, HistoryFrame } from '../lib/types'

  // One chart of the Monitoring tab: lines, or dots per frame, over the time axis they all share, with the
  // sequences shaded behind. The key above it gives the values at the crosshair, which runs through every chart.
  // The device says whose it is, for those that come from one.
  // Its own times go under it when it isn't as wide as the time axis at the top (two to a row).
  let { spec, device = null, history, range, times = false }: {
    spec: ChartSpec
    device?: string | null
    history: SessionHistory
    range: [number, number]
    times?: boolean
  } = $props()

  let width = $state(600)
  const H = 96
  const Top = 9
  const bottom = H - 6
  const x = (t: number) => xOf(t, range, width)

  /** The readings in view, and one either side so the lines run on to the edges. */
  const view = $derived.by(() => {
    const from = Math.max(0, indexAt(history.times, range[0]))
    return [from, Math.min(history.times.length, indexAt(history.times, range[1]) + 2)] as const
  })
  const frames = $derived(
    spec.frames ? history.frames.filter((f) => f[spec.frames!] != null && frameAt(f) >= range[0] && frameAt(f) <= range[1]) : [],
  )
  const present = $derived((spec.lines ?? []).filter((l) => history.values[l.key]?.some((v) => v != null)))

  const scale = $derived.by<[number, number]>(() => {
    if (spec.scale) return spec.scale
    let low = Infinity
    let high = -Infinity
    const cover = (v: number | null | undefined) => {
      if (v == null) return
      if (v < low) low = v
      if (v > high) high = v
    }
    for (const line of present) for (let i = view[0]; i < view[1]; i++) cover(history.values[line.key][i])
    for (const f of frames) cover(f[spec.frames!])
    if (low > high) return [0, spec.least ?? 1]
    if (spec.zero) return [0, Math.max(high * 1.08, spec.least ?? 0) || 1]
    const spare = Math.max((spec.least ?? 0) - (high - low), (high - low) * 0.16, 1e-6) / 2
    return [low - spare, high + spare]
  })
  const y = (v: number) => bottom - ((v - scale[0]) / (scale[1] - scale[0])) * (bottom - Top)
  const ticks = $derived(present.length || frames.length ? valueTicks(...scale, spec.every) : [])
  const tickText = (v: number) => {
    const step = ticks.length > 1 ? ticks[1] - ticks[0] : 1
    return v.toLocaleString([], { maximumFractionDigits: Math.max(0, Math.ceil(-Math.log10(step) + 0.001)), useGrouping: false })
  }

  /**
   * A line, broken where there are no readings. A long session has several readings to a pixel: each pixel keeps its
   * first, lowest, highest and last, so a spike is never lost.
   */
  function path(values: (number | null)[]): string {
    let d = ''
    let last = -Infinity // the reading before, in time
    let pixel = NaN
    let kept: [number, number][] = [] // this pixel's: first, lowest, highest, last
    const point = ([t, v]: [number, number]) => `${x(t).toFixed(1)},${y(v).toFixed(1)}`
    const draw = () => {
      if (!kept.length) return
      const [first, low, high, end] = kept
      for (const p of [first, ...(low[0] < high[0] ? [low, high] : [high, low]), end]) d += 'L' + point(p)
      kept = []
    }
    for (let i = view[0]; i < view[1]; i++) {
      const v = values[i]
      if (v == null) continue
      const t = history.times[i]
      const here = Math.round(x(t))
      if (t - last > MaxGap) {
        draw()
        d += 'M' + point([t, v])
        pixel = NaN
      }
      if (here !== pixel) draw()
      pixel = here
      const p: [number, number] = [t, v]
      if (!kept.length) kept = [p, p, p, p]
      else {
        if (v < kept[1][1]) kept[1] = p
        if (v > kept[2][1]) kept[2] = p
        kept[3] = p
      }
      last = t
    }
    draw()
    return d
  }
  const paths = $derived(present.map((l) => ({ ...l, d: path(history.values[l.key]) })))

  // Every filter keeps its shape all session, whatever part of it is showing.
  const filters = $derived([...new Set(history.frames.map((f) => f.filter ?? ''))])
  const dots = $derived(
    filters
      .map((name, i) => ({
        name,
        shape: Shapes[i % Shapes.length],
        d: frames
          .filter((f) => (f.filter ?? '') === name)
          .map((f) => `M${x(frameAt(f)).toFixed(1)},${y(f[spec.frames!]!).toFixed(1)}${Shapes[i % Shapes.length]}`)
          .join(''),
      }))
      .filter((f) => f.d),
  )

  const marks = $derived(
    (spec.marks ?? [])
      .map((m) => ({ ...m, events: history.events.filter((e) => e.kind === m.kind && e.t >= range[0] && e.t <= range[1]) }))
      .filter((m) => m.events.length),
  )

  // ---- The crosshair, and what the key says there ----
  const at = $derived(monitoring.hover ?? monitoring.selected)
  const sample = $derived(at == null ? -1 : history.sampleAt(at))
  const frame = $derived<HistoryFrame | null>(at == null || !spec.frames ? null : history.frameBefore(at))
  const say = (v: number | null | undefined) => (v == null ? '–' : v.toFixed(spec.decimals))
  const nearMark = $derived(at == null ? undefined : marks.flatMap((m) => m.events).find((e) => Math.abs(x(e.t) - x(at)) <= 4))

  /** The moment under the pointer; on a chart of frames, the nearest frame's. */
  function moment(e: PointerEvent | MouseEvent): number {
    const px = e.clientX - (e.currentTarget as Element).getBoundingClientRect().left
    const t = timeAt(px, range, width)
    if (spec.frames && frames.length) return frameAt(frames.reduce((best, f) => (Math.abs(frameAt(f) - t) < Math.abs(frameAt(best) - t) ? f : best)))
    const i = history.sampleAt(t)
    return i >= 0 ? history.times[i] : t
  }
</script>

<div class="chart" class:three={paths.length > 2}>
  <div class="key">
    <span class="title">{spec.title}{#if spec.unit}<span class="unit">&nbsp;({spec.unit})</span>{/if}</span>
    {#if device}<span class="device" title={device}>{device}</span>{/if}
    {#each paths as line (line.key)}
      <span class="item">
        {#if paths.length > 1}
          <svg width="18" height="8" aria-hidden="true"><line class="line c{line.color}" x1="1" x2="17" y1="4" y2="4" /></svg><span class="name">{line.label}</span>
        {/if}
        {#if at != null}<b>{say(history.values[line.key][sample])}</b>{/if}
      </span>
    {/each}
    {#if spec.frames}
      {#if at != null}
        <span class="item"><b>{say(frame?.[spec.frames])}</b>{#if frame}<span class="name">{[frame.filter, frame.target, `${frame.seconds} s`].filter(Boolean).join(', ')}</span>{/if}</span>
      {:else if dots.length > 1 || dots[0]?.name}
        {#each dots as f (f.name)}
          <span class="item"><svg width="12" height="12" aria-hidden="true"><path class="dots" d="M6,6{f.shape}" /></svg><span class="name">{f.name || 'No filter'}</span></span>
        {/each}
      {/if}
    {/if}
    {#if !paths.length && !frames.length}<span class="item"><span class="name">Nothing recorded yet</span></span>{/if}
    {#if nearMark}
      <span class="item"><span class="name">{nearMark.text}</span></span>
    {:else if at == null}
      {#each marks as m (m.kind)}
        <span class="item"><svg width="10" height="10" aria-hidden="true"><path class="mark {m.kind}" d="M5,2{MarkShapes[m.kind]}" /></svg><span class="name">{m.label}</span></span>
      {/each}
    {/if}
  </div>
  <div class="plot" bind:clientWidth={width}>
    <!-- The keyboard's way in is the whole stack of charts (arrow keys), not each one. -->
    <!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_noninteractive_element_interactions -->
    <svg
      {width}
      height={times ? H + 16 : H}
      role="img"
      aria-label="{spec.title} since NOVA started"
      onpointermove={(e) => (monitoring.hover = moment(e))}
      onpointerleave={() => (monitoring.hover = null)}
      onpointercancel={() => (monitoring.hover = null)}
      onclick={(e) => monitoring.pick(moment(e))}
    >
      <rect class="surface" x={Left} y="0" width={Math.max(0, width - Left - Right)} height={H} />
      <clipPath id="clip-{spec.id}"><rect x={Left} y="0" width={Math.max(0, width - Left - Right)} height={H} /></clipPath>
      <g clip-path="url(#clip-{spec.id})">
        {#each history.sequences as s (s.id)}
          <rect class="band" x={x(s.id)} y="0" width={Math.max(1, x(s.end ?? range[1]) - x(s.id))} height={H} />
          <line class="edge" class:running={s.end == null} x1={x(s.id)} x2={x(s.id)} y1="0" y2={H} />
          {#if s.end != null}<line class="edge" x1={x(s.end)} x2={x(s.end)} y1="0" y2={H} />{/if}
        {/each}
        {#each timeTicks(range, width) as tick (tick.t)}<line class="grid" x1={x(tick.t)} x2={x(tick.t)} y1="0" y2={H} />{/each}
      </g>
      {#each ticks as v (v)}
        <line class="grid" x1={Left} x2={width - Right} y1={y(v)} y2={y(v)} />
        <text class="axis" x={Left - 5} y={y(v) + 3.5} text-anchor="end">{tickText(v)}</text>
      {/each}
      <g clip-path="url(#clip-{spec.id})">
        <!-- The first is the one that matters most: drawn last, over the others. -->
        {#each [...paths].reverse() as line (line.key)}<path class="line c{line.color}" d={line.d} />{/each}
        {#each marks as m (m.kind)}<path class="mark {m.kind}" d={m.events.map((e) => `M${x(e.t).toFixed(1)},1${MarkShapes[m.kind]}`).join('')} />{/each}
        {#if monitoring.selected != null}<line class="selected" x1={x(monitoring.selected)} x2={x(monitoring.selected)} y1="0" y2={H} />{/if}
        {#if monitoring.hover != null}<line class="hover" x1={x(monitoring.hover)} x2={x(monitoring.hover)} y1="0" y2={H} />{/if}
        {#if at != null}
          {#each paths as line (line.key)}
            {@const v = history.values[line.key][sample]}
            {#if v != null}<circle class="point c{line.color}" cx={x(history.times[sample])} cy={y(v)} r="4" />{/if}
          {/each}
        {/if}
      </g>
      {#if times}
        {#each timeTicks(range, width) as tick (tick.t)}
          {@const cut = x(tick.t) + tick.text.length * 3.5 > width}
          <text class="axis" x={cut ? width : x(tick.t)} y={H + 12} text-anchor={cut ? 'end' : 'middle'}>{tick.text}</text>
        {/each}
      {/if}
      <!-- Not clipped: the newest frame is right at the edge, and half a dot is hard to see. -->
      {#each dots as f (f.name)}<path class="dots" d={f.d} />{/each}
      {#if frame && frames.includes(frame)}<circle class="ring" cx={x(frameAt(frame))} cy={y(frame[spec.frames!]!)} r="7" />{/if}
    </svg>
  </div>
</div>

<style>
  .chart {
    min-width: 0;
    padding-bottom: 6px;
  }
  /* One line at a fixed height: values coming and going mustn't move the charts. */
  .key {
    display: flex;
    align-items: center;
    gap: 14px;
    height: 22px;
    padding-left: 46px;
    overflow: hidden;
    white-space: nowrap;
    font-size: var(--fs-small);
  }
  .title {
    flex: none;
    font-weight: 600;
  }
  .unit {
    color: var(--muted);
    font-weight: 400;
  }
  .item {
    display: inline-flex;
    align-items: center;
    gap: 5px;
    min-width: 0;
    flex: none;
  }
  .item:last-child {
    flex-shrink: 1;
  }
  .item svg {
    flex: none;
  }
  .item b {
    /* Numbers of any length take the same room, so the names beside them stay put. */
    min-width: 2.6em;
  }
  .name {
    color: var(--muted);
    overflow: hidden;
    text-overflow: ellipsis;
  }
  /* Gives way before the values do. */
  .device {
    flex: 0 1000 auto;
    min-width: 0;
    margin-left: -8px;
    color: var(--muted);
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .plot {
    min-width: 0;
    /* Half the width can be half a pixel, which the drawing rounds up. */
    overflow: hidden;
  }
  .plot svg {
    display: block;
    cursor: crosshair;
    touch-action: pan-y;
  }
  .surface {
    fill: var(--input);
  }
  .grid {
    stroke: var(--chart-grid);
    stroke-width: 1;
  }
  .axis {
    fill: var(--muted);
    font-size: 11px;
  }
  .band {
    fill: color-mix(in srgb, var(--accent) 11%, transparent);
  }
  .edge {
    stroke: color-mix(in srgb, var(--accent) 45%, transparent);
    stroke-width: 1;
  }
  .edge.running {
    stroke: var(--accent);
    stroke-width: 2;
  }
  .line {
    fill: none;
    stroke-width: 2;
    stroke-linejoin: round;
    stroke-linecap: round;
  }
  .line.c1 {
    stroke: var(--chart-1);
  }
  .three .line.c1 {
    stroke-dasharray: var(--chart-1-dash);
  }
  .line.c2 {
    stroke: var(--chart-2);
    stroke-dasharray: var(--chart-2-dash);
  }
  .line.c3 {
    stroke: var(--chart-3);
  }
  .point {
    stroke: var(--input);
    stroke-width: 2;
  }
  .point.c1 {
    fill: var(--chart-1);
  }
  .point.c2 {
    fill: var(--chart-2);
  }
  .point.c3 {
    fill: var(--chart-3);
  }
  .dots {
    fill: var(--chart-1);
    stroke: var(--input);
    stroke-width: 1;
    paint-order: stroke;
  }
  .ring {
    fill: none;
    stroke: var(--text);
    stroke-width: 1.5;
  }
  .mark {
    fill: var(--muted);
    stroke: none;
  }
  .mark.lost {
    fill: none;
    stroke: var(--danger);
    stroke-width: 2;
  }
  .mark.autofocus {
    fill: var(--text);
  }
  .hover {
    stroke: var(--text);
    stroke-width: 1;
    pointer-events: none;
  }
  .selected {
    stroke: var(--warn);
    stroke-width: 2;
    pointer-events: none;
  }
</style>
