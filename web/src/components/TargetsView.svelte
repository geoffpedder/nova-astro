<script lang="ts">
  import Fold from './Fold.svelte'
  import TimeInput from './TimeInput.svelte'
  import { clockHM } from '../lib/clock'
  import { tick, untrack } from 'svelte'
  import { api } from '../lib/api'
  import { framing, mainView, planner, sequenceInbox, stellariumPick } from '../lib/inbox.svelte'
  import { formatDec, formatRa, mosaic, positionAngle, separation, type Sky } from '../lib/sky'
  import { act, mountLock, nick, nova } from '../lib/state.svelte'
  import { eqToHor, eqVec, lstDegrees, vecToAltAz, type ChartView } from '../lib/skyview'
  import type { AltitudeCurve, NightInfo, Sequence, SolvedFrame, TargetInfo, TonightFilters } from '../lib/types'
  import AltitudeChart from './AltitudeChart.svelte'
  import SkyChart from './SkyChart.svelte'
  import OfflineSky from './OfflineSky.svelte'
  import TemplateDialog from './TemplateDialog.svelte'

  // Target picker (search the catalog, what's well placed tonight, or anything clicked on the sky chart) and
  // framing tool (the camera's frame or a mosaic on the sky, rotated to match the camera), with the mount's
  // live position, feeding slews, centring and the sequence.

  const KEY = 'nova.framing'
  type BoxName = 'picker' | 'controls' | 'altitude'
  interface Box {
    x: number
    y: number
    w: number
    h: number
  }
  interface Saved {
    target: { name: string; ra: number; dec: number; info: TargetInfo | null } | null
    centre: Sky | null
    pa: number
    columns: number
    rows: number
    overlap: number
    chart: ChartView
    follow: boolean
    constellations: boolean
    atmosphere: boolean
    ground: boolean
    /** The patch of sky where guiding calibrates best. */
    calibration: boolean
    survey: string
    camera: string | null
    /** Which panels float over the chart (collapsed ones leave just their button in the toolbar). */
    show: { picker: boolean; controls: boolean; altitude: boolean }
    /** Panels moved or resized over the chart (px from its top-left); a missing one sits in its usual place. */
    boxes: Partial<Record<BoxName, Box>>
    /** Which boxes the chart draws: the planned frame, the mount's, the last plate solve's. */
    layers: { target: boolean; mount: boolean; solve: boolean }
    filters: TonightFilters
  }
  const defaults: Saved = {
    target: null,
    centre: null,
    pa: 0,
    columns: 1,
    rows: 1,
    overlap: 0.15,
    chart: { mode: 'horizon', lon: 180, lat: 40, fov: 100 },
    follow: false,
    constellations: true,
    atmosphere: true,
    ground: true,
    calibration: false,
    survey: 'tiles',
    camera: null,
    show: { picker: true, controls: true, altitude: true },
    boxes: {},
    layers: { target: true, mount: true, solve: true },
    filters: {
      groups: ['galaxy', 'nebula', 'cluster', 'planetary'],
      minSize: 10,
      maxSize: null,
      maxMagnitude: null,
      minAltitude: 30,
      minHours: 2,
      minMoonDistance: null,
      sort: 'best',
    },
  }
  function load(): Saved {
    try {
      const raw = localStorage.getItem(KEY)
      if (raw) {
        const s = JSON.parse(raw)
        // "auto" was the rendered images before the stored survey existed: the stored survey replaces it.
        const survey = !s.survey || s.survey === 'auto' ? 'tiles' : s.survey
        // The frame's rotation starts at 0° each time (match the camera, or turn it, for a target); the rest is kept.
        return { ...defaults, ...s, pa: 0, survey, chart: { ...defaults.chart, ...s.chart }, filters: { ...defaults.filters, ...s.filters }, show: { ...defaults.show, ...s.show }, boxes: { ...s.boxes }, layers: { ...defaults.layers, ...s.layers } }
      }
    } catch {
      // storage unavailable or unreadable: start fresh
    }
    return structuredClone(defaults)
  }
  const s = $state<Saved>(load())

  // The floating panels can be moved (by their heading) and resized (from their bottom-right corner) over the chart.
  let overlay = $state<HTMLElement>()
  let front = $state<BoxName | null>(null) // the last one grabbed, on top of the others
  const smallest: Record<BoxName, [number, number]> = { picker: [220, 320], controls: [220, 160], altitude: [240, 100] }
  function boxStyle(name: BoxName): string | undefined {
    const b = s.boxes[name]
    // Kept inside the chart when the window gets smaller.
    return b
      ? `left: clamp(0px, ${b.x}px, calc(100% - ${b.w}px)); top: clamp(0px, ${b.y}px, calc(100% - ${b.h}px)); width: min(${b.w}px, 100%); height: min(${b.h}px, 100%)`
      : undefined
  }
  function grab(e: PointerEvent, name: BoxName, resizing: boolean) {
    if (!overlay || e.button !== 0) return
    if (!resizing && (e.target as HTMLElement).closest('button, input, select, a, .grip')) return
    const panel = (e.currentTarget as HTMLElement).closest('.floating') as HTMLElement
    front = name
    const o = overlay.getBoundingClientRect()
    const r = panel.getBoundingClientRect()
    const start = { px: e.clientX, py: e.clientY, x: r.left - o.left, y: r.top - o.top, w: r.width, h: r.height }
    const clamp = (v: number, lo: number, hi: number) => Math.max(lo, Math.min(hi, v))
    let started = false
    const move = (ev: PointerEvent) => {
      const dx = ev.clientX - start.px
      const dy = ev.clientY - start.py
      if (!started) {
        if (Math.abs(dx) + Math.abs(dy) < 3) return // a click, not a drag
        started = true
        s.boxes[name] = { x: Math.round(start.x), y: Math.round(start.y), w: Math.round(start.w), h: Math.round(start.h) }
      }
      const b = s.boxes[name]
      if (!b) return
      if (resizing) {
        const [minW, minH] = smallest[name]
        b.w = Math.round(clamp(start.w + dx, minW, o.width - start.x))
        b.h = Math.round(clamp(start.h + dy, minH, o.height - start.y))
      } else {
        b.x = Math.round(clamp(start.x + dx, 0, o.width - start.w))
        b.y = Math.round(clamp(start.y + dy, 0, o.height - start.h))
      }
    }
    document.body.style.userSelect = 'none' // no text selected while dragging
    const up = () => {
      document.body.style.userSelect = ''
      window.removeEventListener('pointermove', move)
      window.removeEventListener('pointerup', up)
      window.removeEventListener('pointercancel', up)
    }
    window.addEventListener('pointermove', move)
    window.addEventListener('pointerup', up)
    window.addEventListener('pointercancel', up)
    e.preventDefault()
  }
  const placeBack = (name: BoxName) => delete s.boxes[name]
  $effect(() => {
    const json = JSON.stringify(s)
    try {
      localStorage.setItem(KEY, json)
    } catch {
      // ignore
    }
  })

  // ---- Camera field of view ----
  const cameras = $derived((nova.status?.optics ?? []).filter((o) => o.imageScale && o.sensorWidth && o.sensorHeight))
  // The one picked in Framing; otherwise the imaging camera, not whichever comes first in the list: a guide camera
  // connected for NOVA's guider sorts ahead of it ("ASI120…" before "ASI2600…") and has a different field.
  const mainCamera = $derived(nova.status?.camera?.name ?? null)
  const camera = $derived(
    cameras.find((c) => c.camera === s.camera) ??
      cameras.find((c) => c.camera === mainCamera) ??
      cameras.find((c) => c.connected) ??
      cameras[0] ??
      null,
  )
  const fieldW = $derived(camera ? (camera.imageScale! * camera.sensorWidth!) / 3600 : 1)
  const fieldH = $derived(camera ? (camera.imageScale! * camera.sensorHeight!) / 3600 : 0.67)
  const fieldText = (deg: number) => (deg >= 1 ? `${deg.toFixed(2)}°` : `${(deg * 60).toFixed(1)}′`)

  // ---- Frame(s) ----
  const centre = $derived<Sky | null>(s.centre ?? (s.target ? { ra: s.target.ra, dec: s.target.dec } : null))
  const panels = $derived(
    centre ? mosaic(centre, fieldW, fieldH, s.pa, Math.max(1, s.columns), Math.max(1, s.rows), Math.min(0.6, Math.max(0, s.overlap))) : [],
  )
  const frames = $derived(panels.map((p) => ({ centre: p.centre, corners: p.corners, label: String(p.index) })))

  const moveFrame = (p: Sky) => (s.centre = p)

  let chart = $state<SkyChart | null>(null)
  // The Layers drop-down: closes when clicking anywhere else.
  let layersOpen = $state(false)
  $effect(() => {
    if (!layersOpen) return
    const close = (e: PointerEvent) => {
      if (!(e.target as HTMLElement).closest('.layers')) layersOpen = false
    }
    window.addEventListener('pointerdown', close, true)
    return () => window.removeEventListener('pointerdown', close, true)
  })

  /** Picks a target; from the lists (not the chart) the chart also turns to it and zooms to frame it. */
  const targetName = (t: TargetInfo) => (t.commonName && t.group !== 'star' ? `${t.label} ${t.commonName}` : t.label)
  function select(t: TargetInfo, turn = true) {
    s.target = { name: targetName(t), ra: t.raHours, dec: t.decDegrees, info: t }
    s.centre = null
    matchNote = null
    if (turn) {
      // Picked from the list: get it out of the way of the chart, and show the framing controls.
      s.show.picker = false
      s.show.controls = true
      fit(t)
    }
  }

  // Turn to the frame and zoom to show it (and the target) with some sky around.
  function fit(t: TargetInfo | null = s.target?.info ?? null) {
    const c = centre ?? (t ? { ra: t.raHours, dec: t.decDegrees } : null)
    if (!c) return
    const span = Math.hypot(fieldW * Math.max(1, s.columns), fieldH * Math.max(1, s.rows))
    const size = (t?.majorArcmin ?? 0) / 60
    s.follow = false
    chart?.goto(c.ra, c.dec, Math.min(60, Math.max(0.5, Math.max(span, size) * 2.2)))
  }

  // ---- Site and mount, for the chart ----
  const site = $derived.by(() => {
    const st = nova.status?.site
    const active = st?.sites.find((x) => x.name === st.active)
    const where = active ?? st?.mountLocation ?? null
    return where ? { latitude: where.latitude, longitude: where.longitude } : null
  })
  // The active site's own horizon (trees, houses), drawn as the ground; a change re-rates Tonight and the curve.
  const horizon = $derived.by(() => {
    const st = nova.status?.site
    return st?.sites.find((x) => x.name === st.active)?.horizon ?? null
  })
  const horizonLabels = $derived.by(() => {
    const st = nova.status?.site
    return st?.sites.find((x) => x.name === st.active)?.horizonLabels ?? null
  })
  const horizonKey = $derived(JSON.stringify([horizon, nova.status?.site?.sites.find((x) => x.name === nova.status?.site?.active)?.horizonMargin ?? 0]))
  const mountInfo = $derived.by(() => {
    const m = nova.status?.mount
    return m?.connected ? { ra: m.raHours, dec: m.decDegrees, slewing: m.state === 'Slewing', name: nick(m.name) } : null
  })
  let clock = $state(Date.now())
  $effect(() => {
    const timer = setInterval(() => (clock = Date.now()), 30_000)
    return () => clearInterval(timer)
  })

  // ---- Another time, to plan ahead ----
  // The page can show the sky at a chosen moment (tonight before it's dark, another night). It's never remembered:
  // the page opens on now. While it's set the page says so plainly, the mount isn't drawn and nothing here moves it,
  // so a target that's up in the plan can't be slewed to as if it were up now.
  let planAt = $state<number | null>(null)
  let timeOpen = $state(false)
  const planning = $derived(planAt != null)
  const viewTime = $derived(planAt ?? clock)
  function setPlan(ms: number) {
    if (!Number.isFinite(ms)) return
    // Within a minute of now is now.
    planAt = Math.abs(ms - Date.now()) < 60_000 ? null : ms
  }
  function backToNow() {
    planAt = null
    timeOpen = false
  }
  const pad = (n: number) => String(n).padStart(2, '0')
  /** For a datetime-local input: the device's own time. */
  const localInput = (ms: number) => {
    const d = new Date(ms)
    return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
  }
  const sameDay = (a: number, b: number) => new Date(a).toDateString() === new Date(b).toDateString()
  const planLabel = $derived.by(() => {
    if (planAt == null) return 'now'
    const d = new Date(planAt)
    const clockTime = clockHM(d)
    return sameDay(planAt, clock) ? `${clockTime} today` : `${d.toLocaleDateString([], { weekday: 'short', day: 'numeric', month: 'short' })}, ${clockTime}`
  })
  const planAway = $derived.by(() => {
    if (planAt == null) return ''
    const minutes = Math.round(Math.abs(planAt - clock) / 60_000)
    const text =
      minutes < 60
        ? `${minutes} min`
        : minutes < 48 * 60
          ? `${Math.floor(minutes / 60)} h${minutes % 60 ? ` ${minutes % 60} min` : ''}`
          : `${Math.round(minutes / 1440)} days`
    return planAt > clock ? `in ${text}` : `${text} ago`
  })
  const planLock = $derived(planning ? `The chart shows ${planLabel}, not the sky now: go back to now to move the mount` : null)

  // Changing the time keeps the target in the middle: in Horizon view the sky turns under the chart, and the target
  // would slide out of it. Once the chart has the new time, so it's put where it is then.
  let centredFor: number | null = null
  $effect(() => {
    const at = planAt
    if (at === centredFor) return
    centredFor = at
    const c = untrack(() => centre ?? (s.target ? { ra: s.target.ra, dec: s.target.dec } : null))
    if (!c) return
    s.follow = false
    void tick().then(() => chart?.goto(c.ra, c.dec))
  })

  // Where the selected target is at the time shown.
  const targetAltAz = $derived.by(() => {
    if (!site || !s.target) return null
    return vecToAltAz(eqToHor(eqVec(s.target.ra, s.target.dec), lstDegrees(new Date(viewTime), site.longitude), site.latitude))
  })
  const compass = (az: number) => ['N', 'NE', 'E', 'SE', 'S', 'SW', 'W', 'NW'][Math.round(az / 45) % 8]

  // ---- Search and tonight's list ----
  let query = $state('')
  let results = $state<TargetInfo[]>([])
  let searchTimer: ReturnType<typeof setTimeout> | undefined
  $effect(() => {
    const q = query.trim()
    const at = planAt // the Moon and planets where they are at the chart's time
    clearTimeout(searchTimer)
    if (!q) {
      results = []
      return
    }
    searchTimer = setTimeout(async () => {
      try {
        results = await api.searchTargets(q, 30, at)
      } catch (e) {
        nova.error = (e as Error).message
      }
    }, 200)
  })

  // A Moon or planet target moves with the chart's time: placed again for each time picked (the frame with it, unless
  // it was moved off the target).
  let moved = 0
  $effect(() => {
    const at = planAt
    const target = untrack(() => s.target)
    if (target?.info?.group !== 'planet') return
    const asked = ++moved
    const timer = setTimeout(async () => {
      try {
        const found = (await api.searchTargets(target.info!.label, 5, at)).find((t) => t.label === target.info!.label)
        if (!found || asked !== moved || untrack(() => s.target) !== target) return
        s.target = { ...target, name: targetName(found), ra: found.raHours, dec: found.decDegrees, info: found }
      } catch {
        // keeps where it was
      }
    }, 150)
    return () => clearTimeout(timer)
  })

  let tonight = $state<TargetInfo[]>([])
  let tonightCount = $state(0)
  let night = $state<NightInfo | null>(null)
  let tonightError = $state<string | null>(null)
  let loading = $state(false)
  let tonightTimer: ReturnType<typeof setTimeout> | undefined
  // Re-rate when the filters or the site change, every 10 minutes (the night moves on), and after a failure.
  const siteKey = $derived(`${nova.status?.site?.active ?? ''}|${nova.status?.mount?.connected ?? false}`)
  let refresh = $state(0)
  $effect(() => {
    const timer = setInterval(() => refresh++, 10 * 60_000)
    return () => clearInterval(timer)
  })
  $effect(() => {
    const filters = $state.snapshot(s.filters)
    const at = planAt
    void siteKey
    void horizonKey
    void refresh
    clearTimeout(tonightTimer)
    tonightTimer = setTimeout(async () => {
      loading = true
      try {
        const r = await api.tonight(filters as TonightFilters, 150, at)
        tonight = r.targets
        tonightCount = r.count
        night = r.night
        tonightError = null
      } catch (e) {
        tonightError = (e as Error).message
        tonightTimer = setTimeout(() => refresh++, 15_000)
      } finally {
        loading = false
      }
    }, 300)
  })
  const toggleGroup = (g: string) =>
    (s.filters.groups = s.filters.groups.includes(g) ? s.filters.groups.filter((x) => x !== g) : [...s.filters.groups, g])
  const optional = (v: string) => (v.trim() === '' ? null : Number(v))

  // The night the time slider runs along: an hour before sunset to sunrise (past sunrise is the next night's).
  const nightSpan = $derived.by(() => {
    if (!night) return null
    const from = new Date(night.sunset).getTime() - 3600_000
    const to = new Date(night.sunrise).getTime() - 60_000
    return to > from ? { from, to } : null
  })
  const nightMarks = $derived.by(() => {
    if (!night) return []
    const dark = [new Date(night.darkStart).getTime(), new Date(night.darkEnd).getTime()]
    return [
      { text: 'Sunset', at: new Date(night.sunset).getTime() },
      { text: 'Dark', at: dark[0] },
      { text: 'Middle', at: (dark[0] + dark[1]) / 2 },
      { text: 'Dawn', at: dark[1] },
    ]
  })
  const nightName = $derived(
    planning && night ? `Night of ${new Date(night.sunset).toLocaleDateString([], { weekday: 'short', day: 'numeric', month: 'short' })}` : 'Tonight',
  )

  const time = (iso: string | null | undefined) => (iso ? clockHM(iso) : '–')
  const size = (t: TargetInfo) =>
    t.majorArcmin == null
      ? ''
      : t.majorArcmin >= 60
        ? `${(t.majorArcmin / 60).toFixed(1)}°`
        : t.majorArcmin < 1
          ? `${Math.round(t.majorArcmin * 60)}″`
          : `${Math.round(t.majorArcmin)}′`

  // ---- Altitude through the night, for the frame centre ----
  let curve = $state<AltitudeCurve | null>(null)
  let curveTimer: ReturnType<typeof setTimeout> | undefined
  $effect(() => {
    const c = centre
    const at = planAt
    void horizonKey
    clearTimeout(curveTimer)
    if (!c) return
    curveTimer = setTimeout(async () => {
      try {
        curve = await api.altitudeCurve(formatRa(c.ra), formatDec(c.dec), at)
      } catch {
        curve = null
      }
    }, 400)
  })

  // ---- The last plate solve, to rotate the camera to match ----
  let solved = $state<SolvedFrame | null>(null)
  const lastSolve = $derived(nova.status?.plateSolve?.last)
  $effect(() => {
    if (!lastSolve?.solved) {
      solved = null
      return
    }
    void lastSolve.finishedUtc
    api.solvedFrame(lastSolve.imageId).then((f) => (solved = f))
  })
  const solvedCorners = $derived(solved ? solved.corners.map((c) => ({ ra: c.raHours, dec: c.decDegrees })) : null)
  const solvedInfo = $derived.by(() => {
    if (!solvedCorners || !solved) return null
    const c = { ra: solved.center.raHours, dec: solved.center.decDegrees }
    // The angle to the middle of the top edge.
    const mid = midpoint(solvedCorners[0], solvedCorners[1])
    return { pa: positionAngle(c, mid), centre: c, offset: centre ? separation(c, centre) * 60 : null }
  })
  function midpoint(a: Sky, b: Sky): Sky {
    const v = (p: Sky) => {
      const ra = p.ra * 15 * (Math.PI / 180)
      const d = (p.dec * Math.PI) / 180
      return [Math.cos(d) * Math.cos(ra), Math.cos(d) * Math.sin(ra), Math.sin(d)]
    }
    const [x, y, z] = v(a).map((k, i) => k + v(b)[i])
    const ra = (Math.atan2(y, x) * 180) / Math.PI / 15
    return { ra: ra < 0 ? ra + 24 : ra, dec: (Math.atan2(z, Math.hypot(x, y)) * 180) / Math.PI }
  }
  // From Stellarium (Mount panel): frame the object picked there. The catalogue's entry, when it's the same object,
  // gives it its usual name and size (for zooming to fit); otherwise Stellarium's name and position.
  $effect(() => {
    const request = stellariumPick.request
    if (!request) return
    stellariumPick.request = null
    void (async () => {
      let info: TargetInfo | null = null
      try {
        const found = await api.searchTargets(request.name, 5, untrack(() => planAt))
        info = found.find((t) => separation({ ra: t.raHours, dec: t.decDegrees }, { ra: request.ra, dec: request.dec }) < 0.2) ?? null
      } catch {
        // offline catalogue unavailable: Stellarium's own name will do
      }
      if (info) select(info, false)
      else {
        s.target = { name: request.name, ra: request.ra, dec: request.dec, info: null }
        s.centre = null
        matchNote = null
      }
      s.layers.target = true
      await tick()
      fit(info)
    })()
  })

  // "Match framing" from the image viewer: once that image's solve is here, frame exactly what it shows.
  let matchNote = $state<string | null>(null)
  $effect(() => {
    const request = framing.request
    if (!request) return
    if (solved?.imageId !== request.imageId) {
      // An image from the history: fetch its solved outline (the apply below runs when it arrives).
      api.solvedFrame(request.imageId).then((f) => {
        if (f) solved = f
        else framing.request = null
      })
      return
    }
    if (!solvedInfo) return
    const info = solvedInfo
    const corners = solvedCorners!
    framing.request = null
    s.target = { name: request.name, ra: info.centre.ra, dec: info.centre.dec, info: null }
    s.centre = null
    s.pa = Math.round(info.pa * 10) / 10 % 360
    s.columns = 1
    s.rows = 1
    s.layers.target = true
    s.layers.solve = true
    s.show.controls = true
    s.show.picker = false
    // An image from another camera or telescope won't match this camera's frame size: say so.
    const across = separation(corners[0], corners[1])
    const down = separation(corners[1], corners[2])
    const off = Math.max(Math.abs(across / fieldW - 1), Math.abs(down / fieldH - 1))
    matchNote =
      off > 0.1
        ? `The image covers ${fieldText(across)} × ${fieldText(down)}; ${camera ? `${nick(camera.camera)} covers ${fieldText(fieldW)} × ${fieldText(fieldH)}` : 'this camera differs'}. Pick the camera it was taken with to compare like with like.`
        : null
    fit(null)
  })

  // How far the camera is from the plan's rotation, the short way round.
  const turnBy = $derived(solvedInfo ? ((((s.pa - solvedInfo.pa) % 360) + 540) % 360) - 180 : null)

  // ---- Actions ----
  const mountReady = $derived(nova.status?.mount?.connected ?? false)
  const sequenceRunning = $derived(nova.status?.sequencer?.running ?? false)
  const cameraReady = $derived(nova.status?.camera?.connected ?? false)
  const rotating = $derived(nova.status?.plateSolve?.rotation?.running ?? false)
  const centreRa = $derived(centre ? formatRa(centre.ra) : '')
  const centreDec = $derived(centre ? formatDec(centre.dec) : '')

  // The frame (or mosaic panels) as sequence targets: what "Add to sequence" and a sequence target's
  // "From target planner" use.
  const asTargets = $derived.by(() => {
    if (!centre) return []
    const name = s.target?.name ?? 'Target'
    return panels.map((p) => ({
      name: panels.length > 1 ? `${name} panel ${p.index}` : name,
      ra: formatRa(p.centre.ra),
      dec: formatDec(p.centre.dec),
      rotation: Math.round(s.pa * 10) / 10,
    }))
  })
  $effect(() => {
    planner.frame = asTargets.length
      ? { name: s.target?.name ?? 'Target', panels: asTargets, centre: { ra: centreRa, dec: centreDec } }
      : null
  })

  function addToSequence() {
    if (!centre) return
    sequenceInbox.targets.push(...asTargets)
    mainView.view = 'sequence'
  }
  let pickTemplate = $state(false)
  function addFromTemplate(template: Sequence) {
    pickTemplate = false
    if (sequenceRunning) return
    sequenceInbox.template = template
    addToSequence()
  }

  function frameMount() {
    const m = nova.status?.mount
    if (!m?.connected) return
    s.target = { name: 'Mount position', ra: m.raHours, dec: m.decDegrees, info: null }
    s.centre = null
    fit(null)
  }
