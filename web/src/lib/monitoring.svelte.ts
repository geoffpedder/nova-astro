// What the Monitoring tab shows: the session's readings, frames and events since NOVA started, loaded once and then
// topped up with what's new; which part of it is on the charts; the moment picked in it, if any; and the items added.

import { api } from './api'
import { eqToHor, eqVec, lstDegrees, vecToAltAz } from './skyview'
import { act, nova } from './state.svelte'
import type { HistoryEvent, HistoryFrame, HistoryPart, HistorySequence, ImageInfo, MonitoringItem, StatusSnapshot, SystemStats } from './types'

/** NOVA takes a reading this often; a hole longer than MaxGap is a gap, and no line is drawn across it. */
const Every = 10_000
export const MaxGap = 2.5 * Every
const Hour = 3600_000

/** NOVA keeps two days; a page left open that long starts afresh now and then, rather than keep ever more. */
const Longest = 50 * Hour

/** The most items the tab takes. */
export const MostItems = 40

/** What the charts show: the whole session, its last hour, or a sequence (by its id). */
type Span = 'all' | 'hour' | number

/** Everything the tiles show of a moment, now or in the past: the same names as the server's readings. */
export interface Reading {
  v: Record<string, number | null | undefined>
  w: Record<string, string | null | undefined>
  /** The latest frame then: when it was finished and what it measured. */
  frame: { at: number; hfr?: number | null; stars: number; seconds: number; filter?: string | null } | null
  sequence: { name: string; state: string; done: number; total: number; target?: string | null; step?: string | null; eta?: string | null } | null
}

/** A frame is measured once its exposure is over: where it is on the charts. */
export const frameAt = (f: HistoryFrame) => f.t + f.seconds * 1000

/** The last index whose time isn't after `t` (-1 when all are), in times that are in order. */
export function indexAt(times: number[], t: number): number {
  let low = 0
  let high = times.length
  while (low < high) {
    const mid = (low + high) >> 1
    if (times[mid] <= t) low = mid + 1
    else high = mid
  }
  return low - 1
}

export class SessionHistory {
  readonly times: number[]
  readonly values: Record<string, (number | null)[]>
  readonly words: Record<string, (string | null)[]>
  readonly frames: HistoryFrame[]
  readonly frameTimes: number[]
  readonly events: HistoryEvent[]
  readonly sequences: HistorySequence[]
  readonly cursor: string

  constructor(part: HistoryPart) {
    this.times = part.times
    this.values = part.values
    this.words = part.words
    this.frames = [...part.frames].sort((a, b) => frameAt(a) - frameAt(b))
    this.frameTimes = this.frames.map(frameAt)
    this.events = part.events
    this.sequences = part.sequences
    this.cursor = part.cursor
  }

  /** This with what's new added to the end. */
  with(part: HistoryPart): SessionHistory {
    const before = this.times.length
    const join = <T>(old: Record<string, (T | null)[]>, more: Record<string, (T | null)[]>) => {
      const all: Record<string, (T | null)[]> = {}
      for (const name of new Set([...Object.keys(old), ...Object.keys(more)]))
        all[name] = [...(old[name] ?? Array<null>(before).fill(null)), ...(more[name] ?? Array<null>(part.times.length).fill(null))]
      return all
    }
    const changed = new Map(part.sequences.map((s) => [s.id, s]))
    return new SessionHistory({
      ...part,
      times: [...this.times, ...part.times],
      values: join(this.values, part.values),
      words: join(this.words, part.words),
      frames: [...this.frames, ...part.frames],
      events: [...this.events, ...part.events],
      sequences: [...this.sequences.filter((s) => !changed.has(s.id)), ...part.sequences].sort((a, b) => a.id - b.id),
    })
  }

  /** The first and last moment there's anything of; null with nothing in it. */
  get bounds(): [number, number] | null {
    const starts = [this.times[0], this.frames[0]?.t, this.events[0]?.t].filter((t) => t != null)
    const ends = [this.times.at(-1), this.frameTimes.at(-1), this.events.at(-1)?.t].filter((t) => t != null)
    return starts.length ? [Math.min(...starts), Math.max(...ends)] : null
  }

