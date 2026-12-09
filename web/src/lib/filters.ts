// Which filter wheel and focuser to show and set up, also with them away: the chosen one when it's here, else the
// chosen one as NOVA remembers it, else the one NOVA knows.
import { nova } from './state.svelte'
import type { FilterWheelNames, FocusOffsetsInfo } from './types'

const None = '(none)'

/** The filter wheel in use (or to be): its names by slot, as NOVA keeps them. Null for none. */
export function currentWheel(): FilterWheelNames | null {
  const status = nova.status
  if (!status) return null
  const known = status.filterNames ?? []
  const live = status.filterWheel
  if (live) return known.find((w) => w.wheel === live.name) ?? { wheel: live.name, present: true, connected: live.connected, names: live.names }
  const chosen = status.selection?.filterWheel
  if (chosen === None) return null
  if (chosen) return known.find((w) => w.wheel === chosen) ?? null
  return known.find((w) => w.present) ?? known[0] ?? null
}

/** The focuser whose filter offsets to show with it away, and its saved offsets. Null when there's none to go by. */
export function awayFocuser(): { focuser: string; offsets: FocusOffsetsInfo | null } | null {
  const status = nova.status
  if (!status) return null
  const known = status.focusOffsets ?? []
  const chosen = status.selection?.focuser
  if (chosen === None) return null
  const name = chosen ?? known[0]?.focuser
  if (!name) return null
  return { focuser: name, offsets: known.find((f) => f.focuser === name)?.offsets ?? null }
}
