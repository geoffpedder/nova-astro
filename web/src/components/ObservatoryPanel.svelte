<script lang="ts">
  import Info from './Info.svelte'
  // The observatory around the telescope: its roof (a roll-off roof, or a dome's shutter) and its weather station.
  // A sequence opens and closes the roof itself and closes up when the weather turns; this is for doing it by hand.
  import { api } from '../lib/api'
  import { act, nova } from '../lib/state.svelte'
  import type { RoofState, WeatherSafety } from '../lib/types'
  import DevicePicker from './DevicePicker.svelte'
  import Panel from './Panel.svelte'

  const roof = $derived(nova.status?.roof ?? null)
  const weather = $derived(nova.status?.weather ?? null)
  const roofReady = $derived(roof?.connected ?? false)
  const weatherReady = $derived(weather?.connected ?? false)
  const moving = $derived(roof?.state === 'Opening' || roof?.state === 'Closing')
  const running = $derived(nova.status?.sequencer?.running ?? false)
  const simulated = $derived(nova.status?.backend === 'Simulator' && weatherReady)

  const roofWords: Record<RoofState, string> = {
    Open: 'Open',
    Closed: 'Closed',
    Opening: 'Opening…',
    Closing: 'Closing…',
    Error: 'Error',
    Unknown: 'Neither open nor closed',
  }
  const roofClass = (state: RoofState) =>
    state === 'Open' ? 'ok' : state === 'Error' ? 'danger' : state === 'Opening' || state === 'Closing' ? 'info' : state === 'Unknown' ? 'warn' : 'muted'
  const safetyClass = (safety: WeatherSafety) =>
    safety === 'Safe' ? 'ok' : safety === 'Warning' ? 'warn' : safety === 'Unsafe' ? 'danger' : 'muted'
  const safetyWords: Record<WeatherSafety, string> = { Safe: 'Safe', Warning: 'Warning', Unsafe: 'Unsafe', Unknown: 'No reading' }

  // The header's badge shows the weather when it isn't safe (or there's no roof), otherwise the roof: each state is
  // shown once, in the header or beside its controls.
  const headerWeather = $derived(weatherReady && !!weather && (weather.safety !== 'Safe' || !roof))
  const format = (value: number) => (Math.abs(value) >= 100 || Number.isInteger(value) ? value.toFixed(0) : value.toFixed(1))
</script>

<Panel id="observatory" title="Observatory" kind="observatory" compactBadge={false} follows={['sequence', 'webcam']}>
  {#snippet badge()}
    {#if headerWeather && weather}
      <span class="badge {safetyClass(weather.safety)}">{safetyWords[weather.safety]}</span>
    {:else if roof && roofReady}
      <span class="badge {roofClass(roof.state)}">{roofWords[roof.state]}</span>
    {:else if weather && weatherReady}
      <span class="badge {safetyClass(weather.safety)}">{safetyWords[weather.safety]}</span>
    {/if}
  {/snippet}

  {#if (roof && roofReady) || (weather && weatherReady)}
    <!-- Roof and weather at a glance; the controls for each are below. -->
    <div class="readout">
      {#if roof && roofReady}
        <div class="reading">
          <span class="label">Roof</span>
          <span class="big mono {roofClass(roof.state)}">{roofWords[roof.state]}</span>
        </div>
      {/if}
      {#if weather && weatherReady}
        <div class="reading right">
          <span class="label">Weather</span>
          <span class="big mono {safetyClass(weather.safety)}">{safetyWords[weather.safety]}</span>
        </div>
      {/if}
    </div>
  {/if}

  <h4>Roof</h4>
  <DevicePicker kind="Dome" disabled={moving} />
  {#if roof && roofReady}
    <div class="row">
      <span class="spacer"></span>
      {#if moving}
        <button class="secondary" onclick={() => act(() => api.roofAbort())} title="Stop the roof where it is">Stop</button>
      {/if}
      <button
        class="secondary"
        disabled={moving || roof.state === 'Closed' || roof.closeBlocked !== null}
        title={roof.closeBlocked ?? 'Close the roof'}
        onclick={() => act(() => api.roofClose())}>Close</button
      >
      <button class="secondary" disabled={moving || roof.state === 'Open'} title="Open the roof" onclick={() => act(() => api.roofOpen())}
        >Open</button
      >
    </div>
    {#if roof.closeBlocked && roof.state !== 'Closed'}
      <p class="muted hint">{roof.closeBlocked}.</p>
    {/if}
  {:else if roof}
    <p class="muted hint">Not connected.</p>
  {/if}

  <h4>Weather</h4>
  <DevicePicker kind="Weather" />
  {#if weather && weatherReady}
    {#if weather.why}
      <div class="row"><span class="muted why">{weather.why}</span></div>
    {/if}
    {#if weather.readings.length > 0}
      <table class="readings">
        <tbody>
          {#each weather.readings as reading (reading.name)}
            <tr>
              <td><span class="dot {safetyClass(reading.state)}" title={safetyWords[reading.state]}></span>{reading.label}</td>
              <td class="mono value">{format(reading.value)}</td>
            </tr>
          {/each}
        </tbody>
      </table>
    {/if}
    {#if simulated}
      <div class="row">
        <span class="muted">Simulator</span>
        <span class="spacer"></span>
        {#each ['Safe', 'Warning', 'Unsafe'] as const as safety (safety)}
          <button class="secondary" onclick={() => act(() => api.simulatorWeather(safety))} title="Make the simulated weather {safety.toLowerCase()}"
            >{safety}</button
          >
        {/each}
      </div>
    {/if}
  {:else if weather}
    <p class="muted hint">Not connected.</p>
  {/if}

  {#if running}
    <p class="muted hint">A sequence is running: it closes up by itself if the weather turns unsafe.</p>
  {:else}
    <p class="hint"><Info label="In a sequence">A sequence opens the roof before its first target, closes up when the weather turns unsafe and
      opens again once it's safe, and closes the roof at the end (the Plan's settings). The roof only closes with the
      mount parked.</Info></p>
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
  .big.ok {
    color: var(--ok);
  }
  .big.info {
    color: var(--info);
  }
  .big.warn {
    color: var(--warn);
  }
  .big.danger {
    color: var(--danger);
  }
  .big.muted {
    color: var(--text);
  }
  h4 {
    margin: 10px 0 6px;
    font-size: var(--fs-small);
    font-weight: 600;
    text-transform: uppercase;
    letter-spacing: 0.06em;
    color: var(--muted);
  }
  h4:first-child {
    margin-top: 0;
  }
  .row {
    display: flex;
    align-items: center;
    gap: 8px;
    margin-top: 8px;
  }
  .spacer {
    flex: 1;
  }
  .why {
    font-size: var(--fs-label);
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  .readings {
    width: 100%;
    margin-top: 6px;
    border-collapse: collapse;
    font-size: var(--fs-label);
  }
  .readings td {
    padding: 2px 0;
  }
  .value {
    text-align: right;
  }
  .dot {
    display: inline-block;
    width: 7px;
    height: 7px;
    border-radius: 50%;
    margin-right: 7px;
    vertical-align: 1px;
    background: var(--muted);
  }
  .dot.ok {
    background: var(--ok);
  }
  .dot.info {
    background: var(--info);
  }
  .dot.warn {
    background: var(--warn);
  }
  .dot.danger {
    background: var(--danger);
  }
  .hint {
    font-size: var(--fs-small);
    margin: 8px 0 0;
  }
</style>
