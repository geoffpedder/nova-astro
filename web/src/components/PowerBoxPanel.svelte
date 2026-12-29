<script lang="ts">
  // A power box: what it reports, its 12 V outputs and its dew heaters. Its USB ports and adjustable voltage stay in
  // the driver's own settings.
  import { api } from '../lib/api'
  import { ask } from '../lib/confirm.svelte'
  import { act, nova } from '../lib/state.svelte'
  import type { DewHeater, PowerOutput } from '../lib/types'
  import DevicePicker from './DevicePicker.svelte'
  import Panel from './Panel.svelte'

  const box = $derived(nova.status?.powerBox)

  // What was just asked for, shown until the power box's own state has caught up.
  let asked = $state<Record<string, boolean>>({})
  let levels = $state<Record<string, number>>({})
  async function send(key: string, on: boolean, command: () => Promise<void>) {
    asked[key] = on
    const ok = await act(command)
    if (ok) setTimeout(() => delete asked[key], 1200)
    else delete asked[key]
  }

  async function flip(o: PowerOutput, input: HTMLInputElement) {
    const on = input.checked
    input.checked = !on // as it is, until it's really been asked for
    if (!on && !(await ask(`Switch off ${o.name}?`, { message: 'Whatever is plugged into it loses power straight away.', confirm: 'Switch off', danger: true }))) return
    await send(o.id, on, () => api.powerOutput(o.id, on))
  }
  function heat(h: DewHeater, input: HTMLInputElement) {
    const on = input.checked
    input.checked = !on
    void send(`dew ${h.id}`, on, () => api.dewHeater(h.id, { on }))
  }
  function auto(h: DewHeater, input: HTMLInputElement) {
    const on = input.checked
    input.checked = !on
    void send(`auto ${h.id}`, on, () => api.dewHeater(h.id, { auto: on }))
  }
  async function setLevel(h: DewHeater, level: number) {
    levels[h.id] = level
    await act(() => api.dewHeater(h.id, { level }))
    setTimeout(() => delete levels[h.id], 1200)
  }
  const reading = (value: number | null, digits: number, unit: string) => (value == null ? '–' : `${value.toFixed(digits)} ${unit}`)
</script>

