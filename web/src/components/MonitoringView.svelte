<script lang="ts">
  import { untrack } from 'svelte'
  import { api } from '../lib/api'
  import { clockHM, clockTime } from '../lib/clock'
  import { indexAt, liveReading, monitoring, type Reading } from '../lib/monitoring.svelte'
  import { show } from '../lib/monitoringItems'
  import { nova } from '../lib/state.svelte'
  import { dayOf, timeAt, timeTicks, xOf } from '../lib/timeAxis'
  import type { HistoryEvent, HistorySequence, SystemStats } from '../lib/types'
  import AddItemDialog from './AddItemDialog.svelte'
  import Fold from './Fold.svelte'
  import Icon from './Icon.svelte'
  import TimeChart, { type ChartSpec } from './TimeChart.svelte'

  // The Monitoring tab: the readings you've added, over charts of the session since NOVA started, with the sequences
  // marked in it. Any moment can be picked, and the tiles then show how things were. It only shows: nothing here
  // changes the session.

  // ---------- Keeping it up to date, while it's showing ----------
  let system = $state<SystemStats | null>(null)
  $effect(() => {
    const readSystem = () => api.systemStats().then((s) => (system = s)).catch(() => (system = null))
    readSystem()
    const timer = setInterval(readSystem, 5000)
    return () => {
      clearInterval(timer)
      monitoring.hover = null
    }
  })
  $effect(() => {
    untrack(() => monitoring.refresh())
    const timer = setInterval(() => monitoring.refresh(), 10_000)
    return () => clearInterval(timer)
  })

  // ---------- The tiles: now, or at the moment picked ----------
  const picked = $derived(monitoring.selected)
  const now = $derived(nova.status?.site.serverUtc ?? null)
  const live = $derived<Reading>(liveReading(nova.status, nova.image, system))
  const reading = $derived<Reading>(picked != null && monitoring.history ? monitoring.history.readingAt(picked) : live)

  let adding = $state(false)
  let editing = $state(false)
  const all = $derived(monitoring.items.map((item) => ({ ...show(item, monitoring.history), chart: item.chart })))
  /** Those of equipment that isn't here only show while editing, where they can be removed. */
  const items = $derived(editing ? all : all.filter((i) => i.here))
  const away = $derived(all.length - items.length)

  // ---------- The charts ----------
  const quality: ChartSpec[] = [
    { id: 'hfr', title: 'HFR', unit: 'px', decimals: 2, frames: 'hfr', least: 0.6 },
    { id: 'stars', title: 'Stars', unit: '', decimals: 0, frames: 'stars', zero: true, least: 10 },
  ]
  /** The items' charts, in their order: those there's something for, or the first to say there's nothing yet. */
  const charts = $derived.by(() => {
    const history = monitoring.history
    if (!history) return []
    return all
      .filter((i) => i.chart && i.here && i.charts.length)
      .map((i) => {
        const some = i.charts.filter((c) => c.lines?.some((l) => history.values[l.key]))
        return { id: i.id, device: i.device, charts: some.length ? some : i.charts.slice(0, 1) }
      })
  })

  // Open unless folded away before; Fold remembers it from there.
  function unfolded(id: string): boolean {
    try {
      return localStorage.getItem(`nova.fold.monitoring-${id}`) !== '0'
    } catch {
      return true
    }
  }
  let open = $state(unfolded('image'))

  // Two charts to a row, half as wide each: remembered per browser, as it depends on the screen.
  const PairedKey = 'nova.monitoring.paired'
  /** The least width with room for two. */
  const RoomForTwo = 760
  function wasPaired(): boolean {
    try {
      return localStorage.getItem(PairedKey) === '1'
    } catch {
      return false
    }
  }
  let paired = $state(wasPaired())
  function pair() {
    paired = !paired
    try {
      localStorage.setItem(PairedKey, paired ? '1' : '0')
    } catch {
      // not remembered
    }
  }

  // ---------- The lane over the charts: the sequences, what happened, and the time ----------
  let laneWidth = $state(600)
  const range = $derived(monitoring.range)
  const roomForTwo = $derived(range != null && laneWidth >= RoomForTwo)
  const two = $derived(paired && roomForTwo)
  const x = (t: number) => (range ? xOf(t, range, laneWidth) : 0)
  const at = $derived(monitoring.hover ?? monitoring.selected)
  const glyphs: Partial<Record<HistoryEvent['kind'], string>> = {
    target: 'm-1,-5v10m0,-10l6,3l-6,3',
    flip: 'm-5,0h10m-3,-3l-3,3l3,3m4,-6l3,3l-3,3',
    paused: 'm-2,-4v8m4,-8v8',
    resumed: 'm-3,-4l6,4l-6,4z',
    warn: 'm0,-5l5,9h-10z',
    error: 'm-4,-4l8,8m0,-8l-8,8',
  }
  const happened = $derived(range ? (monitoring.history?.events ?? []).filter((e) => glyphs[e.kind] && e.t >= range[0] && e.t <= range[1]) : [])
  const near = $derived.by(() => {
    if (at == null) return null
    let best: HistoryEvent | null = null
    for (const e of happened) if (Math.abs(x(e.t) - x(at)) <= 6 && (!best || Math.abs(e.t - at) < Math.abs(best.t - at))) best = e
    return best
  })
  const kindNames: Partial<Record<HistoryEvent['kind'], string>> = { target: 'Target', warn: 'Warning', error: 'Error' }

  const bars = $derived(
    range
      ? (monitoring.history?.sequences ?? [])
          .filter((s) => s.id <= range[1] && (s.end ?? range[1]) >= range[0])
          .map((s) => {
            const left = x(Math.max(range[0], s.id))
            return { s, left, width: Math.max(12, x(Math.min(range[1], s.end ?? range[1])) - left), cut: s.id < range[0] }
          })
      : [],
  )
  const latest = $derived(range?.[1] ?? 0)
  function describe(s: HistorySequence): string {
    const when = `${dayOf(s.id, latest)}${clockHM(s.id)} to ${s.end ? clockHM(s.end) : 'now'}`
    return `${s.name}: ${when}, ${s.state.toLowerCase()}, ${s.framesDone} of ${s.framesTotal} frames${s.message ? ` (${s.message})` : ''}`
  }

  function pickInLane(e: MouseEvent) {
    if (!range) return
    monitoring.pick(timeAt(e.clientX - (e.currentTarget as Element).getBoundingClientRect().left, range, laneWidth))
  }

  // ---------- The keyboard: arrows step through the readings, with Shift from frame to frame; Esc goes back to now ----------
  function key(e: KeyboardEvent) {
    if (e.key === 'Escape' && monitoring.selected != null) {
      monitoring.selected = null
      e.stopPropagation()
      return
    }
    if ((e.key !== 'ArrowLeft' && e.key !== 'ArrowRight') || !range || !monitoring.history) return
    e.preventDefault()
    const way = e.key === 'ArrowLeft' ? -1 : 1
    const times = e.shiftKey ? monitoring.history.frameTimes : monitoring.history.times
    const from = monitoring.selected ?? (way < 0 ? range[1] : range[0])
    // At least a pixel's worth of time, or a long session takes minutes to cross.
    const step = e.shiftKey ? 1 : (range[1] - range[0]) / Math.max(1, laneWidth)
    const next = times[way < 0 ? indexAt(times, from - step) : indexAt(times, from + step - 1) + 1]
    if (next != null && next >= range[0] && next <= range[1]) monitoring.selected = next
  }
