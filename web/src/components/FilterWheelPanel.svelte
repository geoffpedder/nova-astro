<script lang="ts">
  import { ask } from '../lib/confirm.svelte'
  import { api } from '../lib/api'
  import { currentWheel } from '../lib/filters'
  import { act, nick, nova } from '../lib/state.svelte'
  import DevicePicker from './DevicePicker.svelte'
  import Panel from './Panel.svelte'

  const wheel = $derived(nova.status?.filterWheel)
  const ready = $derived(wheel?.connected ?? false)
  const moving = $derived(wheel?.isMoving ?? false)
  const current = $derived(wheel && wheel.position > 0 ? wheel.names[wheel.position - 1] : null)
  // The names NOVA keeps, for this wheel or, with it away, the one it remembers: editable either way.
  const known = $derived(currentWheel())
  const away = $derived(!wheel && known != null)
  // Connected, what the wheel says; listed but not connected, NOVA's names (the driver has none until it connects).
  const shown = $derived(wheel?.connected ? wheel.names : (known?.names ?? wheel?.names ?? []))

  let editing = $state(false)
  let wheelName = $state('')
  let draft = $state<string[]>([])

  function edit() {
    wheelName = known?.wheel ?? ''
    draft = known?.names.length ? [...known.names] : ['L', 'R', 'G', 'B', 'Ha']
    editing = true
  }

  const clean = $derived(draft.map((n) => n.trim()))
  const duplicate = $derived(clean.find((n, i) => n && clean.findIndex((m) => m.toLowerCase() === n.toLowerCase()) !== i) ?? null)
  const valid = $derived(wheelName.trim().length > 0 && clean.length > 0 && clean.every((n) => n.length > 0) && !duplicate)
  // Connected, the driver says how many slots there are.
  const fixedSlots = $derived(ready && known?.wheel === wheel?.name)

  async function save() {
    if (!valid) return
    if (await act(() => api.filterNames(wheelName.trim(), clean))) editing = false
  }

  async function forget() {
    if (!known || known.present) return
    if (!(await ask(`Forget ${nick(known.wheel)}'s filter names?`, { confirm: 'Forget', danger: true }))) return
    act(() => api.forgetFilterWheel(known!.wheel))
  }
</script>

