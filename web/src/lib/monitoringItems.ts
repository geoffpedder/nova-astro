// What can be added to the Monitoring tab: NOVA's own readings, ready made, and the values a device's driver reports.
// Each gives a tile, and most that are numbers can have a chart.

import type { ChartSpec } from '../components/TimeChart.svelte'
import { clockHM } from './clock'
import { mainView } from './inbox.svelte'
import type { Reading, SessionHistory } from './monitoring.svelte'
import { showPlace } from './reveal.svelte'
import { nick, nova } from './state.svelte'
import type { DeviceProperty, MonitoringItem } from './types'

interface Tile {
  value: string
  unit?: string
  lines?: string[]
  look?: 'ok' | 'warn' | 'danger'
}

/** An item as the page shows it. */
export interface Shown {
  id: string
  title: string
  /** Whose it is, under the value; null for NOVA's own, which say so themselves. */
  device: string | null
  /** Its device is among the equipment. */
  here: boolean
  /** Where its title leads. */
  open: () => void
  tile: (r: Reading) => Tile
  /** Empty for text: it can't have a chart. */
  charts: ChartSpec[]
}

const num = (v: number | null | undefined, decimals = 0) => (v == null ? '–' : v.toFixed(decimals))
const withUnit = (v: number | null | undefined, decimals: number, unit: string): Tile => ({ value: num(v, decimals), unit: v == null ? '' : unit })
const text = (w: string | null | undefined): Tile => ({ value: w || '–' })
const view = (name: typeof mainView.view) => () => {
  mainView.view = name
}

/** A name with its unit in brackets, as drivers write them: "Temperature (C)". */
function nameAndUnit(label: string): { title: string; unit: string } {
  const [, title, unit] = label.match(/^(.*?)\s*\(([^()]{1,8})\)\s*$/) ?? []
  if (!title) return { title: label.trim(), unit: '' }
  if (unit.includes(':')) return { title, unit: '' } // "RA (hh:mm:ss)" says how it's written, not what it's in
  return { title, unit: unit === 'C' ? '°C' : unit === 'F' ? '°F' : unit }
}

function openGuider() {
  const guider = nova.status?.guider
  if (guider?.backend === 'nova') mainView.view = 'guiding'
  else if (guider?.screenPort) mainView.view = 'phd2'
  else showPlace('guider')
}

const guideChart = (px: string): ChartSpec => ({
  id: 'rms' + px,
  title: 'Guiding error',
  unit: px ? 'px RMS' : '″ RMS',
  decimals: 2,
  lines: [
    { key: 'rms' + px, label: 'Total', color: 3 },
    { key: 'rmsRa' + px, label: 'RA', color: 1 },
    { key: 'rmsDec' + px, label: 'Dec', color: 2 },
  ],
  marks: [
    { kind: 'dither', label: 'Dither' },
    { kind: 'lost', label: 'Star lost' },
  ],
  zero: true,
  least: px ? 0.4 : 0.6,
})

/** A chart of one reading. */
const chartOf = (key: string, title: string, unit: string, decimals: number, more: Partial<ChartSpec> = {}): ChartSpec => ({
  id: key.replace(/\W+/g, '-'),
  title,
  unit,
  decimals,
  lines: [{ key, label: title, color: 1 }],
  ...more,
})

/** The kinds of device NOVA has readings of its own from: the one in use of each. */
type Role = 'camera' | 'focuser' | 'filterWheel' | 'mount' | 'rotator' | 'roof' | 'weather'
const roles: Role[] = ['camera', 'focuser', 'filterWheel', 'mount', 'rotator', 'roof', 'weather']
const panels: Record<Role, string> = {
  camera: 'camera', focuser: 'focuser', filterWheel: 'filterwheel', mount: 'mount', rotator: 'rotator', roof: 'observatory', weather: 'observatory',
}

interface Ready {
  /** The device it's of; null for NOVA itself. */
  role: Role | null
  title: string
  open?: () => void
  tile: (r: Reading) => Tile
  charts?: ChartSpec[]
}

