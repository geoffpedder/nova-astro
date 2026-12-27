import type { Sequence, SequenceRow, SequenceTarget, SequenceTargetPlan } from './types'

// Templates: a plan's shared settings and one target's frames, with the target left open (src/Nova.Server/Services/
// TemplateFile.cs). What using one does is the same wherever it's picked, so it's all here.

export const openTarget = (): SequenceTarget => ({ name: '', ra: '', dec: '' })

/** Nothing planned yet: one target, without a name or coordinates. */
export function isEmptyPlan(plan: Sequence): boolean {
  const list = plan.targets ?? []
  return list.length <= 1 && !list[0]?.target?.name && !list[0]?.target?.ra && !list[0]?.target?.dec
}

/** A template's part of a target: its frames, how they're taken and how high the target must be. */
export function framesFrom(template: Sequence): Pick<SequenceTargetPlan, 'rows' | 'order' | 'minAltitude' | 'liveStack'> {
  const from = template.targets?.[0]
  return {
    rows: (from?.rows ?? []).map((r) => ({ ...r })),
    order: from?.order ?? 'ByRow',
    minAltitude: from?.minAltitude ?? null,
    liveStack: from?.liveStack ?? false,
  }
}

/**
 * The plan with targets added from a template. An empty plan takes the template's settings too; one with targets keeps
 * its own, so adding a target doesn't change the rest of the night.
 */
export function addFromTemplate(plan: Sequence, template: Sequence, targets: SequenceTarget[]): Sequence {
  const added = targets.map((target): SequenceTargetPlan => ({ target, startAfter: null, stopAt: null, ...framesFrom(template) }))
  if (!isEmptyPlan(plan)) return { ...plan, targets: [...(plan.targets ?? []), ...added] }
  const { start, dither, autofocus, end, meridianFlip, flats, weather } = structuredClone(template)
  return { ...plan, start, dither, autofocus, end, meridianFlip, flats, weather, targets: added }
}

/** What's in a plan, in a line: "M 31, M 33: 60 frames, 5 h 00 min". */
export function describePlan(plan: Sequence): string {
  // Older plans have their one target at the top.
  const targets = plan.targets?.length ? plan.targets : [{ target: plan.target, rows: plan.rows }]
  const names = targets.map((t) => t.target?.name).filter(Boolean).join(', ') || 'Wherever the scope points'
  return `${names}: ${describeRows(targets.flatMap((t) => t.rows ?? []))}`
}

/** What's in a template: its filters, frames and time. */
export function describeTemplate(template: Sequence): string {
  const rows = template.targets?.[0]?.rows ?? []
  const filters = [...new Set(rows.filter((r) => r.enabled && r.filter).map((r) => r.filter))].join(', ')
  return (filters ? `${filters}: ` : '') + describeRows(rows)
}

function describeRows(all: SequenceRow[]): string {
  const rows = all.filter((r) => r.enabled)
  const frames = rows.reduce((n, r) => n + (r.count || 0), 0)
  const minutes = Math.round(rows.reduce((n, r) => n + (r.count || 0) * (r.exposureSeconds || 0), 0) / 60)
  const time = minutes >= 60 ? `${Math.floor(minutes / 60)} h ${String(minutes % 60).padStart(2, '0')} min` : `${minutes} min`
  return `${frames} ${frames === 1 ? 'frame' : 'frames'}, ${time}`
}

/** What to say when rows from elsewhere use filters that aren't in the wheel; null when they all are. */
export function missingFiltersNote(rows: SequenceRow[], filters: string[]): string | null {
  const wanted = [...new Set(rows.map((r) => r.filter).filter((f) => f != null))]
  const missing = wanted.filter((f) => !filters.includes(f))
  if (!missing.length) return null
  return filters.length
    ? `Not in your filter wheel: ${missing.join(', ')}. Pick another for those rows.`
    : `No filter wheel here, so its filters were left out: ${missing.join(', ')}.`
}

/** A name not used yet: "LRGB", or "LRGB (2)" when there's one already. */
export function freeName(name: string, used: string[]): string {
  const taken = new Set(used.map((n) => n.toLowerCase()))
  if (!taken.has(name.toLowerCase())) return name
  let n = 2
  while (taken.has(`${name} (${n})`.toLowerCase())) n++
  return `${name} (${n})`
}