</script>

{#if pickTemplate}
  <TemplateDialog
    title="Add {s.target?.name ?? 'the target'}{panels.length > 1 ? ` (${panels.length} panels)` : ''} from a template"
    about="Adds it to the plan with the template's frames. An empty plan takes the template's settings too."
    onpick={addFromTemplate}
    onclose={() => (pickTemplate = false)}
  />
{/if}

<div class="targets">
  <!-- While another time is shown this row is the planning bar, in the same place and at the same height, so the
       chart (and the time slider being dragged) doesn't move when it comes and goes. -->
  <div class="title" class:planning role={planning ? 'status' : undefined}>
    {#if planning}
      <b class="plan-tag">Planning view</b>
      <span class="plan-when">{planLabel} <span class="plan-more">({planAway}), not the sky now</span></span>
    {/if}
    {#if s.target}
      <b class="target-name">{s.target.name}</b>
      {#if s.target.info && !planning}
        {@const t = s.target.info}
        <span class="muted">{t.typeName}{#if size(t)}, {size(t)}{/if}{#if t.magnitude != null}, magnitude {t.magnitude}{/if}</span>
      {/if}
      {#if targetAltAz}
        <span class="muted small" class:bad={targetAltAz.alt < 0}
          >{targetAltAz.alt.toFixed(0)}° up in the {compass(targetAltAz.az)}{targetAltAz.alt < 0 ? ' (below the horizon)' : ''}{planning ? ' then' : ''}</span
        >
      {/if}
      {#if !planning}<span class="mono muted small">frame centre {centreRa} {centreDec}</span>{/if}
    {:else if !planning}
      <span class="muted">Search, pick from tonight's list, or click anything on the sky to plan a target.</span>
    {/if}
    {#if planning}
      <span class="plan-space"></span>
      <button class="plan-back" onclick={backToNow} title="Show the sky as it is now; the mount can be moved again">Back to now</button>
    {/if}
  </div>

  <div class="canvas" class:planning>
    <SkyChart
      time={planAt}
      bind:this={chart}
      bind:view={s.chart}
      bind:follow={s.follow}
      constellations={s.constellations}
      atmosphere={s.atmosphere}
      ground={s.ground}
      calibration={s.calibration}
      sunZone={nova.status?.site?.sunProtection
        ? { degrees: nova.status.site.sunAvoidance, active: nova.status.site.sunAltitude == null || nova.status.site.sunAltitude > -3 }
        : null}
      {site}
      {horizon}
      {horizonLabels}
      survey={s.survey}
      frames={s.layers.target ? frames : []}
      frameCentre={centre}
      onmoveframe={moveFrame}
      frameAngle={s.layers.target && centre ? s.pa : null}
      onrotateframe={(pa) => (s.pa = pa)}
      solved={s.layers.solve ? solvedCorners : null}
      solvedAngle={solvedInfo?.pa ?? null}
      showMount={s.layers.mount && !planning}
      mount={planning ? null : mountInfo}
      mountFrame={camera ? { width: fieldW, height: fieldH, pa: solvedInfo?.pa ?? s.pa } : null}
      selected={s.target && s.layers.target ? { ra: s.target.ra, dec: s.target.dec } : null}
      onselect={(t) => select(t, false)}
    />
    <!-- Everything else floats over the chart; each panel collapses to its button in the toolbar. -->
    <div class="overlay" bind:this={overlay}>
      <div class="toolbar">
        <button class="secondary panel-toggle" class:on={s.show.picker} aria-pressed={s.show.picker} onclick={() => (s.show.picker = !s.show.picker)}
          title="Search and tonight's best targets">☰ Targets</button
        >
        <!-- The panel toggles sit together at the start, so a narrow window wraps the chart's own controls instead. -->
        <span class="panel-buttons">
        {#if curve && centre}
          <button class="secondary panel-toggle" class:on={s.show.altitude} aria-pressed={s.show.altitude} onclick={() => (s.show.altitude = !s.show.altitude)}
            title="The target's altitude through the night">Altitude</button
          >
        {/if}
        {#if centre}
          <button class="secondary panel-toggle" class:on={s.show.controls} aria-pressed={s.show.controls} onclick={() => (s.show.controls = !s.show.controls)}
            title="Camera, rotation, mosaic, slew and centre">Framing</button
          >
        {/if}
        </span>
        <div class="switch" class:right={s.chart.mode === 'equatorial'} role="group" aria-label="Chart orientation">
          <button
            class:on={s.chart.mode === 'horizon'}
            disabled={!site}
            title={site ? 'Horizon level, as you see the sky' : 'Set your site to see the horizon'}
            onclick={() => (s.chart.mode = 'horizon')}>Horizon</button
          >
          <button class:on={s.chart.mode === 'equatorial'} title="Celestial north up" onclick={() => (s.chart.mode = 'equatorial')}>Equatorial</button>
        </div>
        <button class="secondary" onclick={() => chart?.zoomAt(null, 1 / 1.5)} title="Zoom in">＋</button>
        <button class="secondary" onclick={() => chart?.zoomAt(null, 1.5)} title="Zoom out">－</button>
        <button class="secondary" disabled={!centre} onclick={() => fit()} title="Turn to the target and frame it">Target</button>
        <div class="layers">
          <button class="secondary time-button" class:planning aria-expanded={timeOpen} onclick={() => (timeOpen = !timeOpen)}
            title="Show the sky at another time, to plan the night before it's dark"><span>Time: {planLabel}</span> ▾</button>
          {#if timeOpen}
            <div class="layers-menu time-menu panel over" role="group" aria-label="The time the chart shows">
              <label class="stack">
                Show the sky at
                <span class="date-time">
                  <input type="date" value={localInput(viewTime).slice(0, 10)}
                    onchange={(e) => e.currentTarget.value && setPlan(new Date(`${e.currentTarget.value}T${localInput(viewTime).slice(11)}`).getTime())} />
                  <TimeInput value={localInput(viewTime).slice(11)}
                    onchange={(v) => v && setPlan(new Date(`${localInput(viewTime).slice(0, 10)}T${v}`).getTime())} />
                </span>
              </label>
              {#if nightSpan}
                <label class="stack">
                  {nightName}
                  <input
                    type="range"
                    min={nightSpan.from}
                    max={nightSpan.to}
                    step={300_000}
                    value={Math.max(nightSpan.from, Math.min(nightSpan.to, viewTime))}
                    oninput={(e) => setPlan(Number(e.currentTarget.value))}
                    aria-label="Time through the night"
                  />
                </label>
                <div class="quick">
                  {#each nightMarks as m (m.text)}
                    <button class="secondary" onclick={() => setPlan(m.at)} title={time(new Date(m.at).toISOString())}>{m.text}</button>
                  {/each}
                </div>
              {/if}
              <div class="quick">
                <button class="secondary" onclick={() => setPlan(viewTime - 3600_000)}>−1 h</button>
                <button class="secondary" onclick={() => setPlan(viewTime + 3600_000)}>+1 h</button>
                <button class="secondary" onclick={() => setPlan(viewTime - 86400_000)}>−1 day</button>
                <button class="secondary" onclick={() => setPlan(viewTime + 86400_000)}>+1 day</button>
              </div>
              <hr />
              <button class="secondary" disabled={!planning} onclick={backToNow}>Back to now</button>
            </div>
          {/if}
        </div>
        <div class="layers">
          <button class="secondary" aria-expanded={layersOpen} onclick={() => (layersOpen = !layersOpen)} title="What the chart draws">Layers ▾</button>
          {#if layersOpen}
            <div class="layers-menu panel over" role="group" aria-label="Chart layers">
              <button class="secondary reset-boxes" disabled={!Object.keys(s.boxes).length} onclick={() => (s.boxes = {})}
                title="The Targets, Framing and Altitude panels back where they started, at their usual size">Put panels back</button>
              <hr />
              <label class="check" title="The daytime sky's blue glow and the bright haze round the Sun">
                <input type="checkbox" bind:checked={s.atmosphere} /> Atmosphere
              </label>
              <label class="check" title="The ground below the horizon">
                <input type="checkbox" bind:checked={s.ground} /> Ground
              </label>
              <label class="check" title="Constellation figures and names">
                <input type="checkbox" bind:checked={s.constellations} /> Constellations
              </label>
              <label class="check" title="Where PHD2 calibrates best: near the celestial equator and the meridian">
                <input type="checkbox" bind:checked={s.calibration} /> Calibration area
              </label>
              <hr />
              <label class="check" title="The planned frame (yellow) and the target marker">
                <input type="checkbox" bind:checked={s.layers.target} /> Target
              </label>
              <label class="check" title="The mount's reticle and camera frame (red)">
                <input type="checkbox" bind:checked={s.layers.mount} /> Mount
              </label>
              <label class="check" title="The last plate solve's frame (green)">
                <input type="checkbox" bind:checked={s.layers.solve} /> Solve
              </label>
            </div>
          {/if}
        </div>
        <label class="check follow" title="Keep the mount in the middle of the chart">
          <input type="checkbox" bind:checked={s.follow} disabled={!mountInfo || planning} /> Follow
        </label>
        <select class="survey" bind:value={s.survey} title="Sky imagery: the stored survey is instant (and offline once downloaded); the high-res images are rendered for each view, online only">
          <option value="tiles">Sky: DSS (stored, fast)</option>
          <option value="CDS/P/DSS2/color">Sky: high-res DSS colour (online, slow)</option>
          <option value="CDS/P/DSS2/red">Sky: high-res DSS red (online, slow)</option>
          <option value="CDS/P/Mellinger/color">Sky: wide-field Mellinger (online)</option>
          <option value="none">Sky: stars only</option>
        </select>
        <OfflineSky />
      </div>
      <div class="side left">
        {#if s.show.picker}
          <section class="picker floating" class:free={!!s.boxes.picker} class:front={front === 'picker'} style={boxStyle('picker')} aria-label="Find a target">
            <div class="floating-head" role="presentation" title="Drag to move, double-click to put back"
              onpointerdown={(e) => grab(e, 'picker', false)} ondblclick={() => placeBack('picker')}>
              <b>Targets</b>
              <button class="collapse" title="Hide (the Targets button brings it back)" aria-label="Hide the target list" onclick={() => (s.show.picker = false)}>✕</button>
            </div>
            <input class="search" type="search" placeholder="Search: M 31, NGC 7000, Heart, Sh2-129…" bind:value={query} aria-label="Search targets" />

            {#if query.trim()}
              <div class="list">
                {#each results as t (t.label)}
                  <button class="item" class:selected={s.target?.info?.label === t.label} onclick={() => select(t)}>
                    <span class="name"><b>{t.label}</b>{#if t.commonName}<span class="common muted">{t.commonName}</span>{/if}</span>
                    <span class="meta muted">{t.typeName}{#if size(t)}, {size(t)}{/if}{#if t.magnitude != null}, magnitude {t.magnitude}{/if}</span>
                  </button>
                {:else}
                  <p class="muted small">Nothing by that name.</p>
                {/each}
              </div>
            {:else}
              <div class="tonight-head">
                <b>{nightName}</b>
                {#if night}
                  <span class="muted small">
                    Dark {time(night.darkStart)}–{time(night.darkEnd)}, Moon {Math.round(night.moonIllumination * 100)}%
                    {night.moonWaxing ? 'waxing' : 'waning'}
                  </span>
                {/if}
              </div>
              <div class="filters">
                <div class="chips">
                  {#each [['galaxy', 'Galaxies'], ['nebula', 'Nebulae'], ['cluster', 'Clusters'], ['planetary', 'Planetary']] as [g, text] (g)}
                    <button class="chip" class:on={s.filters.groups.includes(g)} aria-pressed={s.filters.groups.includes(g)} onclick={() => toggleGroup(g)}
                      >{text}</button
                    >
                  {/each}
                </div>
                <label title="Lowest altitude that counts as 'up'">Above <input type="number" min="0" max="80" bind:value={s.filters.minAltitude} />°</label>
                <label title="At least this many hours of darkness above that altitude">for <input type="number" min="0" max="12" step="0.5" bind:value={s.filters.minHours} /> h</label>
                <label title="Smallest size, arcminutes"
                  >Size ≥ <input
                    type="number"
                    min="0"
                    value={s.filters.minSize ?? ''}
                    onchange={(e) => (s.filters.minSize = optional(e.currentTarget.value))}
                  />′</label
                >
                <label title="Faintest magnitude (objects without one are kept, except galaxies)"
                  >Mag ≤ <input
                    type="number"
                    step="0.5"
                    value={s.filters.maxMagnitude ?? ''}
                    onchange={(e) => (s.filters.maxMagnitude = optional(e.currentTarget.value))}
                  /></label
                >
                <label>
                  Sort
                  <select bind:value={s.filters.sort}>
                    <option value="best">Best</option>
                    <option value="transit">Highest at</option>
                    <option value="altitude">Altitude</option>
                    <option value="size">Size</option>
                    <option value="brightness">Brightness</option>
                  </select>
                </label>
              </div>
              {#if tonightError}
                <p class="bad small">{tonightError}</p>
              {:else}
                <p class="muted small">{loading ? 'Rating…' : `${tonightCount} match${tonightCount === 1 ? '' : 'es'}${tonightCount > tonight.length ? `, best ${tonight.length} shown` : ''}`}</p>
              {/if}
              <div class="list">
                {#each tonight as t (t.label)}
                  <button class="item" class:selected={s.target?.info?.label === t.label} onclick={() => select(t)}>
                    <span class="name"><b>{t.label}</b>{#if t.commonName}<span class="common muted">{t.commonName}</span>{/if}</span>
                    <span class="meta muted">
                      {t.typeName}{#if size(t)}, {size(t)}{/if}{#if t.visibility}.
                        Up {t.visibility.hoursAbove.toFixed(1)} h, highest {Math.round(t.visibility.maxAltitude)}° at {time(t.visibility.bestUtc)}{/if}
                    </span>
                  </button>
                {/each}
              </div>
            {/if}
            <div class="row">
              <button class="secondary" disabled={!mountReady || planning} onclick={frameMount} title={planLock ?? 'Frame wherever the mount points now'}>Frame the mount position</button>
            </div>
            <div class="grip" role="presentation" title="Drag to resize" onpointerdown={(e) => grab(e, 'picker', true)}></div>
          </section>
        {/if}
      </div>
      <div class="bottom" class:free={!!s.boxes.altitude}>
        {#if curve && centre && s.show.altitude}
          <div class="altitude floating" class:free={!!s.boxes.altitude} class:front={front === 'altitude'} style={boxStyle('altitude')} role="presentation"
            title="Drag to move, double-click to put back" onpointerdown={(e) => grab(e, 'altitude', false)} ondblclick={() => placeBack('altitude')}>
            <button class="collapse" title="Hide (the Altitude button brings it back)" aria-label="Hide the altitude chart" onclick={() => (s.show.altitude = false)}>✕</button>
            <AltitudeChart {curve} plan={planAt} minAltitude={s.filters.minAltitude} label={s.target?.name} fill={!!s.boxes.altitude} />
            <div class="grip" role="presentation" title="Drag to resize" onpointerdown={(e) => grab(e, 'altitude', true)}></div>
          </div>
        {/if}
      </div>
      <div class="side right">
        {#if centre && s.show.controls}
          <div class="controls floating" class:free={!!s.boxes.controls} class:front={front === 'controls'} style={boxStyle('controls')} aria-label="Framing">
            <div class="floating-head" role="presentation" title="Drag to move, double-click to put back"
              onpointerdown={(e) => grab(e, 'controls', false)} ondblclick={() => placeBack('controls')}>
              <b>Framing</b>
              <button class="collapse" title="Hide (the Framing button brings it back)" aria-label="Hide the framing controls" onclick={() => (s.show.controls = false)}>✕</button>
            </div>
            <label>
              Camera
              <select
                value={camera?.camera ?? ''}
                onchange={(e) => (s.camera = e.currentTarget.value)}
                title="Field of view from the camera's sensor and its active optics preset"
              >
                {#each cameras as c (c.camera)}<option value={c.camera}>{nick(c.camera)} ({c.activePreset})</option>{/each}
              </select>
            </label>
            {#if camera}
              <span class="muted small">{fieldText(fieldW)} × {fieldText(fieldH)} at {camera.imageScale?.toFixed(2)}″/px</span>
            {:else}
              <span class="bad small">Connect the camera once and set its optics (focal length) to get its field of view.</span>
            {/if}

            <label title="Position angle of the top of the frame: degrees from north through east">
              Rotation
              <span class="inline">
                <input type="range" min="0" max="359" step="1" bind:value={s.pa} />
                <input type="number" min="0" max="359" step="0.5" bind:value={s.pa} />°
              </span>
            </label>

            <Fold id="targets-mosaic" title="Mosaic">
              {#snippet summary()}{s.columns * s.rows > 1 ? `${s.columns} × ${s.rows} panels, ${Math.round(s.overlap * 100)}% overlap` : 'single frame'}{/snippet}
              <span class="inline">
                <input type="number" min="1" max="8" bind:value={s.columns} aria-label="Columns" /> ×
                <input type="number" min="1" max="8" bind:value={s.rows} aria-label="Rows" /> panels,
                <input
                  type="number"
                  min="0"
                  max="60"
                  step="5"
                  value={Math.round(s.overlap * 100)}
                  onchange={(e) => (s.overlap = Number(e.currentTarget.value) / 100)}
                  aria-label="Overlap percent"
                />% overlap
              </span>
            </Fold>

            <span class="inline">
              <button class="secondary" disabled={!s.centre} onclick={() => (s.centre = null)} title="Put the frame back on the target">Frame on target</button>
            </span>

            {#if matchNote}<p class="bad small">{matchNote}</p>{/if}
            {#if solvedInfo}
              <div class="solve">
                <label class="check"><input type="checkbox" bind:checked={s.layers.solve} /> Last plate solve (green)</label>
                <span class="small">
                  rotation {solvedInfo.pa.toFixed(1)}°{#if turnBy != null && Math.abs(turnBy) >= 0.5}, turn the camera {Math.abs(turnBy).toFixed(1)}°
                    {turnBy > 0 ? 'anticlockwise' : 'clockwise'} on the sky{:else}, matches the plan{/if}
                  {#if solvedInfo.offset != null}, {solvedInfo.offset.toFixed(1)}′ from the frame centre{/if}
                </span>
                <button class="link" onclick={() => (s.pa = Math.round(solvedInfo.pa * 10) / 10)} title="Plan with the camera as it is now"
                  >Use the camera's rotation</button
                >
              </div>
            {/if}

            {#if planning}
              <p class="plan-note small">
                The chart isn't showing the sky now, so Slew, Centre and Match rotation are off.
                <button class="link" onclick={backToNow}>Back to now</button>
              </p>
            {/if}
            <div class="actions">
              <!-- Centre is the usual choice; plain Slew is for when plate solving can't help. -->
              <button
                disabled={!mountReady || !!mountLock() || planning}
                onclick={() => !planning && act(() => api.center(centreRa, centreDec))}
                title={planLock ?? mountLock() ?? 'GoTo, then plate solve and correct until the frame centre is centred'}>Centre</button
              >
              <button
                class="secondary"
                disabled={!mountReady || !!mountLock() || planning}
                onclick={() => !planning && act(() => api.slew(centreRa, centreDec))}
                title={planLock ?? mountLock() ?? 'GoTo the frame centre, without plate solving'}>Slew</button
              >
              <button
                class="secondary"
                disabled={!cameraReady || rotating || !!mountLock() || planning}
                onclick={() => !planning && act(() => api.matchRotation(centreRa, centreDec, s.pa))}
                title={planLock ??
                  mountLock() ??
                  `Take a frame and measure the camera's angle, then turn it to ${s.pa.toFixed(1)}°: with the rotator if one is connected, otherwise it tells you which way to turn the camera. Checks again after each turn`}
                >Match rotation</button
              >
              <button
                disabled={sequenceRunning}
                onclick={addToSequence}
                title={sequenceRunning ? 'Stop the sequence to change its targets' : 'Add as a sequence target (one per mosaic panel)'}
                >Add to sequence{panels.length > 1 ? ` (${panels.length})` : ''}</button
              >
              <button
                class="secondary"
                disabled={sequenceRunning}
                onclick={() => (pickTemplate = true)}
                title={sequenceRunning
                  ? 'Stop the sequence to change its targets'
                  : "Add as a sequence target (one per mosaic panel) with a template's frames"}>From template…</button
              >
            </div>
            <div class="grip sticky" role="presentation" title="Drag to resize" onpointerdown={(e) => grab(e, 'controls', true)}></div>
          </div>
        {/if}
      </div>
    </div>
  </div>
</div>

<style>
  /* The chart fills the tab; the target list, framing controls and altitude chart float over it. */
  .targets {
    /* The title, the planning bar when it's there, then the chart with what's left. */
    display: flex;
    flex-direction: column;
    gap: 8px;
    min-height: 0;
  }
  .targets > .canvas {
    flex: 1;
  }
  /* Another time than now: said across the top, and the chart ringed, so it can't be taken for the sky now. */
  .title.planning {
    padding: 0 4px 0 10px;
    align-items: center;
    background: color-mix(in srgb, var(--warn) 22%, var(--panel));
    border: 1px solid var(--warn);
    border-left-width: 5px;
    font-variant-numeric: tabular-nums;
  }
  /* One line, whatever the width: a second line would push the chart down. The target's name gives way first. */
  .title.planning {
    flex-wrap: nowrap;
    overflow: hidden;
  }
  .title.planning > :global(*) {
    flex-shrink: 0;
    white-space: nowrap;
  }
  .title.planning > .target-name,
  .title.planning > .plan-when {
    flex-shrink: 1;
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .title.planning > .plan-space {
    flex: 1 1 0;
  }
  /* A phone: the time is what matters, so the target and its altitude give it the room. */
  @media (max-width: 720px) {
    .title.planning {
      gap: 6px;
      padding-left: 6px;
    }
    .title.planning > .target-name,
    .title.planning > .muted,
    .plan-more {
      display: none;
    }
  }
  .plan-tag {
    color: var(--warn);
    text-transform: uppercase;
    letter-spacing: 0.06em;
    font-size: var(--fs-label);
  }
  .plan-when {
    font-weight: 600;
  }
  .plan-space {
    flex: 1;
  }
  .plan-back {
    padding: 3px 10px;
    font-size: var(--fs-label);
  }
  .canvas.planning::after {
    content: '';
    position: absolute;
    inset: 0;
    border: 3px dashed var(--warn);
    pointer-events: none;
    z-index: 5;
  }
  .time-button.planning {
    color: var(--accent-text);
    background: var(--warn) !important;
    border-color: var(--warn);
    font-weight: 600;
  }
  /* As wide as its longest label ("Time: Wed 30 Sep, 00:00"), so the toolbar and the menu under it stay put while the
     time is dragged. */
  .time-button {
    display: inline-flex;
    justify-content: space-between;
    gap: 6px;
    min-width: 188px;
    white-space: nowrap;
    font-variant-numeric: tabular-nums;
  }
  .time-menu {
    width: 280px;
  }

  .time-menu .stack {
    display: grid;
    gap: 4px;
    white-space: normal;
    cursor: default;
  }
  .time-menu input[type='range'] {
    width: 100%;
  }
  .date-time {
    display: grid;
    grid-template-columns: minmax(0, 1fr) 112px;
    gap: 6px;
  }
  .date-time input {
    width: 100%;
    min-width: 0;
  }
  .quick {
    display: flex;
    gap: 4px;
    flex-wrap: wrap;
  }
  .quick button {
    flex: 1;
    padding: 3px 4px;
    white-space: nowrap;
  }
  .plan-note {
    margin: 0;
    padding: 5px 7px;
    border: 1px solid var(--warn);
    color: var(--text);
    background: color-mix(in srgb, var(--warn) 16%, transparent);
  }
  section {
    display: flex;
    flex-direction: column;
    gap: 8px;
    min-height: 0;
  }
  .overlay {
    position: absolute;
    inset: 8px;
    display: grid;
    grid-template-columns: auto minmax(0, 1fr) auto;
    grid-template-rows: auto minmax(0, 1fr);
    grid-template-areas:
      'toolbar toolbar toolbar'
      'left . right';
    gap: 8px;
    pointer-events: none; /* the chart underneath still drags and clicks between the panels */
  }
  .side {
    display: flex;
    min-height: 0;
  }
  .side.left {
    grid-area: left;
  }
  .side.right {
    grid-area: right;
    align-items: flex-start; /* only as tall as its controls */
  }
  .side.right .controls {
    max-height: 100%;
  }
  /* A fixed-size altitude chart, centred along the bottom of the sky chart whatever panels are open. */
  .bottom {
    position: absolute;
    left: 50%;
    bottom: 0;
    transform: translateX(-50%);
    width: min(440px, 100%);
  }
  /* Over the chart there's no plain background to paint a cut corner in, so these are clipped instead (they open no
     dialogs that could be cut off). */
  .floating {
    pointer-events: auto;
    background: color-mix(in srgb, var(--panel) 92%, transparent);
    backdrop-filter: blur(4px);
    border: 1px solid var(--panel-border);
    border-radius: var(--radius);
    clip-path: polygon(0 0, calc(100% - var(--cut)) 0, 100% var(--cut), 100% 100%, 0 100%);
    padding: 8px 10px;
    box-shadow: 0 6px 18px rgb(0 0 0 / 0.35);
    min-height: 0;
  }
  .floating {
    position: relative;
  }
  /* Moved or resized: placed over the chart where it was put. */
  .floating.free {
    position: absolute;
    max-height: none !important;
  }
  .floating.front {
    z-index: 2;
  }
  .bottom.free {
    display: contents;
  }
  .altitude.free {
    display: flex;
    flex-direction: column;
  }
  .altitude {
    cursor: move;
    touch-action: none;
  }
  .floating-head {
    cursor: move;
    touch-action: none;
    user-select: none;
    display: flex;
    align-items: center;
    justify-content: space-between;
    font-size: var(--fs-body);
  }
  .collapse {
    background: none;
    border: none;
    color: var(--muted);
    padding: 0 4px;
    cursor: pointer;
  }
  .picker {
    width: min(320px, 42vw);
    overflow: hidden;
  }
  .altitude {
    position: relative;
    padding: 4px 6px;
  }
  .altitude .collapse {
    position: absolute;
    top: 4px;
    right: 4px;
    z-index: 1;
  }
  .grip {
    position: absolute;
    right: 0;
    bottom: 0;
    width: 18px;
    height: 18px;
    cursor: nwse-resize;
    touch-action: none;
    background: linear-gradient(135deg, transparent 50%, var(--muted) 50%, var(--muted) 58%, transparent 58%, transparent 70%,
        var(--muted) 70%, var(--muted) 78%, transparent 78%);
    opacity: 0.6;
  }
  .grip:hover {
    opacity: 1;
  }
  /* In a panel that scrolls: kept in its bottom corner as it scrolls. */
  .grip.sticky {
    position: sticky;
    bottom: -8px;
    align-self: flex-end;
    flex-shrink: 0;
    margin: auto -10px -8px 0; /* at the bottom, however tall the panel is made */
  }
  .reset-boxes {
    font-size: var(--fs-label);
  }
  .panel-toggle.on {
    color: var(--accent);
    border-color: var(--accent);
  }
  .search {
    width: 100%;
  }
  .list {
    display: flex;
    flex-direction: column;
    gap: 2px;
    overflow-y: auto;
    min-height: 0;
    flex: 1;
  }
  .item {
    display: flex;
    flex-direction: column;
    align-items: flex-start;
    text-align: left;
    background: none;
    border: 1px solid transparent;
    color: var(--text);
    padding: 5px 8px;
    border-radius: var(--radius);
  }
  .item:hover {
    background: var(--input);
  }
  .item.selected {
    border-color: var(--accent);
  }
  .name {
    font-size: var(--fs-body);
  }
  .common {
    margin-left: 6px;
    font-weight: 400;
  }
  .meta {
    font-size: var(--fs-small);
  }
  .tonight-head {
    display: flex;
    gap: 8px;
    align-items: baseline;
    flex-wrap: wrap;
  }
  .filters {
    display: flex;
    flex-wrap: wrap;
    gap: 6px 10px;
    font-size: var(--fs-label);
    align-items: center;
  }
  .filters input {
    width: 4.5em;
  }
  .chips {
    display: flex;
    gap: 4px;
    flex-wrap: wrap;
    width: 100%;
  }
  .chip {
    background: none;
    border: 1px solid var(--panel-border);
    color: var(--muted);
    padding: 2px 10px;
    border-radius: 999px;
    font-size: var(--fs-label);
  }
  .chip.on {
    border-color: var(--accent);
    color: var(--accent);
  }
  .title {
    display: flex;
    gap: 10px;
    align-items: baseline;
    flex-wrap: wrap;
    /* Room for the planning bar's button, always: see above. */
    min-height: 32px;
    align-content: center;
    box-sizing: border-box;
    border: 1px solid transparent;
    padding: 0 4px 0 0;
  }
  .canvas {
    position: relative;
    min-width: 0;
    min-height: 0;
  }
  .controls {
    width: min(260px, 42vw);
    overflow-y: auto;
  }
  .toolbar {
    grid-area: toolbar;
    display: flex;
    flex-wrap: wrap;
    gap: 5px;
    align-items: center;
    pointer-events: none;
  }
  /* Clicks pass through the gaps to the chart, but not through the controls (including other components' ones). */
  .toolbar > :global(*) {
    pointer-events: auto;
  }
  .toolbar button,
  .toolbar select {
    padding: 3px 9px;
    font-size: var(--fs-label);
    background: rgb(22 22 22 / 0.85);
  }
  /* Sized for the chosen sky, not the longest choice, so the toolbar fits on one line on a tablet. */
  .survey {
    max-width: 140px;
    text-overflow: ellipsis;
  }
  .panel-buttons {
    display: flex;
    gap: 6px;
  }
  /* Horizon / Equatorial as a switch: a recessed track with a thumb that slides to the chosen side. */
  .switch {
    position: relative;
    display: grid;
    grid-template-columns: 1fr 1fr;
    padding: 2px;
    border-radius: 999px;
    background: rgb(0 0 0 / 0.45);
    box-shadow:
      inset 0 1px 3px rgb(0 0 0 / 0.6),
      inset 0 0 0 1px rgb(255 255 255 / 0.05);
  }
  .switch::before {
    content: '';
    position: absolute;
    top: 2px;
    bottom: 2px;
    left: 2px;
    width: calc(50% - 2px);
    border-radius: 999px;
    background: var(--accent);
    box-shadow: 0 1px 2px rgb(0 0 0 / 0.5);
    transition: transform 0.18s ease;
  }
  .switch.right::before {
    transform: translateX(100%);
  }
  .switch button {
    position: relative;
    background: transparent;
    border: 0;
    border-radius: 999px;
    padding: 4px 12px;
    color: var(--muted);
    transition: color 0.18s;
  }
  .switch button.on {
    color: var(--accent-text);
  }
  .switch button:not(.on):not(:disabled):hover {
    color: var(--text);
  }
  .layers {
    position: relative;
  }
  .layers-menu {
    position: absolute;
    top: calc(100% + 4px);
    left: 0;
    z-index: 20;
    display: grid;
    gap: 6px;
    padding: 8px 10px;
    min-width: 160px;
    font-size: var(--fs-body);
    box-shadow: 0 8px 24px rgb(0 0 0 / 0.45);
  }
  .layers-menu hr {
    width: 100%;
    border: none;
    border-top: 1px solid var(--panel-border);
    margin: 2px 0;
  }
  .layers-menu label {
    display: flex;
    align-items: center;
    gap: 6px;
    white-space: nowrap;
    cursor: pointer;
  }
  .follow {
    display: flex;
    gap: 5px;
    align-items: center;
    font-size: var(--fs-label);
    background: rgb(22 22 22 / 0.85);
    padding: 3px 8px;
    border-radius: var(--radius);
  }
  /* Phones: one panel at a time is about all that fits; they cover the chart until collapsed. */
  @media (max-width: 700px) {
    .picker,
    .controls {
      width: min(300px, calc(100vw - 48px));
    }
  }
  .controls {
    display: flex;
    flex-direction: column;
    gap: 8px;
    font-size: var(--fs-body);
  }
  .controls label {
    display: flex;
    flex-direction: column;
    gap: 3px;
  }
  .controls label.check {
    flex-direction: row;
    align-items: center;
    gap: 6px;
  }
  .inline {
    display: flex;
    align-items: center;
    gap: 6px;
    flex-wrap: wrap;
  }
  .inline input[type='number'] {
    width: 4.5em;
  }
  .inline input[type='range'] {
    flex: 1;
    min-width: 120px;
  }
  .solve {
    display: flex;
    flex-direction: column;
    gap: 3px;
    border-left: 3px solid var(--ok);
    padding-left: 8px;
  }
  .actions {
    display: flex;
    gap: 6px;
    flex-wrap: wrap;
  }
  .row {
    display: flex;
    gap: 6px;
  }
  .small {
    font-size: var(--fs-label);
  }
  .bad {
    color: var(--danger);
  }
</style>