const ready: Record<string, Ready> = {
  sequence: {
    role: null,
    title: 'Sequence',
    open: view('sequence'),
    tile: ({ sequence: s }) =>
      s
        ? {
            value: `${s.done}/${s.total}`,
            unit: 'frames',
            lines: [[s.name, s.target].filter(Boolean).join(', '), s.state === 'Running' ? (s.eta ? `Done about ${clockHM(s.eta)}` : (s.step ?? 'Running')) : s.state],
            look: s.state === 'Failed' ? 'danger' : s.state === 'Paused' || s.state === 'Aborted' ? 'warn' : undefined,
          }
        : { value: '–', lines: ['No sequence'] },
  },
  image: {
    role: null,
    title: 'Last image',
    open: view('image'),
    tile: ({ frame }) => ({
      ...withUnit(frame?.hfr, 2, 'px HFR'),
      lines: frame ? [`${frame.stars} stars${frame.filter ? `, ${frame.filter}` : ''}`, `${frame.seconds} s, at ${clockHM(frame.at)}`] : ['No image'],
    }),
  },
  guiding: {
    role: null,
    title: 'Guiding',
    open: openGuider,
    tile: ({ v, w }) => {
      const px = v.rmsLong == null && v.rmsLongPx != null ? 'Px' : ''
      return {
        ...withUnit(v['rmsLong' + px], 2, px ? 'px RMS' : '″ RMS'),
        lines: [
          v['rmsLongRa' + px] == null ? '' : `RA ${num(v['rmsLongRa' + px], 2)}, Dec ${num(v['rmsLongDec' + px], 2)}`,
          w.guider === 'LostLock' ? 'Star lost' : (w.guider ?? 'Not connected'),
        ],
        look: w.guider === 'LostLock' ? 'danger' : undefined,
      }
    },
    charts: [guideChart(''), guideChart('Px')],
  },
  minipc: {
    role: null,
    title: 'Mini PC',
    open: view('minipc'),
    tile: ({ v }) => ({
      ...withUnit(v.cpu, 0, '% CPU'),
      lines: [
        [v.cpuTemp != null ? `${num(v.cpuTemp)} °C` : '', v.memory != null ? `memory ${num(v.memory)}%` : ''].filter(Boolean).join(', '),
        v.diskFree != null ? `${num(v.diskFree)} GB free` : '',
      ],
      look: v.diskFree != null && v.diskFree < 5 ? 'warn' : undefined,
    }),
    charts: [
      {
        id: 'load',
        title: 'Mini PC load',
        unit: '%',
        decimals: 0,
        lines: [
          { key: 'cpu', label: 'CPU', color: 1 },
          { key: 'memory', label: 'Memory', color: 2 },
        ],
        scale: [0, 100],
      },
      chartOf('cpuTemp', 'CPU temperature', '°C', 0, { least: 10 }),
      chartOf('diskFree', 'Free disk space', 'GB', 0, { zero: true }),
    ],
  },
  sensor: {
    role: 'camera',
    title: 'Sensor temperature',
    tile: ({ v }) => withUnit(v.sensor, 1, '°C'),
    charts: [
      {
        id: 'sensor',
        title: 'Sensor temperature',
        unit: '°C',
        decimals: 1,
        lines: [
          { key: 'sensor', label: 'Sensor', color: 1 },
          { key: 'sensorTarget', label: 'Cooling to', color: 2 },
        ],
        least: 4,
      },
    ],
  },
  sensorTarget: { role: 'camera', title: 'Cooling to', tile: ({ v }) => withUnit(v.sensorTarget, 0, '°C'), charts: [chartOf('sensorTarget', 'Cooling to', '°C', 0, { least: 4 })] },
  coolerPower: { role: 'camera', title: 'Cooler power', tile: ({ v }) => withUnit(v.coolerPower, 0, '%'), charts: [chartOf('coolerPower', 'Cooler power', '%', 0, { scale: [0, 100] })] },
  focuser: {
    role: 'focuser',
    title: 'Focuser position',
    tile: ({ v }) => withUnit(v.focuser, 0, ''),
    charts: [chartOf('focuser', 'Focuser position', '', 0, { marks: [{ kind: 'autofocus', label: 'Autofocus' }], least: 100 })],
  },
  focuserTemp: { role: 'focuser', title: 'Focuser temperature', tile: ({ v }) => withUnit(v.focuserTemp, 1, '°C'), charts: [chartOf('focuserTemp', 'Focuser temperature', '°C', 1, { least: 4 })] },
  filter: { role: 'filterWheel', title: 'Filter', tile: ({ w }) => text(w.filter) },
  mount: {
    role: 'mount',
    title: 'Mount',
    tile: ({ w }) => ({ ...text(w.mount === 'Idle' ? 'Not tracking' : w.mount), look: w.mount === 'Error' ? 'danger' : undefined }),
  },
  altitude: { role: 'mount', title: 'Altitude', tile: ({ v }) => withUnit(v.altitude, 0, '°'), charts: [chartOf('altitude', 'Altitude', '°', 0, { scale: [0, 90], every: 30 })] },
  pier: { role: 'mount', title: 'Side of the pier', tile: ({ w }) => text(w.pier) },
  rotator: { role: 'rotator', title: 'Rotator angle', tile: ({ v }) => withUnit(v.rotator, 1, '°'), charts: [chartOf('rotator', 'Rotator angle', '°', 1, { least: 4 })] },
  roof: { role: 'roof', title: 'Roof', tile: ({ w }) => ({ ...text(w.roof), look: w.roof === 'Error' ? 'danger' : undefined }) },
  safety: {
    role: 'weather',
    title: 'Weather',
    tile: ({ w }) => ({ ...text(w.safety), look: w.safety === 'Unsafe' ? 'danger' : w.safety === 'Warning' ? 'warn' : w.safety === 'Safe' ? 'ok' : undefined }),
  },
}

