<script lang="ts">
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
    state === 'Open' ? 'ok' : state === 'Error' ? 'danger' : state === 'Opening' || state === 'Closing' || state === 'Unknown' ? 'warn' : 'muted'
  const safetyClass = (safety: WeatherSafety) =>
    safety === 'Safe' ? 'ok' : safety === 'Warning' ? 'warn' : safety === 'Unsafe' ? 'danger' : 'muted'
  const safetyWords: Record<WeatherSafety, string> = { Safe: 'Safe', Warning: 'Warning', Unsafe: 'Unsafe', Unknown: 'No reading' }

  // The header's badge shows the weather when it isn't safe (or there's no roof), otherwise the roof: each state is
  // shown once, in the header or beside its controls.
  const headerWeather = $derived(weatherReady && !!weather && (weather.safety !== 'Safe' || !roof))
  const format = (value: number) => (Math.abs(value) >= 100 || Number.isInteger(value) ? value.toFixed(0) : value.toFixed(1))
</script>

<Panel id="observatory" title="Observatory" kind="observatory">
  {#snippet badge()}
    {#if headerWeather && weather}
      <span class="badge {safetyClass(weather.safety)}">{safetyWords[weather.safety]}</span>
    {:else if roof}
      <span class="badge {roofReady ? roofClass(roof.state) : 'muted'}">{roofReady ? roofWords[roof.state] : 'Not connected'}</span>
    {:else if weather}
      <span class="badge {weatherReady ? safetyClass(weather.safety) : 'muted'}">{weatherReady ? safetyWords[weather.safety] : 'Not connected'}</span>
    {/if}
  {/snippet}

  <h4>Roof</h4>
  <DevicePicker kind="Dome" disabled={moving} />
  {#if roof && roofReady}
    <div class="row">
      {#if headerWeather}<span class="badge {roofClass(roof.state)}">{roofWords[roof.state]}</span>{/if}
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
    {#if !headerWeather || weather.why}
      <div class="row">
        {#if !headerWeather}<span class="badge {safetyClass(weather.safety)}">{safetyWords[weather.safety]}</span>{/if}
        {#if weather.why}<span class="muted why">{weather.why}</span>{/if}
      </div>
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

  <p class="muted hint">
    {#if running}
      A sequence is running: it closes up by itself if the weather turns unsafe.
    {:else}
      A sequence opens the roof before its first target, closes up when the weather turns unsafe and opens again once
      it's safe, and closes the roof at the end (the Plan's settings). The roof only closes with the mount parked.
    {/if}
  </p>
</Panel>

<style>
  h4 {
    margin: 10px 0 6px;
    font-size: 11px;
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
    font-size: 12px;
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  .readings {
    width: 100%;
    margin-top: 6px;
    border-collapse: collapse;
    font-size: 12px;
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
  .dot.warn {
    background: var(--warn);
  }
  .dot.danger {
    background: var(--danger);
  }
  .hint {
    font-size: 11px;
    margin: 8px 0 0;
  }
</style>