<Panel id="filterwheel" title="Filter wheel" kind="filterwheel" compactBadge={false} follows={['image', 'sequence']}>
  {#snippet badge()}
    {#if wheel}
      {#if ready}<span class="badge {moving ? 'info' : 'ok'}">{moving ? 'Moving' : (current ?? 'Ready')}</span>{/if}
    {:else if away}
      <span class="badge muted">Away</span>
    {/if}
  {/snippet}

  <DevicePicker kind="FilterWheel" disabled={moving} />

  {#if wheel && ready && !editing}
    <div class="readout">
      <div class="reading">
        <span class="label">Filter</span>
        <span class="big mono" class:info={moving}>{moving ? 'Moving…' : (current ?? 'Unknown')}</span>
      </div>
      <div class="reading right">
        <span class="label">Slot</span>
        <span class="big mono">{wheel.position > 0 ? `${wheel.position} of ${shown.length}` : '–'}</span>
      </div>
    </div>
  {/if}
  {#if wheel && !editing}
    <div class="filters">
      {#each shown as name, i (i)}
        <button
          class="filter"
          class:active={wheel.position === i + 1}
          aria-pressed={wheel.position === i + 1}
          disabled={!ready || moving}
          onclick={() => act(() => api.filterMove(i + 1))}
          title="{name}, slot {i + 1}"
        >
          {name}
        </button>
      {/each}
    </div>
  {:else if away && known && !editing}
    <p class="muted">{nick(known.wheel)} isn't here. Its filters, as NOVA will give them to it when it connects:</p>
    <div class="filters">
      {#each known.names as name, i (i)}
        <span class="filter" title="Slot {i + 1}">{name}</span>
      {/each}
    </div>
  {:else if !editing}
    <p class="muted">No filter wheel found.</p>
  {/if}

  {#if editing}
    {#if !known}
      <label class="wheel-name">
        Wheel
        <input type="text" maxlength="100" placeholder="e.g. ZWO EFW" bind:value={wheelName} />
      </label>
    {/if}
    <ol class="names">
      {#each draft as _, i (i)}
        <li>
          <span class="muted slot">{i + 1}</span>
          <input type="text" maxlength="32" bind:value={draft[i]} aria-label="Slot {i + 1}" />
        </li>
      {/each}
    </ol>
    {#if !fixedSlots}
      <div class="row">
        <button class="secondary small" disabled={draft.length >= 32} onclick={() => (draft = [...draft, ''])}>+ Slot</button>
        <button class="secondary small" disabled={draft.length <= 1} onclick={() => (draft = draft.slice(0, -1))}>− Slot</button>
      </div>
    {/if}
    {#if duplicate}<p class="bad hint">Two filters are called {duplicate}: sequences and focus offsets go by name.</p>{/if}
    <div class="row">
      <span class="spacer"></span>
      <button class="secondary" onclick={() => (editing = false)}>Cancel</button>
      <button disabled={!valid} onclick={save}>Save</button>
    </div>
    <p class="muted hint">
      {fixedSlots ? 'Sent to the wheel now.' : 'Saved, and given to the wheel whenever it connects.'} Focus offsets follow a renamed
      filter.
    </p>
  {:else}
    <div class="row">
      {#if known || !wheel}
        <button class="link" onclick={edit}>{known ? 'Rename filters…' : 'Set up a filter wheel…'}</button>
      {/if}
      {#if away && known && !known.present}<button class="link" onclick={forget}>Forget</button>{/if}
    </div>
  {/if}
</Panel>

<style>
  /* Status box, styled like the mount's position. */
  .readout {
    display: flex;
    justify-content: space-between;
    gap: 10px;
    padding: 8px 10px 7px;
    margin: 2px 0 8px;
    background: rgb(0 0 0 / 0.35);
    border-radius: var(--radius);
    box-shadow:
      inset 0 1px 3px rgb(0 0 0 / 0.6),
      inset 0 0 0 1px rgb(255 255 255 / 0.04);
  }
  .reading {
    display: grid;
    gap: 2px;
    min-width: 0;
  }
  .reading.right {
    text-align: right;
    margin-left: auto;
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
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .big.info {
    color: var(--info);
  }
  /* Each button as wide as its name (Luminance, H_Alpha…), rows filled out evenly. */
  .filters {
    display: flex;
    flex-wrap: wrap;
    gap: 6px;
  }
  .filter {
    flex: 1 1 auto;
    min-width: 56px;
    max-width: 100%;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    background: transparent;
    color: var(--text);
    border: 1px solid var(--panel-border);
    font-weight: 500;
    padding: 5px 8px;
    text-align: center;
    font-size: var(--fs-body);
  }
  span.filter {
    color: var(--muted);
  }
  .filter.active {
    background: color-mix(in srgb, var(--accent) 16%, var(--button));
    border-color: var(--accent);
    color: var(--accent);
    opacity: 1;
  }
  .wheel-name {
    display: grid;
    gap: 2px;
    font-size: var(--fs-label);
    color: var(--muted);
    margin-bottom: 8px;
  }
  .wheel-name input {
    color: var(--text);
  }
  .names {
    list-style: none;
    padding: 0;
    margin: 0;
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 6px 10px;
  }
  .names li {
    display: flex;
    align-items: center;
    gap: 6px;
  }
  .names input {
    flex: 1;
    width: 100%;
    min-width: 0;
    box-sizing: border-box;
  }
  .slot {
    font-size: var(--fs-small);
    width: 1.5em;
    text-align: right;
  }
  .row {
    display: flex;
    gap: 8px;
    align-items: center;
    margin-top: 8px;
  }
  .spacer {
    flex: 1;
  }
  .small {
    padding: 3px 8px;
    font-size: var(--fs-label);
  }
  .link {
    all: unset;
    cursor: pointer;
    text-decoration: underline;
    font-size: var(--fs-label);
    color: var(--muted);
  }
  .hint {
    margin: 8px 0 0;
    font-size: var(--fs-label);
  }
  .bad {
    color: var(--danger);
  }
</style>