/** A weather station's readings are its own: "w:" and what it calls them. */
function readyFor(id: string): Ready | null {
  if (Object.hasOwn(ready, id)) return ready[id]
  if (!id.startsWith('w:')) return null
  const { title, unit } = nameAndUnit(id.slice(2))
  return { role: 'weather', title, tile: ({ v }) => withUnit(v[id], 1, unit), charts: [chartOf(id, title, unit, 1, { least: 2 })] }
}

const reading = (id: string): MonitoringItem => ({ id, reading: id, chart: false })

/** Decimals enough to show a number as its driver does. */
const decimalsOf = (shown: string) => Math.min(4, shown.match(/^[+-]?\d*\.(\d+)$/)?.[1].length ?? 0)

/** The driver's values are recorded under names of their own. */
const keyOf = (item: MonitoringItem) => 'i:' + item.id

/** An item as the page shows it: its tile, and what charts it can have. */
export function show(item: MonitoringItem, history: SessionHistory | null): Shown {
  const status = nova.status
  if (item.reading) {
    const r = readyFor(item.reading)
    const device = r?.role ? (status?.[r.role]?.name ?? null) : null
    return {
      id: item.id,
      title: r?.title ?? item.reading,
      device: r?.role ? nick(device) : null,
      here: r != null && (r.role == null || device != null),
      open: r?.open ?? (() => showPlace(r?.role ? panels[r.role] : 'camera')),
      tile: r?.tile ?? (() => text(null)),
      charts: r?.charts ?? [],
    }
  }
  const key = keyOf(item)
  const { title, unit } = nameAndUnit(item.label || item.element || item.property || '')
  const now = status?.monitoring?.values[item.id]
  const recorded = history?.values[key]?.filter((v) => v != null).at(-1)
  const plain = now && Number.isFinite(Number(now.text)) ? now.text : recorded != null ? String(recorded) : ''
  const decimals = decimalsOf(plain)
  return {
    id: item.id,
    title,
    device: nick(item.device),
    // One that was here earlier in the session still has its history to show.
    here: (status?.devices.some((d) => d.name === item.device) ?? false) || history?.values[key] != null || history?.words[key] != null,
    open: () => {
      if (status?.hasDriverSettings) nova.settingsDevice = item.device ?? null
    },
    tile: ({ v, w }) => (w[key] && (v[key] == null || !Number.isFinite(Number(w[key]))) ? { value: w[key], unit } : withUnit(v[key], decimals, unit)),
    charts:
      now?.number != null || recorded != null
        ? [chartOf(key, title, unit, plain || !now ? decimals : 2, { id: 'driver' + key.replace(/\W+/g, '-') })]
        : [],
  }
}

