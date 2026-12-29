<script lang="ts">
  import { panelsDrawer } from '../lib/layout.svelte'
  import { showPlace } from '../lib/reveal.svelte'
  import { session } from '../lib/session.svelte'
  import { nova } from '../lib/state.svelte'
  import Icon from './Icon.svelte'
  import KindBadge from './KindBadge.svelte'
  import type { PanelKind } from './Panel.svelte'

  // The strip left of the page while the equipment panels are tucked away: an icon for each, marked when something
  // there wants a look, since its panel isn't in sight to say so.
  const status = $derived(nova.status)
  const items = $derived.by(() => {
    const list: { kind: PanelKind; label: string; device?: { name: string; connected: boolean; state?: string } | null; alert?: string }[] = [
      { kind: 'mount', label: 'Mount', device: status?.mount },
      { kind: 'camera', label: 'Camera', device: status?.camera },
    ]
    if (session.hasFilterWheel) list.push({ kind: 'filterwheel', label: 'Filter wheel', device: status?.filterWheel })
    if (session.hasFocuser) list.push({ kind: 'focuser', label: 'Focuser', device: status?.focuser })
    if (session.hasRotator) list.push({ kind: 'rotator', label: 'Rotator', device: status?.rotator })
    if (session.hasFlatPanel) list.push({ kind: 'flatpanel', label: 'Flat panel', device: status?.flatPanel })
    if (session.hasPowerBox) list.push({ kind: 'powerbox', label: 'Power box', device: status?.powerBox })
    if (session.hasObservatory) list.push({ kind: 'observatory', label: 'Observatory', device: status?.roof ?? status?.weather })
    if (session.showGuider)
      list.push({ kind: 'guider', label: 'Guider', alert: status?.guider.state === 'LostLock' ? 'the guide star is lost' : undefined })
    return list
  })

  // Devices seen connected since the equipment was: one that no longer is has dropped out.
  let seen = $state.raw<ReadonlySet<string>>(new Set())
  $effect(() => {
    if (!status?.equipmentConnected) {
      if (seen.size) seen = new Set()
      return
    }
    const fresh = items.flatMap((i) => (i.device?.connected && !seen.has(i.device.name) ? [i.device.name] : []))
    if (fresh.length) seen = new Set([...seen, ...fresh])
  })
  function alertOf(item: (typeof items)[number]): string | undefined {
    if (item.alert) return item.alert
    if (item.device?.state === 'Error') return 'it reports an error'
    if (item.device && !item.device.connected && seen.has(item.device.name)) return "it isn't connected any more"
  }

  function open(id: string) {
    panelsDrawer.show()
    showPlace(id)
  }
</script>

<!-- The icons are the keyboard's and a finger's way in; anywhere on the strip works too. -->
<!-- svelte-ignore a11y_no_static_element_interactions, a11y_click_events_have_key_events -->
<div class="rail" {@attach panelsDrawer.strip} onclick={() => panelsDrawer.show()}>
  <button onclick={() => open('equipment')} title="Equipment" aria-label="Equipment"><Icon name="equipment" size={18} /></button>
  {#each items as item (item.kind)}
    {@const alert = alertOf(item)}
    <button onclick={() => open(item.kind)} title={alert ? `${item.label}: ${alert}` : item.label} aria-label={alert ? `${item.label}: ${alert}` : item.label}>
      <KindBadge kind={item.kind} size={22} />
      {#if alert}<span class="alert"></span>{/if}
    </button>
  {/each}
</div>

<style>
  .rail {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 4px;
    padding: 8px 0;
    min-height: 0;
    overflow: hidden;
    border: 1px solid var(--panel-border);
    border-radius: var(--radius);
    background: var(--panel);
    cursor: pointer;
  }
  .rail:hover {
    border-color: var(--muted);
  }
  button {
    all: unset;
    box-sizing: border-box;
    position: relative;
    display: grid;
    place-items: center;
    flex: none;
    width: 32px;
    height: 32px;
    border-radius: var(--radius);
    color: var(--muted);
    cursor: pointer;
  }
  button:hover {
    background: var(--input);
    color: var(--text);
  }
  button:focus-visible {
    outline: 2px solid var(--accent);
  }
  .alert {
    position: absolute;
    top: 3px;
    right: 3px;
    width: 8px;
    height: 8px;
    border-radius: 50%;
    background: var(--warn);
    box-shadow: 0 0 0 2px var(--panel);
  }
  /* Stacked on a narrow screen: a row above the main view. */
  @media (max-width: 800px) {
    .rail {
      flex-direction: row;
      flex-wrap: wrap;
      justify-content: center;
      padding: 4px 8px;
    }
  }
</style>
