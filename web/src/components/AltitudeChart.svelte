<script lang="ts">
  import { clockHour } from '../lib/clock'
  import type { AltitudeCurve } from '../lib/types'

  // A target's altitude through the night: daylight and twilight shaded, the Moon dashed, the
  // minimum altitude as a line, "now", and the planned time when the page shows another one.
  let {
    curve,
    minAltitude = 30,
    label = '',
    fill = false,
    plan = null,
  }: {
    curve: AltitudeCurve
    minAltitude?: number
    label?: string
    /** As tall as its box, rather than a fixed height. */
    fill?: boolean
    /** The time the page is showing instead of now (ms), marked on the chart. */
    plan?: number | null
  } = $props()

  // Drawn at the size it's given (no stretched text): its width, and a fixed height unless it fills its box.
  let width = $state(600)
  let height = $state(120)
  const W = $derived(Math.max(200, width))
  const H = $derived(fill ? Math.max(80, height) : 120)
  const PAD = { left: 28, right: 8, top: 20, bottom: 20 }

  const t0 = $derived(new Date(curve.points[0]?.utc ?? 0).getTime())
  const t1 = $derived(new Date(curve.points.at(-1)?.utc ?? 0).getTime())
  const x = (ms: number) => PAD.left + ((ms - t0) / Math.max(1, t1 - t0)) * (W - PAD.left - PAD.right)
  const y = (alt: number) => PAD.top + (1 - Math.max(0, Math.min(90, alt)) / 90) * (H - PAD.top - PAD.bottom)

  const path = (key: 'altitude' | 'moonAltitude') =>
    curve.points.map((p, i) => `${i ? 'L' : 'M'}${x(new Date(p.utc).getTime()).toFixed(1)},${y(p[key]).toFixed(1)}`).join('')

  // Sky brightness bands from the Sun's altitude: day, twilight, dark.
  const bands = $derived(
    curve.points.slice(1).map((p, i) => {
      const a = curve.points[i]
      const sun = (a.sunAltitude + p.sunAltitude) / 2
      return {
        x: x(new Date(a.utc).getTime()),
        w: x(new Date(p.utc).getTime()) - x(new Date(a.utc).getTime()) + 0.5,
        shade: sun > -0.8 ? 'day' : sun > -6 ? 'civil' : sun > -12 ? 'nautical' : sun > -18 ? 'astro' : 'dark',
      }
    }),
  )

  // Hour labels every 2 hours, or every 4, 6 or 12 when the chart is too narrow for them not to touch.
  const LabelSpace = 34 // px a "00:00" label needs (about 28) and a gap
  const hours = $derived.by(() => {
    const ticks: { x: number; text: string }[] = []
    const perHour = (W - PAD.left - PAD.right) / Math.max(1, (t1 - t0) / 3600_000)
    const every = [2, 4, 6, 12].find((h) => h * perHour >= LabelSpace) ?? 12
    const start = new Date(t0)
    start.setMinutes(0, 0, 0)
    for (let t = start.getTime() + 3600_000; t < t1; t += 3600_000) {
      const d = new Date(t)
      if (d.getHours() % every === 0) ticks.push({ x: x(t), text: clockHour(d) })
    }
    return ticks
  })

  let now = $state(Date.now())
  $effect(() => {
    const timer = setInterval(() => (now = Date.now()), 60_000)
    return () => clearInterval(timer)
  })

  // The site's own horizon in the target's direction through the night (it changes as the target moves round):
  // shaded up from the bottom, so where the target's line is inside it, it's behind the trees.
  const hasHorizon = $derived(curve.points.some((p) => p.horizon != null))
  const skyline = $derived(
    hasHorizon
      ? `M${x(t0).toFixed(1)},${y(0).toFixed(1)} ` +
          curve.points.map((p) => `L${x(new Date(p.utc).getTime()).toFixed(1)},${y(p.horizon ?? 0).toFixed(1)}`).join(' ') +
          ` L${x(t1).toFixed(1)},${y(0).toFixed(1)} Z`
      : '',
  )

  const peak = $derived(curve.points.reduce((best, p) => (p.altitude > best.altitude ? p : best), curve.points[0]))

  // The key along the top: a sample of each line and what it is. Text is ~5.6 px a character at 10 px.
  const key = $derived.by(() => {
    const items = [
      { cls: 'target', text: 'Target' },
      { cls: 'limit', text: `Above ${minAltitude}°` },
      ...(hasHorizon ? [{ cls: 'skyline', text: 'Your horizon' }] : []),
      { cls: 'moon', text: 'Moon' },
      { cls: 'now', text: 'Now' },
      ...(plan != null ? [{ cls: 'plan', text: 'Shown' }] : []),
    ]
    let at = PAD.left
    const placed = items.map((item) => {
      const here = { ...item, x: at, end: at + 16 + 4 + item.text.length * 5.6 }
      at = here.end + 12
      return here
    })
    return placed.filter((k) => k.end <= W - PAD.right) // a narrow chart shows what fits
  })
