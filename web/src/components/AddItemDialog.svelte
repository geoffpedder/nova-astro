<script lang="ts">
  // Picks what's on the Monitoring tab: NOVA's own readings, and everything the devices' drivers report. It stays open,
  // so several can be added; a click on one that's there already takes it off again.
  import { onMount } from 'svelte'
  import { api } from '../lib/api'
  import { MostItems, monitoring, type Reading } from '../lib/monitoring.svelte'
  import { driverChoices, readyChoices, show, type Choice, type ChoiceDevice } from '../lib/monitoringItems'
  import { portal } from '../lib/portal'
  import { nick, nova } from '../lib/state.svelte'
  import type { DeviceProperty } from '../lib/types'
  import Icon from './Icon.svelte'

  let { now, onclose }: { now: Reading; onclose: () => void } = $props()

  const RefreshMs = 3000

  let search = $state('')
  /** The devices folded open: NOVA's own, whose name is ''. */
  let open = $state<Record<string, boolean>>({ '': true })
  let drivers = $state.raw<Record<string, DeviceProperty[]>>({})
  let failed = $state<Record<string, string>>({})

  const words = $derived(search.toLowerCase().split(/\s+/).filter(Boolean))
  const all = $derived<ChoiceDevice[]>(
    readyChoices(now).map((d) => (d.device && drivers[d.device] ? { ...d, groups: [...d.groups, ...driverChoices(d.device, drivers[d.device])] } : d)),
  )
  const nameOf = (d: ChoiceDevice) => (d.device ? nick(d.device) : 'NOVA')
  /** Every word is somewhere in the device's, the group's or the item's name. */
  const found = $derived(
    !words.length
      ? all
      : all
          .map((d) => ({
            ...d,
            groups: d.groups
              .map((g) => ({
                ...g,
                choices: g.choices.filter((c) => {
                  const text = `${nameOf(d)} ${d.device ?? ''} ${g.name} ${c.name}`.toLowerCase()
                  return words.every((w) => text.includes(w))
                }),
              }))
              .filter((g) => g.choices.length),
          }))
          .filter((d) => d.groups.length),
  )
  const added = $derived(new Set(monitoring.items.map((i) => i.id)))
  const charted = $derived(new Set(monitoring.items.filter((i) => i.chart).map((i) => i.id)))
  const full = $derived(monitoring.items.length >= MostItems)

  /** The drivers' values of the devices folded open, or of them all to search through. */
  const wanted = $derived(
    nova.status?.hasDriverSettings
      ? all.filter((d) => d.device && d.connected && (words.length || open[d.device])).map((d) => d.device!).join('\n')
      : '',
  )
  $effect(() => {
    if (!wanted) return
    const names = wanted.split('\n')
    let over = false
    const load = () =>
      names.forEach(async (name) => {
        try {
          const properties = await api.deviceProperties(name)
          if (over) return
          drivers = { ...drivers, [name]: properties }
          delete failed[name]
        } catch (e) {
          if (!over) failed[name] = e instanceof Error ? e.message : String(e)
        }
      })
    load()
    const timer = setInterval(load, RefreshMs)
    return () => {
      over = true
      clearInterval(timer)
    }
  })

  function toggle(c: Choice) {
    if (added.has(c.item.id)) monitoring.remove(c.item.id)
    else monitoring.add(c.item)
  }

  let dialog = $state<HTMLElement | null>(null)
  onMount(() => {
    const before = document.activeElement
    dialog?.querySelector('input')?.focus()
    return () => {
      if (before instanceof HTMLElement) before.focus()
    }
  })
</script>

<svelte:window
  onkeydown={(e) => {
    if (e.key === 'Escape') onclose()
  }}
/>