  /** The reading nearest a moment, or -1 when NOVA wasn't taking any then: never one from another time. */
  sampleAt(t: number): number {
    const before = indexAt(this.times, t)
    const nearest = before + 1 < this.times.length && (before < 0 || this.times[before + 1] - t < t - this.times[before]) ? before + 1 : before
    return nearest >= 0 && Math.abs(this.times[nearest] - t) <= 0.75 * Every ? nearest : -1
  }

  /** The latest frame there was at a moment. */
  frameBefore(t: number): HistoryFrame | null {
    return this.frames[indexAt(this.frameTimes, t)] ?? null
  }

  sequenceAt(t: number): HistorySequence | null {
    return this.sequences.filter((s) => s.id <= t && (s.end == null || t <= s.end)).at(-1) ?? null
  }

  /** How things stood at a moment. */
  readingAt(t: number): Reading {
    const i = this.sampleAt(t)
    const v: Reading['v'] = {}
    const w: Reading['w'] = {}
    if (i >= 0) {
      for (const name in this.values) v[name] = this.values[name][i]
      for (const name in this.words) w[name] = this.words[name][i]
    }
    const frame = this.frameBefore(t)
    const sequence = this.sequenceAt(t)
    return {
      v,
      w,
      frame: frame && { ...frame, at: frameAt(frame) },
      // The frames done by then, rather than by the sequence's end: from the reading, so not known in a gap.
      sequence: sequence && v.framesTotal != null
        ? { name: sequence.name, state: w.sequence ?? 'Running', done: v.framesDone ?? 0, total: v.framesTotal, target: w.target, step: w.step }
        : null,
    }
  }
}

/** How things stand now, from the status NOVA sends every second (and the mini PC's own readings). */
export function liveReading(status: StatusSnapshot | null, image: ImageInfo | null, system: SystemStats | null): Reading {
  const v: Reading['v'] = {}
  const w: Reading['w'] = {}
  const reading: Reading = { v, w, frame: null, sequence: null }
  if (system) {
    const disk = system.disks.at(-1)
    v.cpu = system.cpuPercent
    v.cpuTemp = system.cpuTemperature
    v.memory = system.memoryUsedBytes != null && system.memoryTotalBytes ? (100 * system.memoryUsedBytes) / system.memoryTotalBytes : null
    v.diskFree = disk ? disk.freeBytes / 1e9 : null
  }
  if (!status) return reading
  const { guider, camera, focuser, filterWheel, mount, weather, site } = status
  if (guider.connected) {
    w.guider = guider.state
    if (guider.state === 'Guiding' && guider.stats.samples > 0) {
      const px = guider.stats.units === 'arcsec' ? '' : 'Px'
      v['rmsLong' + px] = guider.stats.rmsTotal
      v['rmsLongRa' + px] = guider.stats.rmsRa
      v['rmsLongDec' + px] = guider.stats.rmsDec
    }
  }
  if (camera?.connected) {
    const cooler = camera.controls?.cooler
    v.sensor = cooler?.temperature
    v.sensorTarget = cooler?.on ? cooler.targetTemperature : null
    v.coolerPower = cooler?.on ? cooler.powerPercent : null
  }
  if (focuser?.connected) {
    v.focuser = focuser.position
    v.focuserTemp = focuser.temperature
  }
  if (filterWheel?.connected) w.filter = filterWheel.names[filterWheel.position - 1]
  if (mount?.connected) {
    w.mount = mount.state
    w.pier = mount.sideOfPier
    const at = site.mountLocation ?? site.sites.find((s) => s.name === site.active)
    if (at) v.altitude = vecToAltAz(eqToHor(eqVec(mount.raHours, mount.decDegrees), lstDegrees(new Date(site.serverUtc), at.longitude), at.latitude)).alt
  }
  if (weather?.connected) {
    w.safety = weather.safety
    for (const r of weather.readings) v['w:' + r.label] = r.value
  }
  if (status.rotator?.connected) v.rotator = status.rotator.angle
  if (status.roof?.connected) w.roof = status.roof.state
  for (const [id, value] of Object.entries(status.monitoring?.values ?? {})) {
    v['i:' + id] = value.number
    w['i:' + id] = value.text
  }
  const s = status.sequencer.status
  if (s) reading.sequence = { name: s.sequenceName, state: s.state, done: s.framesDone, total: s.framesTotal, target: s.target, step: s.step, eta: s.etaUtc }
  if (image && !image.openedFile)
    reading.frame = { at: new Date(image.capturedUtc).getTime() + image.durationSeconds * 1000, hfr: image.stars.medianHfr, stars: image.stars.count, seconds: image.durationSeconds }
  return reading
}

