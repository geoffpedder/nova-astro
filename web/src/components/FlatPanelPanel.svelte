<script lang="ts">
  import FlatsDialog from './FlatsDialog.svelte'
  // A flat panel: its light (on/off, brightness) and, on a flip-flat, the cover over the telescope. The flats
  // wizard drives it by itself; this is for doing it by hand.
  import { api } from '../lib/api'
  import { act, nova } from '../lib/state.svelte'
  import DevicePicker from './DevicePicker.svelte'
  import Panel from './Panel.svelte'

  const panel = $derived(nova.status?.flatPanel)
  let wizardOpen = $state(false)
  const sequenceRunning = $derived(nova.status?.sequencer?.running ?? false)
  const cameraReady = $derived(!!nova.status?.camera?.connected)
  const flatsRunning = $derived(!!nova.status?.flats?.running)
  const ready = $derived(panel?.connected ?? false)
  const busy = $derived(panel?.coverMoving ?? false)
  // The slider shows the panel's brightness, and what you're choosing while you drag.
  let level = $state<number | null>(null)
  const shownLevel = $derived(level ?? panel?.brightness?.value ?? 0)

  function setLight(on: boolean, brightness?: number) {
    act(() => api.flatPanelLight(on, brightness ?? null))
  }
</script>

<Panel id="flatpanel" title="Flat panel" kind="flatpanel" follows={['image', 'sequence']}>
  <!-- No header badge: the status box below shows the light and cover, without shifting the layout. -->

  <DevicePicker kind="FlatPanel" disabled={busy} />

  {#if !panel}
    <p class="muted">No flat panel found.</p>
  {:else if ready}
    <!-- The panel's state at a glance, in the same inset box as the mount's position. -->
    <div class="readout">
      {#if panel.hasCover}
        <div class="reading">
          <span class="label">Cover</span>
          <span class="value-big mono" class:moving={busy}>{busy ? 'Moving…' : panel.coverClosed ? 'Closed' : 'Open'}</span>
        </div>
      {/if}
      {#if panel.hasLight}
        <div class="reading right">
          <span class="label">Light</span>
          <span class="value-big mono" class:lit={panel.lightOn}
            >{panel.lightOn ? 'On' : 'Off'}{#if panel.lightOn && panel.brightness}<span class="of">{Math.round(panel.brightness.value)}</span>{/if}</span
          >
        </div>
      {/if}
    </div>
    {#if panel.hasLight}
      <div class="row">
        <label class="check">
          <input type="checkbox" role="switch" checked={panel.lightOn} onchange={(e) => setLight(e.currentTarget.checked)} />
          Light
        </label>
        {#if panel.brightness}
          <input
            class="level"
            type="range"
            min={panel.brightness.min}
            max={panel.brightness.max}
            step={panel.brightness.step || 1}
            value={shownLevel}
            oninput={(e) => (level = Number(e.currentTarget.value))}
            onchange={(e) => {
              setLight(panel.lightOn, Number(e.currentTarget.value))
              level = null
            }}
            aria-label="Brightness"
            title="Brightness"
          />
          <span class="mono value">{Math.round(shownLevel)}</span>
        {/if}
      </div>
    {/if}
    {#if panel.hasCover}
      <div class="row">
        <span>Cover</span>
        <span class="spacer"></span>
        <button class="secondary" disabled={busy || panel.coverClosed === true} onclick={() => act(() => api.flatPanelCover(true))}
          title="Close the cover over the telescope">Close</button
        >
        <button class="secondary" disabled={busy || panel.coverClosed === false} onclick={() => act(() => api.flatPanelCover(false))}
          title="Open the cover for imaging">Open</button
        >
      </div>
    {/if}
    <!-- The flats wizard drives the panel by itself (light, brightness, cover). -->
    <button
      class="wizard"
      disabled={sequenceRunning || !cameraReady || flatsRunning}
      title={sequenceRunning
        ? 'The sequence takes its own flats (At the end)'
        : !cameraReady
          ? 'Connect a camera first'
          : 'Take flats now: NOVA switches the panel on, sets its brightness and closes the cover by itself'}
      onclick={() => (wizardOpen = true)}>Flats wizard…</button
    >
  {/if}
</Panel>

{#if wizardOpen}
  <FlatsDialog name="" onclose={() => (wizardOpen = false)} />
{/if}

<style>
  .readout {
    display: flex;
    justify-content: space-between;
    gap: 10px;
    padding: 8px 10px 7px;
    margin-top: 2px;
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
  .value-big {
    font-size: 15px;
    white-space: nowrap;
  }
  .value-big.lit {
    color: var(--accent);
  }
  .value-big.moving {
    color: var(--warn);
  }
  .of {
    margin-left: 6px;
    font-size: var(--fs-small);
    color: var(--muted);
  }
  .row {
    display: flex;
    align-items: center;
    gap: 8px;
    margin-top: 8px;
  }
  .level {
    flex: 1;
    min-width: 0;
  }
  .value {
    width: 32px;
    text-align: right;
  }
  .spacer {
    flex: 1;
  }
  .check {
    display: flex;
    align-items: center;
    gap: 6px;
  }
  .wizard {
    width: 100%;
    margin-top: 10px;
  }
</style>
