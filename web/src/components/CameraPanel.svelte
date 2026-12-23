<script lang="ts">
  import { api } from '../lib/api'
  import { act, nova } from '../lib/state.svelte'
  import { abortExposure, expose, exposure as settings, liveStacking } from '../lib/exposure.svelte'
  import type { CameraSettingsUpdate, FrameType } from '../lib/types'
  import DevicePicker from './DevicePicker.svelte'
  import OpticsEditor from './OpticsEditor.svelte'
  import Fold from './Fold.svelte'
  import Panel from './Panel.svelte'
  import ExposureInput from './ExposureInput.svelte'

  const camera = $derived(nova.status?.camera)
  const controls = $derived(camera?.controls ?? null)
  const cooler = $derived(controls?.cooler ?? null)
  const exposure = $derived(nova.exposure)
  const ready = $derived(camera?.connected ?? false)
  const busy = $derived(exposure !== null)
  const percent = $derived(
    exposure ? (exposure.totalSeconds > 0 ? (100 * exposure.elapsedSeconds) / exposure.totalSeconds : 100) : 0,
  )
  const progressText = $derived.by(() => {
    if (!exposure) return 'Idle'
    if (exposure.state === 'Downloading') return 'Downloading…'
    return `${exposure.elapsedSeconds.toFixed(1)} / ${exposure.totalSeconds}s`
  })
  const binOptions = $derived(
    controls?.binning ? Array.from({ length: controls.binning.max - controls.binning.min + 1 }, (_, i) => controls.binning!.min + i) : [],
  )
  const frameTypes: FrameType[] = ['Light', 'Dark', 'Flat', 'Bias']

  let target = $state<number | null>(null)

  // Fill the target field once: what the camera was last asked for, else -10 °C. Then leave it to the user.
  $effect(() => {
    if (target === null && cooler) target = cooler.targetTemperature ?? -10
  })

  const apply = (update: CameraSettingsUpdate) => act(() => api.cameraSettings(update))

  function applyNumber(event: Event, key: 'gain' | 'offset') {
    const value = (event.currentTarget as HTMLInputElement).valueAsNumber
    if (!Number.isNaN(value)) apply({ [key]: value })
  }

  // The gain and offset NOVA sets whenever this camera connects (drivers start with their own otherwise).
  const defaults = $derived(nova.status?.optics?.find((o) => o.camera === camera?.name) ?? null)
  const hasDefaults = $derived(defaults?.defaultGain != null || defaults?.defaultOffset != null)
  const matchesDefaults = $derived(
    hasDefaults && controls?.gain?.value === defaults?.defaultGain && (controls?.offset == null || controls.offset.value === defaults?.defaultOffset),
  )
  function makeDefault() {
    if (camera) act(() => api.cameraDefaults(camera.name, controls?.gain?.value ?? null, controls?.offset?.value ?? null))
  }
  function clearDefault() {
    if (camera) act(() => api.cameraDefaults(camera.name, null, null))
  }

  // With no camera here: the one chosen in Equipment, as NOVA remembers it.
  const chosenCamera = $derived.by(() => {
    const chosen = nova.status?.selection?.camera
    return chosen && chosen !== '(none)' ? chosen : null
  })

  const temp = (t: number | null | undefined) => (t == null ? '—' : `${t.toFixed(1)} °C`)
</script>