// ---------- What there is to add ----------
export interface Choice {
  item: MonitoringItem
  name: string
  /** Its value now. */
  now: string
}
interface ChoiceGroup {
  name: string
  choices: Choice[]
}
export interface ChoiceDevice {
  /** The device's own name; null for NOVA. */
  device: string | null
  connected: boolean
  groups: ChoiceGroup[]
}

const shownNow = (t: Tile) => `${t.value}${t.unit ? `${/^[°″%]$/.test(t.unit) ? '' : ' '}${t.unit}` : ''}`

/** NOVA's readings, and each device with the ones NOVA has of it. The driver's values are added by driverChoices. */
export function readyChoices(now: Reading): ChoiceDevice[] {
  const status = nova.status
  const choice = (id: string): Choice => {
    const r = readyFor(id)!
    return { item: reading(id), name: r.title, now: shownNow(r.tile(now)) }
  }
  const list: ChoiceDevice[] = [
    { device: null, connected: true, groups: [{ name: '', choices: Object.keys(ready).filter((id) => ready[id].role == null).map(choice) }] },
  ]
  const byName = new Map<string, Choice[]>()
  for (const role of roles) {
    const device = status?.[role]
    if (!device) continue
    const choices = byName.get(device.name) ?? []
    choices.push(...Object.keys(ready).filter((id) => ready[id].role === role).map(choice))
    if (role === 'weather') choices.push(...(status?.weather?.readings ?? []).map((r) => choice('w:' + r.label)))
    byName.set(device.name, choices)
  }
  for (const d of status?.devices ?? []) if (!byName.has(d.name)) byName.set(d.name, [])
  for (const [name, choices] of byName)
    list.push({
      device: name,
      connected: status?.devices.find((d) => d.name === name)?.isConnected ?? false,
      groups: choices.length ? [{ name: 'From NOVA', choices }] : [],
    })
  // The simulator has no driver values, so nothing more to offer from one NOVA has no readings of.
  return status?.hasDriverSettings ? list : list.filter((d) => d.groups.length)
}

/** Every value a driver reports, by its own groups. */
export function driverChoices(device: string, properties: DeviceProperty[]): ChoiceGroup[] {
  const groups = new Map<string, Choice[]>()
  for (const p of properties) {
    if (p.kind === 'Blob' || p.permission === 'wo') continue
    const choices = groups.get(p.group) ?? []
    groups.set(p.group, choices)
    const of = p.label.trim() || p.name
    const add = (element: string | null, name: string, now: string) =>
      choices.push({
        item: { id: `${device}|${p.name}|${element ?? ''}`, device, property: p.name, element, label: name.slice(0, 200), chart: false },
        name,
        now: now.trim() || '–',
      })
    if (p.kind === 'Switch' && p.rule !== 'AnyOfMany' && p.elements.length > 1)
      add(null, of, p.elements.filter((e) => e.value === 'On').map((e) => e.label.trim() || e.name).join(', ') || 'None')
    else
      for (const e of p.elements) {
        const name = e.label.trim() || e.name
        add(e.name, name.toLowerCase().includes(nameAndUnit(of).title.toLowerCase()) ? name : `${of}: ${name}`, e.display)
      }
  }
  return [...groups].filter(([, choices]) => choices.length).map(([name, choices]) => ({ name: name || 'Driver', choices }))
}