class Monitoring {
  history = $state.raw<SessionHistory | null>(null)
  error = $state<string | null>(null)
  span = $state<Span>('all')
  /** The moment picked in the history: the tiles show it instead of now. */
  selected = $state<number | null>(null)
  /** Under the pointer. */
  hover = $state<number | null>(null)
  /** The items as just changed here, until NOVA's status says the same. */
  private changed = $state.raw<MonitoringItem[] | null>(null)
  private saving: Promise<unknown> = Promise.resolve()
  private asking = false

  /** What's been added, in order: the same on every browser. */
  readonly items = $derived<MonitoringItem[]>(this.changed ?? nova.status?.monitoring?.items ?? [])

  /** The sequence the Sequence button shows: the one zoomed to, else the one running or the last. */
  readonly sequence = $derived(this.history?.sequences.find((s) => s.id === this.span) ?? this.history?.sequences.at(-1) ?? null)

  /** From when to when the charts go. */
  readonly range = $derived.by<[number, number] | null>(() => {
    const history = this.history
    const bounds = history?.bounds
    if (!history || !bounds) return null
    let [from, to] = bounds
    const zoomed = history.sequences.find((s) => s.id === this.span)
    if (zoomed) {
      from = Math.max(from, zoomed.id)
      to = zoomed.end ?? to
    } else if (this.span === 'hour') from = Math.max(from, to - Hour)
    // At least five minutes, so the first readings aren't stretched across the page.
    const short = 5 * 60_000 - (to - from)
    return short > 0 ? [from, to + short] : [from, to]
  })

  /** Picks a moment for the tiles to show; to the right of the newest reading, that one. */
  pick(t: number) {
    this.selected = Math.min(t, this.history?.bounds?.[1] ?? t)
  }

  zoom(span: Span) {
    this.span = this.span === span ? 'all' : span
  }

  /** Loads the history, or what's new of it. */
  async refresh(): Promise<void> {
    if (this.asking) return
    this.asking = true
    try {
      const have = this.history
      const times = have?.times ?? []
      const part = await api.monitoringHistory(times.length && times[times.length - 1] - times[0] > Longest ? undefined : have?.cursor)
      if (part.whole || !have) {
        this.history = new SessionHistory(part)
        // NOVA started again: the moment picked, or the sequence zoomed to, may have gone with the last session.
        const bounds = this.history.bounds
        if (this.selected != null && !(bounds && this.selected >= bounds[0] && this.selected <= bounds[1])) this.selected = null
        if (typeof this.span === 'number' && !this.history.sequences.some((s) => s.id === this.span)) this.span = 'all'
      } else if (part.cursor !== have.cursor) this.history = have.with(part)
      this.error = null
    } catch (e) {
      this.error = e instanceof Error ? e.message : String(e)
    } finally {
      this.asking = false
    }
  }

  // ---------- The items ----------
  add(item: MonitoringItem) {
    if (this.items.length < MostItems && !this.items.some((i) => i.id === item.id)) this.save([...this.items, item])
  }

  remove(id: string) {
    this.save(this.items.filter((i) => i.id !== id))
  }

  setChart(id: string, chart: boolean) {
    this.save(this.items.map((i) => (i.id === id ? { ...i, chart } : i)))
  }

  /** Moves an item a place towards the start (-1) or the end (1). */
  move(id: string, way: -1 | 1) {
    const items = [...this.items]
    const from = items.findIndex((i) => i.id === id)
    if (from < 0 || !items[from + way]) return
    items.splice(from + way, 0, ...items.splice(from, 1))
    this.save(items)
  }

  private save(items: MonitoringItem[]) {
    this.changed = items
    // One after another, so that quick clicks can't arrive the wrong way round.
    this.saving = this.saving.then(async () => {
      if (this.changed !== items) return // changed again since: that one has it all
      const saved = await act(() => api.setMonitoringItems(items))
      const settle = () => {
        if (this.changed === items) this.changed = null
      }
      // The next status has them; until it comes, one that was on its way already would show the old ones again.
      if (saved) setTimeout(settle, 1500)
      else settle()
    })
  }
}

export const monitoring = new Monitoring()