<Panel id="camera" title="Camera" kind="camera" compactBadge={false} follows={['image', 'sequence', 'polar']}>
  {#snippet badge()}
    {#if camera?.connected && (busy || camera.state !== 'Idle')}
      <span class="badge {busy ? 'info' : camera.state === 'Error' ? 'danger' : 'muted'}">
        {exposure?.state ?? camera.state}
      </span>
    {:else if camera?.connected && controls?.cooler?.on && controls.cooler.temperature != null}
      <span class="badge muted" title="Cooling">{temp(controls.cooler.temperature)}</span>
    {/if}
  {/snippet}

  <DevicePicker kind="Camera" disabled={busy} />

  {#if !camera}
    <p class="muted">No camera.</p>
    <!-- Set up with the camera away: indoors, before a night out. -->
    <OpticsEditor defaultCamera={chosenCamera} />
  {:else}
    <div class="row exposure">
      <label>
        Exposure (s)
        <ExposureInput bind:value={settings.duration} speeds={camera.shortExposures} disabled={!ready} />
      </label>
      <label class="check"><input type="checkbox" bind:checked={settings.save} /> Save FITS</label>
      {#if liveStacking()}
        <label class="check" title="Live stacking takes frame after frame by itself, until Abort"><input type="checkbox" checked disabled /> Loop</label>
      {:else}
        <label class="check"><input type="checkbox" bind:checked={settings.loop} /> Loop</label>
      {/if}
    </div>

    <div class="progress" aria-label="Exposure progress">
      <div class="bar" style:width="{percent}%"></div>
      <span class="mono">{progressText}</span>
    </div>

    <div class="row">
      <button disabled={!ready || busy} onclick={expose}>Expose</button>
      <button class="danger" disabled={!busy} onclick={abortExposure}>Abort</button>
    </div>

    {#if controls}
      {#if cooler || controls.dewHeater != null}
        <Fold id="camera-cooling" title="Cooling">
          {#snippet summary()}
            {#if cooler}{temp(cooler.temperature)}{#if cooler.canCool}{cooler.on ? (cooler.targetTemperature != null ? `, to ${temp(cooler.targetTemperature)}` : ', on') : ', cooler off'}{/if}{:else}dew heater {controls.dewHeater ? 'on' : 'off'}{/if}
          {/snippet}
          <div class="cooling">
            {#if cooler}
              <div class="readout">
                <div class="reading">
                  <span class="label">Sensor</span>
                  <span class="value mono">{temp(cooler.temperature)}{#if cooler.canCool && cooler.on && cooler.targetTemperature != null}<span class="to"> → {temp(cooler.targetTemperature)}</span>{/if}</span>
                </div>
                {#if cooler.canCool && cooler.powerPercent != null}
                  <div class="reading right" title="Cooler power">
                    <span class="label">Power</span>
                    <span class="power">
                      <span class="meter" aria-hidden="true"><span style:width="{Math.min(100, Math.max(0, cooler.powerPercent))}%"></span></span>
                      <span class="value mono">{Math.round(cooler.powerPercent)}%</span>
                    </span>
                  </div>
                {/if}
              </div>
              {#if cooler.canCool}
                <div class="target-row">
                  <span class="muted">Target</span>
                  <input class="target" type="number" step="1" bind:value={target} aria-label="Target temperature (°C)" />
                  <span class="muted">°C</span>
                  <button class="secondary" disabled={target === null} onclick={() => apply({ targetTemperature: target! })}>Set</button>
                </div>
              {/if}
            {/if}
            <div class="toggles">
              {#if cooler?.canCool}
                <label class="switch" title={cooler.on ? 'The cooler is on: switch it off' : 'The cooler is off: switch it on'}>
                  <input type="checkbox" role="switch" checked={cooler.on} onchange={(e) => apply({ coolerOn: e.currentTarget.checked })} />
                  <span class="track" aria-hidden="true"><span class="knob"></span></span>
                  Cooler
                </label>
              {/if}
              {#if controls.dewHeater != null}
                <label
                  class="switch"
                  title={controls.dewHeater ? 'The dew heater around the window is on: switch it off' : 'Warm the window to keep dew and frost off it'}
                >
                  <input type="checkbox" role="switch" checked={controls.dewHeater} onchange={(e) => apply({ dewHeater: e.currentTarget.checked })} />
                  <span class="track" aria-hidden="true"><span class="knob"></span></span>
                  Dew heater
                </label>
              {/if}
            </div>
          </div>
        </Fold>
      {/if}
      <Fold id="camera-settings" title="Settings">
        {#snippet summary()}
          {[controls.frameType, controls.binning ? `${controls.binning.value}×${controls.binning.value}` : null, controls.iso?.value ? `ISO ${controls.iso.value}` : null, controls.gain ? `gain ${controls.gain.value}` : null, controls.offset ? `offset ${controls.offset.value}` : null].filter(Boolean).join(', ')}
        {/snippet}
        <div class="settings">
          {#if controls.frameType}
            <label>
              Frame
              <select
                value={controls.frameType}
                disabled={busy}
                onchange={(e) => apply({ frameType: e.currentTarget.value as FrameType })}
              >
                {#each frameTypes as f (f)}<option value={f}>{f}</option>{/each}
              </select>
            </label>
          {/if}
          {#if controls.binning && binOptions.length > 1}
            <label>
              Binning
              <select
                value={controls.binning.value}
                disabled={busy}
                onchange={(e) => apply({ binning: Number(e.currentTarget.value) })}
              >
                {#each binOptions as b (b)}<option value={b}>{b}×{b}</option>{/each}
              </select>
            </label>
          {/if}
          {#if controls.iso}
            <label title="Some cameras (a Canon EOS R8) accept ISO from NOVA but don't use it: if frames don't change, set ISO on the camera">
              ISO
              <select value={controls.iso.value ?? ''} disabled={busy} onchange={(e) => apply({ iso: e.currentTarget.value })}>
                {#if controls.iso.value == null}<option value="" disabled>—</option>{/if}
                {#each controls.iso.choices as choice (choice)}<option value={choice}>{choice}</option>{/each}
              </select>
            </label>
          {/if}
          {#if controls.gain}
            <label>
              Gain
              <input
                type="number"
                value={controls.gain.value}
                min={controls.gain.min}
                max={controls.gain.max}
                step={controls.gain.step || 1}
                disabled={busy}
                onchange={(e) => applyNumber(e, 'gain')}
              />
            </label>
          {/if}
          {#if controls.offset}
            <label>
              Offset
              <input
                type="number"
                value={controls.offset.value}
                min={controls.offset.min}
                max={controls.offset.max}
                step={controls.offset.step || 1}
                disabled={busy}
                onchange={(e) => applyNumber(e, 'offset')}
              />
            </label>
          {/if}
        </div>
        {#if controls.gain}
          <div class="defaults muted">
            {#if hasDefaults}
              <span title={defaults?.builtInDefaults ? "NOVA's default for ZWO cameras (the driver's own is 200): low-noise mode at about unity gain" : 'Set every time this camera connects'}>
                On connect: gain {defaults?.defaultGain ?? '—'}, offset {defaults?.defaultOffset ?? '—'}{defaults?.builtInDefaults ? ' (ZWO default)' : ''}
              </span>
              {#if !matchesDefaults}<button class="link" onclick={makeDefault}>Use current</button>{/if}
              {#if !defaults?.builtInDefaults}<button class="link" onclick={clearDefault} title="Back to the driver's own gain and offset (or NOVA's, for a ZWO camera)">Clear</button>{/if}
            {:else}
              <span>Gain and offset on connect: the driver's</span>
              <button class="link" onclick={makeDefault} title="Set this gain and offset every time this camera connects">Make these the default</button>
            {/if}
          </div>
        {/if}
      </Fold>
    {:else if !ready}
      <p class="muted">Connect to see camera settings.</p>
    {/if}

    <OpticsEditor defaultCamera={camera.name} binning={controls?.binning?.value ?? 1} />
  {/if}
</Panel>

<style>
  .defaults {
    display: flex;
    flex-wrap: wrap;
    gap: 4px 10px;
    align-items: baseline;
    font-size: var(--fs-label);
    margin: -2px 0 8px;
  }
  .link {
    all: unset;
    cursor: pointer;
    text-decoration: underline;
    color: var(--text);
  }
  label {
    display: grid;
    gap: 2px;
    font-size: var(--fs-label);
    color: var(--muted);
  }
  label input,
  label select {
    color: var(--text);
  }
  .settings {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(90px, 1fr));
    gap: 8px;
    margin-bottom: 10px;
  }
  .settings input,
  .settings select {
    width: 100%;
  }
  .cooling {
    display: grid;
    gap: 6px;
    margin-top: 6px;
  }
  /* A recessed readout, like the Mount panel's position: small labels over the figures. */
  .readout {
    display: flex;
    justify-content: space-between;
    gap: 12px;
    padding: 8px 10px 7px;
    background: rgb(0 0 0 / 0.35);
    border-radius: var(--radius);
    box-shadow:
      inset 0 1px 3px rgb(0 0 0 / 0.6),
      inset 0 0 0 1px rgb(255 255 255 / 0.04);
  }
  .reading {
    display: grid;
    min-width: 0;
  }
  .reading.right {
    justify-items: end;
  }
  .label {
    font-size: var(--fs-tiny);
    color: var(--muted);
    text-transform: uppercase;
    letter-spacing: 0.08em;
  }
  .value {
    font-size: 15px;
    white-space: nowrap;
  }
  .to {
    margin-left: 6px;
    font-size: var(--fs-label);
    color: var(--muted);
  }
  .power {
    display: inline-flex;
    align-items: center;
    gap: 6px;
    font-size: var(--fs-label);
  }
  .meter {
    width: 48px;
    height: 4px;
    border-radius: var(--radius);
    background: var(--input);
    overflow: hidden;
  }
  .meter span {
    display: block;
    height: 100%;
    background: var(--accent);
    transition: width 0.3s;
  }
  .target-row {
    display: flex;
    align-items: center;
    gap: 6px;
    font-size: var(--fs-label);
  }
  .target {
    width: 70px;
  }
  .toggles {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 8px;
  }
  .toggles:empty {
    display: none;
  }
  .exposure :global(input.mono) {
    width: 90px;
  }
  label.check {
    display: flex;
    align-items: center;
    gap: 4px;
    align-self: end;
    padding-bottom: 6px;
  }
  .progress {
    position: relative;
    height: 22px;
    margin: 10px 0;
    border-radius: var(--radius);
    background: var(--input);
    border: 1px solid var(--panel-border);
    overflow: hidden;
  }
  .bar {
    position: absolute;
    inset: 0 auto 0 0;
    background: var(--accent);
    opacity: 0.35;
    transition: width 0.2s linear;
  }
  .progress span {
    position: relative;
    display: block;
    text-align: center;
    font-size: var(--fs-label);
    line-height: 20px;
  }
</style>