<Panel id="powerbox" title="Power box" kind="powerbox" follows={['image', 'sequence']}>
  <DevicePicker kind="PowerBox" />

  {#if !box}
    <p class="muted">No power box found.</p>
  {:else if box.connected}
    {#if box.volts != null || box.amps != null || box.watts != null}
      <div class="readout">
        <div class="reading"><span class="label">Voltage</span><span class="big mono">{reading(box.volts, 1, 'V')}</span></div>
        <div class="reading"><span class="label">Current</span><span class="big mono">{reading(box.amps, 1, 'A')}</span></div>
        <div class="reading"><span class="label">Power</span><span class="big mono">{reading(box.watts, 0, 'W')}</span></div>
      </div>
    {/if}

    {#if box.outputs.length}
      <h3>12 V outputs</h3>
      {#each box.outputs as o (o.id)}
        {@const on = asked[o.id] ?? o.on}
        <div class="line">
          <label class="name" class:off={!on}>
            <input type="checkbox" role="switch" checked={on} disabled={(o.keep && o.on) || !!box.locked || o.id in asked} onchange={(e) => flip(o, e.currentTarget)} />
            <span title={o.name}>{o.name}</span>
          </label>
          <span class="mono muted amps">{!on ? 'Off' : o.amps == null ? '' : `${o.amps.toFixed(2)} A`}</span>
          <button class="keep" class:set={o.keep} class:none={!on && !o.keep} aria-pressed={o.keep} disabled={!!box.locked || (!on && !o.keep)}
            onclick={() => act(() => api.powerKeep(o.id, !o.keep))}
            title={o.keep ? 'It can’t be switched off here. Press to allow it' : 'Keep it from being switched off here'}
            aria-label="{o.name}: always on">{o.keep ? 'Always on' : 'Lock'}</button>
        </div>
      {/each}
      {#if box.locked}<p class="muted note">{box.locked}.</p>{/if}
    {/if}

    {#if box.dewHeaters.length}
      <h3>Dew heaters</h3>
      {#each box.dewHeaters as h (h.id)}
        {@const on = asked[`dew ${h.id}`] ?? h.on}
        {@const automatic = asked[`auto ${h.id}`] ?? h.auto}
        <div class="line">
          <label class="name dew" class:off={!on && !automatic}>
            <input type="checkbox" role="switch" checked={on} disabled={!!automatic} onchange={(e) => heat(h, e.currentTarget)} />
            <span title={h.name}>{h.name}</span>
          </label>
          <input class="level" type="range" min="0" max="100" step="5" value={levels[h.id] ?? h.level} disabled={!on || !!automatic}
            oninput={(e) => (levels[h.id] = Number(e.currentTarget.value))} onchange={(e) => setLevel(h, Number(e.currentTarget.value))}
            aria-label="{h.name}: heat" />
          <span class="mono value">{on || automatic ? `${Math.round(levels[h.id] ?? h.level)}%` : 'Off'}</span>
          {#if h.auto != null}
            <label class="auto" title="The power box sets the heat itself, from its temperature and humidity sensor">
              <input type="checkbox" checked={automatic} onchange={(e) => auto(h, e.currentTarget)} />Auto
            </label>
          {/if}
        </div>
      {/each}
    {/if}

    {#if !box.outputs.length && !box.dewHeaters.length}
      <p class="muted note">Its INDI driver doesn't offer the standard controls (they need INDI 2.1.7 or newer). Use ⚙ beside it in the Equipment list instead.</p>
    {/if}
  {/if}
</Panel>

<style>
  .readout {
    display: flex;
    justify-content: space-between;
    gap: 10px;
    padding: 8px 10px 7px;
    background: rgb(0 0 0 / 0.35);
    border-radius: var(--radius);
    box-shadow:
      inset 0 1px 3px rgb(0 0 0 / 0.6),
      inset 0 0 0 1px rgb(255 255 255 / 0.04);
  }
  .reading {
    display: grid;
    gap: 2px;
  }
  .label {
    font-size: var(--fs-tiny);
    color: var(--muted);
    text-transform: uppercase;
    letter-spacing: 0.08em;
  }
  .big {
    font-size: 15px;
    white-space: nowrap;
  }
  h3 {
    margin: 14px 0 4px;
    font-size: var(--fs-label);
    font-weight: 600;
  }
  .line {
    display: flex;
    align-items: center;
    gap: 8px;
    min-height: 32px;
  }
  .name {
    flex: 1;
    min-width: 0;
    display: flex;
    align-items: center;
    gap: 8px;
  }
  .name span {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  .name input {
    flex: none;
  }
  .name.dew {
    flex: 0 0 122px;
  }
  .name.off {
    color: var(--muted);
  }
  .amps {
    font-size: var(--fs-label);
  }
  .keep {
    flex: none;
    width: 78px;
    padding: 3px 0;
    font-size: var(--fs-small);
    background: none;
    border: 1px solid var(--panel-border);
    color: var(--muted);
  }
  .keep.set {
    color: var(--accent);
    border-color: transparent;
  }
  /* Nothing to keep on while it's off; its place stays, so the row doesn't move. */
  .keep.none {
    visibility: hidden;
  }
  .level {
    flex: 1;
    min-width: 0;
  }
  .value {
    width: 38px;
    text-align: right;
    font-size: var(--fs-label);
  }
  .auto {
    display: flex;
    align-items: center;
    gap: 4px;
    font-size: var(--fs-label);
  }
  .note {
    margin: 4px 0 0;
    font-size: var(--fs-label);
  }
</style>