<div use:portal class="backdrop" role="presentation" onclick={onclose}></div>
<div use:portal bind:this={dialog} class="dialog panel" role="dialog" aria-modal="true" aria-labelledby="add-item-title">
  <h3 id="add-item-title">Add to Monitoring</h3>
  <input type="search" bind:value={search} placeholder="Search" aria-label="Search for something to add" />
  <div class="devices">
    {#each found as d (d.device ?? '')}
      {@const key = d.device ?? ''}
      {@const shown = words.length > 0 || !!open[key]}
      <section>
        <button class="device" aria-expanded={shown} disabled={words.length > 0} onclick={() => (open[key] = !open[key])}>
          <span class="chevron" class:closed={!shown} aria-hidden="true">▾</span>
          <span class="who">{nameOf(d)}</span>
          {#if !d.connected}<span class="muted state">Not connected</span>{/if}
        </button>
        {#if shown}
          {#each d.groups as g (g.name)}
            {#if g.name}<h4>{g.name}</h4>{/if}
            {#each g.choices as c (c.item.id)}
              {@const on = added.has(c.item.id)}
              <div class="choice" class:on>
                <button class="pick" aria-pressed={on} disabled={full && !on} title={on ? 'Take it off the tab' : 'Add it to the tab'} onclick={() => toggle(c)}>
                  <span class="tick" aria-hidden="true">{on ? '✓' : '+'}</span>
                  <span class="name">{c.name}</span>
                  <span class="muted now">{c.now}</span>
                </button>
                {#if on && show(c.item, monitoring.history).charts.length}
                  <button class="secondary small chart" class:on={charted.has(c.item.id)} aria-pressed={charted.has(c.item.id)}
                    onclick={() => monitoring.setChart(c.item.id, !charted.has(c.item.id))}><Icon name="monitoring" size={14} /> Chart</button>
                {/if}
              </div>
            {/each}
          {/each}
          {#if d.device && failed[d.device]}<p class="problem">Couldn't read its driver's values: {failed[d.device]}</p>
          {:else if d.device && !d.connected}<p class="muted">It's not connected. Connect equipment connects the devices NOVA uses; connect any other with ⚙ beside it in the Equipment panel.</p>
          {:else if d.device && !drivers[d.device] && nova.status?.hasDriverSettings}<p class="muted">Reading what its driver reports…</p>{/if}
        {/if}
      </section>
    {:else}
      <p class="muted">Nothing called that{wanted && wanted.split('\n').some((n) => !drivers[n] && !failed[n]) ? ' yet: still reading what the drivers report…' : '.'}</p>
    {/each}
  </div>
  <div class="actions">
    <span class="muted">{full ? `${MostItems} items is the most it takes` : ''}</span>
    <button onclick={onclose}>Done</button>
  </div>
</div>

<style>
  .backdrop {
    position: fixed;
    inset: 0;
    background: rgb(0 0 0 / 0.5);
    z-index: 60;
  }
  /* The same height whatever's found, so it doesn't jump about while typing. */
  .dialog {
    position: fixed;
    z-index: 61;
    left: 50%;
    top: 50%;
    transform: translate(-50%, -50%);
    width: min(520px, calc(100vw - 32px));
    height: min(640px, calc(100dvh - 32px));
    display: flex;
    flex-direction: column;
    gap: 12px;
    padding: 16px;
    box-shadow: 0 12px 32px rgb(0 0 0 / 0.45);
  }
  h3 {
    margin: 0;
    font-size: 16px;
  }
  .devices {
    flex: 1;
    min-height: 0;
    overflow-y: auto;
  }
  section {
    border-top: 1px solid var(--panel-border);
    padding: 4px 0;
  }
  section:first-child {
    border-top: none;
  }
  .device {
    all: unset;
    box-sizing: border-box;
    display: flex;
    align-items: baseline;
    gap: 6px;
    width: 100%;
    padding: 6px 2px;
    font-weight: 600;
    cursor: pointer;
  }
  .device:disabled {
    cursor: default;
  }
  .device:focus-visible,
  .pick:focus-visible {
    outline: 2px solid var(--accent);
    outline-offset: -2px;
  }
  .who {
    overflow-wrap: anywhere;
  }
  .state {
    font-weight: 400;
    font-size: var(--fs-small);
    white-space: nowrap;
  }
  .chevron {
    font-size: var(--fs-tiny);
    transition: transform 0.15s;
  }
  .chevron.closed {
    transform: rotate(-90deg);
  }
  h4 {
    margin: 6px 0 2px 16px;
    font-size: var(--fs-small);
    font-weight: 500;
    color: var(--muted);
  }
  .choice {
    display: flex;
    align-items: center;
    gap: 6px;
    margin-left: 10px;
    border-radius: var(--radius);
  }
  .choice:hover {
    background: rgb(255 255 255 / 0.06);
  }
  .pick {
    all: unset;
    box-sizing: border-box;
    flex: 1;
    min-width: 0;
    display: flex;
    align-items: baseline;
    gap: 8px;
    padding: 6px;
    cursor: pointer;
  }
  .pick:disabled {
    opacity: 0.5;
    cursor: default;
  }
  .tick {
    flex: none;
    width: 1em;
    text-align: center;
    color: var(--muted);
  }
  .on .tick {
    color: var(--accent);
    font-weight: 700;
  }
  .name {
    flex: 1 1 auto;
    overflow-wrap: anywhere;
  }
  .now {
    flex: 0 1 auto;
    max-width: 45%;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  .chart {
    flex: none;
    display: inline-flex;
    align-items: center;
    gap: 4px;
  }
  .chart.on {
    color: var(--accent);
    border-color: var(--accent);
  }
  p {
    margin: 4px 0 6px 16px;
    font-size: var(--fs-small);
  }
  .problem {
    color: var(--warn);
  }
  .actions {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 12px;
  }
</style>