</script>

<div class="wrap" class:fill bind:clientWidth={width} bind:clientHeight={height}>
<svg viewBox="0 0 {W} {H}" width={W} height={H} class="chart" role="img" aria-label="Altitude of {label} through the night">
  {#each bands as b, i (i)}<rect class={b.shade} x={b.x} y={PAD.top} width={b.w} height={H - PAD.top - PAD.bottom} />{/each}
  {#each [0, 30, 60, 90] as a (a)}
    <line class="grid" x1={PAD.left} x2={W - PAD.right} y1={y(a)} y2={y(a)} />
    <text class="axis" x={PAD.left - 4} y={y(a) + 3} text-anchor="end">{a}°</text>
  {/each}
  {#if skyline}<path class="skyline" d={skyline} />{/if}
  <line class="limit" x1={PAD.left} x2={W - PAD.right} y1={y(minAltitude)} y2={y(minAltitude)} />
  {#each key as k (k.cls)}
    <line class={k.cls} x1={k.x} x2={k.x + 16} y1="9" y2="9" />
    <text class="axis" x={k.x + 20} y="12">{k.text}</text>
  {/each}
  {#each hours as h (h.x)}<text class="axis" x={h.x} y={H - 6} text-anchor="middle">{h.text}</text>{/each}
  <path class="moon" d={path('moonAltitude')} />
  <path class="target" d={path('altitude')} />
  {#if peak && peak.altitude > 0}
    <text class="peak" x={x(new Date(peak.utc).getTime())} y={Math.max(y(peak.altitude) - 4, PAD.top + 9)} text-anchor="middle">{peak.altitude.toFixed(0)}°</text>
  {/if}
  {#if now > t0 && now < t1}<line class="now" x1={x(now)} x2={x(now)} y1={PAD.top} y2={H - PAD.bottom} />{/if}
  {#if plan != null && plan > t0 && plan < t1}<line class="plan" x1={x(plan)} x2={x(plan)} y1={PAD.top} y2={H - PAD.bottom} />{/if}
</svg>
</div>

<style>
  .wrap {
    width: 100%;
  }
  .wrap.fill {
    flex: 1;
    min-height: 0;
    overflow: hidden;
  }
  .chart {
    display: block;
  }
  rect.day {
    fill: color-mix(in srgb, var(--accent) 18%, transparent);
  }
  rect.civil {
    fill: color-mix(in srgb, var(--accent) 12%, transparent);
  }
  rect.nautical {
    fill: color-mix(in srgb, var(--accent) 7%, transparent);
  }
  rect.astro {
    fill: color-mix(in srgb, var(--accent) 3%, transparent);
  }
  rect.dark {
    fill: transparent;
  }
  .grid {
    stroke: var(--panel-border);
    stroke-width: 1;
  }
  .limit {
    stroke: var(--warn);
    stroke-dasharray: 4 4;
    stroke-width: 1;
  }
  .axis {
    fill: var(--muted);
    font-size: 10px;
  }
  .target {
    fill: none;
    stroke: var(--ok);
    stroke-width: 2;
  }
  path.skyline {
    fill: color-mix(in srgb, var(--muted) 22%, transparent);
    stroke: var(--muted);
    stroke-width: 1;
  }
  line.skyline {
    stroke: var(--muted);
    stroke-width: 6;
    opacity: 0.5;
  }
  .moon {
    fill: none;
    stroke: var(--muted);
    stroke-width: 1.5;
    stroke-dasharray: 3 3;
  }
  .peak {
    fill: var(--ok);
    font-size: 10px;
  }
  .now {
    stroke: var(--danger);
    stroke-width: 1.5;
  }
  .plan {
    stroke: var(--warn);
    stroke-width: 2;
    stroke-dasharray: 2 3;
  }
</style>