</script>

<div class="monitoring">
  <div class="toolbar">
    <div class="modes" role="group" aria-label="How much of the session">
      <button class="secondary" class:on={monitoring.span === 'all'} aria-pressed={monitoring.span === 'all'} onclick={() => (monitoring.span = 'all')}>Whole session</button>
      <button class="secondary" class:on={typeof monitoring.span === 'number'} aria-pressed={typeof monitoring.span === 'number'} disabled={!monitoring.sequence}
        title="The sequence running, or the last; click another's name to see that one" onclick={() => monitoring.sequence && (monitoring.span = monitoring.sequence.id)}>Sequence</button>
      <button class="secondary" class:on={monitoring.span === 'hour'} aria-pressed={monitoring.span === 'hour'} onclick={() => (monitoring.span = 'hour')}>Last hour</button>
    </div>
    <div class="change">
      {#if editing && roomForTwo}<button class="secondary" class:on={paired} aria-pressed={paired} onclick={pair} title={paired ? 'Charts the whole width' : 'Two charts to a row'}>Side by side</button>{/if}
      {#if all.length || roomForTwo || editing}<button class="secondary" class:on={editing} aria-pressed={editing} onclick={() => (editing = !editing)}>{editing ? 'Done' : 'Edit'}</button>{/if}
      <button class="secondary" onclick={() => (adding = true)}>+ Add item</button>
    </div>
  </div>

  <!-- Always there and as high, so nothing moves when a moment is picked. -->
  <div class="when" class:then={picked != null} role="status">
    {#if picked != null}
      <b><span class="roomy">Showing&nbsp;</span>{dayOf(picked, latest)}{clockTime(picked)}, not now</b>
      {#if near}<span class="muted what">{near.text}</span>{/if}
      <span class="gap"></span>
      <button class="secondary small back" onclick={() => (monitoring.selected = null)}>Back to live</button>
    {:else if nova.hub !== 'connected' || !now}
      <b>Not live</b><span class="muted what">Reconnecting to NOVA…</span>
    {:else}
      <span class="live" aria-hidden="true"></span><b>Live</b><span>{clockTime(now)}</span>
      <span class="muted what">{range ? 'Click a chart to see how things were at that moment.' : ''}</span>
    {/if}
  </div>

  {#if items.length}
    <div class="tiles">
      {#each items as item, i (item.id)}
        {@const tile = item.tile(reading)}
        <section class="tile" class:away={!item.here}>
          <button class="name" title={item.title} onclick={item.open}>{item.title}</button>
          <div class="value {tile.look ?? ''}" class:long={tile.value.length > 11} title={tile.value}><span>{tile.value}</span>{#if tile.unit}<span class="unit">&nbsp;{tile.unit}</span>{/if}</div>
          {#each (tile.lines ?? [item.device ?? '']).filter(Boolean) as line, n (n)}<div class="line" title={line}>{line}</div>{/each}
          {#if editing}
            {#if !item.here}<div class="line">Not in this equipment</div>{/if}
            <div class="edit">
              <button class="secondary small" disabled={i === 0} onclick={() => monitoring.move(item.id, -1)} aria-label="Move {item.title} towards the start" title="Towards the start"><Icon name="left" size={14} /></button>
              <button class="secondary small" disabled={i === items.length - 1} onclick={() => monitoring.move(item.id, 1)} aria-label="Move {item.title} towards the end" title="Towards the end"><Icon name="right" size={14} /></button>
              {#if item.charts.length || item.chart}
                <button class="secondary small" class:on={item.chart} aria-pressed={item.chart} onclick={() => monitoring.setChart(item.id, !item.chart)} aria-label="Chart of {item.title}" title={item.chart ? 'Take its chart away' : 'Show a chart of it'}><Icon name="monitoring" size={14} /></button>
              {/if}
              <button class="secondary small remove" onclick={() => monitoring.remove(item.id)} aria-label="Remove {item.title}" title="Remove"><Icon name="close" size={14} /></button>
            </div>
          {/if}
        </section>
      {/each}
    </div>
  {:else if nova.status && !all.length}
    <p class="note">Nothing added yet. With <b>Add item</b> you choose what to keep an eye on: guiding, a temperature, or anything else your equipment reports.</p>
  {/if}
  {#if away && nova.status}<p class="note away">{away === 1 ? '1 item is' : `${away} items are`} for equipment that isn't here now. Edit shows {away === 1 ? 'it' : 'them'}.</p>{/if}

  {#if monitoring.error}<p class="note warn">Couldn't get the history: {monitoring.error}</p>{/if}
  {#if monitoring.history && range}
    <!-- svelte-ignore a11y_no_noninteractive_tabindex, a11y_no_noninteractive_element_interactions -->
    <div class="charts" role="group" tabindex="0" aria-label="Charts of the session. Arrow keys pick a moment, Escape goes back to now" onkeydown={key}>
      <div class="lane" bind:clientWidth={laneWidth}>
        <div class="bars">
          {#each bars as { s, left, width, cut } (s.id)}
            <button
              class="bar"
              class:running={s.end == null}
              class:bad={s.state === 'Failed' || s.state === 'Aborted'}
              class:zoomed={monitoring.span === s.id}
              class:cut
              style:left="{left}px"
              style:width="{width}px"
              title="{describe(s)}. Click to {monitoring.span === s.id ? 'see the whole session' : 'see only this sequence'}"
              onclick={() => monitoring.zoom(s.id)}
            >
              {#if s.end == null}<b>▶ {dayOf(s.id, latest)}{clockHM(s.id)}</b>{/if}
              {s.name}{#if s.state !== 'Done'}<span class="ended">, {s.state.toLowerCase()}</span>{/if}
            </button>
          {/each}
          {#if !monitoring.history.sequences.length}<span class="muted none">No sequences</span>{/if}
        </div>
        <!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_noninteractive_element_interactions -->
        <svg
          width={laneWidth}
          height="34"
          role="img"
          aria-label="What happened, and the time"
          onpointermove={(e) => (monitoring.hover = timeAt(e.clientX - e.currentTarget.getBoundingClientRect().left, range, laneWidth))}
          onpointerleave={() => (monitoring.hover = null)}
          onclick={pickInLane}
        >
          <rect class="touch" width={laneWidth} height="34" />
          {#each timeTicks(range, laneWidth) as tick (tick.t)}
            {@const cut = x(tick.t) + tick.text.length * 3.5 > laneWidth}
            <!-- Ends at the edge, rather than cut off there. -->
            <text class="axis" x={cut ? laneWidth : x(tick.t)} y="30" text-anchor={cut ? 'end' : 'middle'}>{tick.text}</text>
          {/each}
          {#each happened as e, i (i)}<path class="glyph {e.kind}" d="M{x(e.t).toFixed(1)},9{glyphs[e.kind]}" />{/each}
          {#if monitoring.selected != null && monitoring.selected >= range[0] && monitoring.selected <= range[1]}<line class="selected" x1={x(monitoring.selected)} x2={x(monitoring.selected)} y1="0" y2="34" />{/if}
        </svg>
        {#if at != null && at >= range[0] && at <= range[1]}
          <div class="flag" class:left={x(at) > laneWidth / 2} style:left="{x(at)}px">
            {dayOf(at, latest)}{clockTime(at)}{#if near}<span class="happened">{kindNames[near.kind] ? `${kindNames[near.kind]}: ` : ''}{near.text}</span>{/if}
          </div>
        {/if}
      </div>
      <Fold id="monitoring-image" title="Image quality" bind:open>
        <div class="stack" class:two>
          {#each quality as spec (spec.id)}<TimeChart {spec} history={monitoring.history} {range} times={two} />{/each}
        </div>
      </Fold>
      <div class="stack added" class:two>
        {#each charts as item (item.id)}
          {#each item.charts as spec (spec.id)}<TimeChart {spec} device={item.device} history={monitoring.history} {range} times={two} />{/each}
        {/each}
      </div>
    </div>
  {:else if monitoring.history && !monitoring.error}
    <p class="note">Nothing recorded yet. NOVA keeps the session's history while the equipment is connected, until NOVA restarts.</p>
  {/if}
</div>

{#if adding}<AddItemDialog now={live} onclose={() => (adding = false)} />{/if}

<style>
  .monitoring {
    container-type: inline-size;
    display: flex;
    flex-direction: column;
    gap: 8px;
    min-height: 0;
    min-width: 0;
    overflow-y: auto;
    overflow-x: hidden;
    scrollbar-gutter: stable;
  }
  .monitoring > * {
    flex: none;
  }
  .toolbar,
  .modes,
  .change {
    display: flex;
    align-items: center;
  }
  .toolbar {
    flex-wrap: wrap;
    justify-content: space-between;
    gap: 8px 16px;
  }
  .change {
    gap: 8px;
  }
  .change .on,
  .edit .on {
    color: var(--accent);
    border-color: var(--accent);
  }
  .modes button {
    border-radius: 0;
    margin-left: -1px;
    font-weight: 500;
  }
  .modes button:first-child {
    border-radius: var(--radius) 0 0 var(--radius);
    margin-left: 0;
  }
  .modes button:last-child {
    border-radius: 0 var(--radius) var(--radius) 0;
  }
  .modes button.on {
    color: var(--accent);
    border-color: var(--accent);
    z-index: 1;
  }
  .when {
    display: flex;
    align-items: center;
    gap: 8px;
    height: 34px;
    padding: 0 6px 0 10px;
    border: 1px solid transparent;
    border-left-width: 5px;
    border-radius: var(--radius);
    white-space: nowrap;
    overflow: hidden;
  }
  .when.then {
    background: color-mix(in srgb, var(--warn) 22%, var(--panel));
    border-color: var(--warn);
  }
  .what {
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .gap {
    flex: 1;
  }
  .back {
    flex: none;
  }
  .live {
    width: 9px;
    height: 9px;
    border-radius: 50%;
    background: var(--ok);
  }
  .tiles {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(172px, 1fr));
    gap: 8px;
  }
  @container (max-width: 620px) {
    .tiles {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }
  }
  .tile {
    display: flex;
    flex-direction: column;
    min-width: 0;
    padding: 8px 12px 9px;
    background: var(--panel);
    border: 1px solid var(--panel-border);
    border-radius: var(--radius);
  }
  .tile.away {
    opacity: 0.6;
  }
  .tile .name {
    all: unset;
    display: block;
    max-width: 100%;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    cursor: pointer;
    color: var(--muted);
    font-size: var(--fs-label);
  }
  .tile .name:hover {
    color: var(--text);
    text-decoration: underline;
  }
  .tile .name:focus-visible {
    outline: 2px solid var(--accent);
    outline-offset: 2px;
  }
  .value {
    font-size: 24px;
    /* Fixed heights: a sign from another font (″, °) would make its line taller than the next tile's. */
    height: 32px;
    line-height: 32px;
    font-weight: 600;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  /* A driver's words can be long: smaller, so more of them show. */
  .value.long {
    font-size: 15px;
  }
  .value.ok {
    color: var(--ok);
  }
  .value.warn {
    color: var(--warn);
  }
  .value.danger {
    color: var(--danger);
  }
  .unit {
    font-size: var(--fs-label);
    font-weight: 400;
    color: var(--muted);
  }
  .line {
    height: 18px;
    line-height: 18px;
    font-size: var(--fs-small);
    color: var(--muted);
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .edit {
    display: flex;
    gap: 4px;
    margin-top: auto;
    padding-top: 8px;
  }
  .edit button {
    display: inline-flex;
    padding: 5px 7px;
  }
  .edit .remove {
    margin-left: auto;
  }
  .note {
    margin: 0;
    color: var(--muted);
    padding: 12px 4px;
  }
  .note.away {
    padding: 0 4px;
    font-size: var(--fs-small);
  }
  .stack.two {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    column-gap: 12px;
  }
  .added {
    margin-top: 10px;
  }
  .note.warn {
    color: var(--warn);
  }
  .charts {
    min-width: 0;
  }
  .charts:focus {
    outline: none;
  }
  .charts:focus-visible {
    outline: 1px solid var(--accent);
  }
  /* Stays at the top as the charts scroll under it: the time and the sequences are always in sight. */
  .lane {
    position: sticky;
    top: 0;
    z-index: 2;
    background: var(--bg);
    padding: 4px 0 0;
    border-bottom: 1px solid var(--panel-border);
  }
  .lane svg {
    display: block;
    cursor: crosshair;
    touch-action: pan-y;
  }
  .touch {
    fill: transparent;
  }
  .bars {
    position: relative;
    height: 24px;
    overflow: hidden;
  }
  .none {
    position: absolute;
    left: 46px;
    font-size: var(--fs-small);
    line-height: 24px;
  }
  .bar {
    position: absolute;
    top: 1px;
    height: 22px;
    padding: 0 6px;
    line-height: 20px;
    font-size: var(--fs-small);
    font-weight: 500;
    text-align: left;
    color: var(--text);
    background: color-mix(in srgb, var(--accent) 26%, var(--panel));
    border: 1px solid color-mix(in srgb, var(--accent) 55%, transparent);
    border-radius: 3px;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .bar.running {
    border-left: 3px solid var(--accent);
  }
  .bar.cut {
    border-left-style: dashed;
  }
  .bar.bad {
    border-right: 3px solid var(--danger);
  }
  .bar.zoomed {
    border-color: var(--accent);
  }
  .ended {
    color: var(--muted);
  }
  .axis {
    fill: var(--muted);
    font-size: 11px;
  }
  .glyph {
    fill: none;
    stroke: var(--muted);
    stroke-width: 1.5;
    stroke-linejoin: round;
    stroke-linecap: round;
  }
  .glyph.warn {
    stroke: var(--warn);
  }
  .glyph.error {
    stroke: var(--danger);
    stroke-width: 2;
  }
  .selected {
    stroke: var(--warn);
    stroke-width: 2;
  }
  .flag {
    position: absolute;
    bottom: 1px;
    max-width: 60%;
    padding: 0 6px;
    font-size: var(--fs-small);
    line-height: 17px;
    background: var(--text);
    color: var(--bg);
    border-radius: 2px;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
    pointer-events: none;
  }
  .flag.left {
    transform: translateX(-100%);
  }
  .happened {
    margin-left: 8px;
  }
  @container (max-width: 620px) {
    .modes {
      width: 100%;
    }
    .modes button {
      flex: 1;
      padding: 5px 4px;
    }
    .change {
      width: 100%;
    }
    .change button {
      flex: 1;
    }
    .when {
      gap: 6px;
      padding-left: 6px;
    }
    /* The time and the way back are what matter there. */
    .when.then .what,
    .roomy {
      display: none;
    }
    .tile {
      padding: 5px 9px 6px;
    }
    .value {
      font-size: 20px;
      height: 27px;
      line-height: 27px;
    }
  }
</style>
