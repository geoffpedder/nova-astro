<script lang="ts">
  import { api } from '../lib/api'
  import { act, mountLock, nova } from '../lib/state.svelte'
  import DevicePicker from './DevicePicker.svelte'
  import Panel from './Panel.svelte'
  import SiteEditor from './SiteEditor.svelte'
  import Fold from './Fold.svelte'
  import ManualMotion from './ManualMotion.svelte'
  import MountConnection from './MountConnection.svelte'
  import MountModel from './MountModel.svelte'
  import { mountFloat, mountView, setMountViewOpen } from '../lib/floats.svelte'
  import { isCompact } from '../lib/uiLayout.svelte'
  import { formatDec, formatRa, fromStellarium, type PlanetariumTarget } from '../lib/stellarium'
  import { saveStellariumSettings, stellariumSettings } from '../lib/stellariumSettings.svelte'
  import { planner, stellariumPick } from '../lib/inbox.svelte'

  const mount = $derived(nova.status?.mount)
  const ready = $derived(mount?.connected ?? false)
  const moving = $derived(mount?.state === 'Slewing' || mount?.state === 'Parking')
  const solver = $derived(nova.status?.plateSolve)
  const centering = $derived(solver?.centering)
  const cameraReady = $derived(nova.status?.camera?.connected ?? false)

  // J2000; NOVA converts to the mount's JNow.
  let ra = $state('')
  let dec = $state('')

  // The Targets tab's frame centre fills the boxes whenever it moves (a new target, or the frame dragged), so it can
  // be slewed to and centred from here too. Typing your own coordinates sticks until the frame moves again.
  const parked = $derived(!!mount?.connected && mount.state === 'Parked')
  let fromTargets = $state<string | null>(null)
  let lastFrame = ''
  $effect(() => {
    const frame = planner.frame
    if (!frame) return
    const key = `${frame.centre.ra} ${frame.centre.dec}`
    if (key === lastFrame) return
    lastFrame = key
    ra = frame.centre.ra
    dec = frame.centre.dec
    fromTargets = frame.name
    picked = null
  })

  // From Stellarium: the object selected there fills in the target. Settings remembered per browser.
  let fetching = $state(false)
  let picked = $state<PlanetariumTarget | null>(null)
  async function grabFromStellarium() {
    fetching = true
    try {
      await act(async () => {
        const target = await fromStellarium(stellariumSettings.port)
        ra = formatRa(target.raHours)
        dec = formatDec(target.decDegrees)
        picked = target
        fromTargets = null
        // And frame it in the Targets tab (its frame then fills these boxes as usual).
        stellariumPick.request = { name: target.name, ra: target.raHours, dec: target.decDegrees }
      })
    } finally {
      fetching = false
    }
  }
  function setPort(value: number) {
    if (!(value >= 1 && value <= 65535)) return
    stellariumSettings.port = value
    saveStellariumSettings()
  }
  // Typing in the boxes means it's no longer Stellarium's object, or the Targets tab's frame.
  $effect(() => {
    if (picked && (ra !== formatRa(picked.raHours) || dec !== formatDec(picked.decDegrees))) picked = null
    if (fromTargets && planner.frame && (ra !== planner.frame.centre.ra || dec !== planner.frame.centre.dec)) fromTargets = null
  })

  // Meridian: "in 1 h 12 min" before it, "23 min past" after; plus the pier side if the mount reports it.
  function meridianText(hourAngle: number): string {
    const minutes = Math.round(Math.abs(hourAngle) * 60 * 0.99727)
    const span = minutes >= 60 ? `${Math.floor(minutes / 60)} h ${String(minutes % 60).padStart(2, '0')} min` : `${minutes} min`
    return hourAngle < 0 ? `meridian in ${span}` : `${span} past the meridian`
  }

  // 05h33m57.3s → 05h 33m 57.3s; -05°24'24" → −05° 24′ 24″ (thin spaces, proper primes and minus).
  const pretty = (text: string) =>
    text
      .replace(/^-/, '−')
      .replace(/'/g, '′')
      .replace(/"/g, '″')
      .replace(/([hm°′])(?=\d)/g, '$1\u2009')

  function stateClass(state: string | undefined) {
    if (state === 'Tracking') return 'ok'
    if (state === 'Slewing' || state === 'Parking') return 'info'
    if (state === 'Error') return 'danger'
    return 'muted'
  }
</script>

<Panel id="mount" title="Mount" kind="mount" compactBadge={false} follows={['targets', 'polar', 'sequence', 'webcam']}>
  {#snippet badge()}
    {#if mount?.connected}<span class="badge {stateClass(mount.state)}">{mount.state === 'Idle' ? 'Not tracking' : mount.state}</span>{/if}
  {/snippet}

  <DevicePicker kind="Mount" disabled={moving} />
  <MountConnection disabled={moving} />

  {#if !mount}
    <p class="muted">No mount.</p>
  {:else}
    <div class="coords" title="J2000. The mount's own JNow: {mount.jNowRaText} {mount.jNowDecText}">
      <span class="epoch">J2000</span>
      <span class="label">RA</span>
      <span class="label">Dec</span>
      <span class="value mono">{pretty(mount.raText)}</span>
      <span class="value mono">{pretty(mount.decText)}</span>
      {#if centering?.running}
        <!-- While centring, its progress takes the meridian line's place. -->
        <p class="pier centring">
          ⟳ Centring {centering.attempt}/{centering.maxAttempts}: {centering.message}{centering.errorArcmin != null && centering.errorArcmin >= 0.05
            ? `, ${centering.errorArcmin.toFixed(1)}′ off`
            : ''}
        </p>
      {:else if mount.connected && (mount.hourAngle != null || mount.sideOfPier)}
        <p
          class="pier muted"
          class:due={mount.sideOfPier === 'West' && mount.hourAngle != null && mount.hourAngle > 0}
          title="Pier side as the mount reports it. West while looking east of the meridian; still West after crossing it means a flip is due."
        >
          {#if mount.hourAngle != null}{meridianText(mount.hourAngle)}{/if}{#if mount.sideOfPier}{mount.hourAngle != null
              ? ', '
              : ''}pier {mount.sideOfPier}{/if}
        </p>
      {/if}
      {#if fromTargets}
        <p class="picked" title="The frame centre from the Targets tab">✦ {fromTargets} (Targets tab)</p>
      {/if}
      {#if picked}
        <p class="picked">
          ✦ {[picked.name, picked.type, picked.magnitude != null ? `mag ${picked.magnitude.toFixed(1)}` : null]
            .filter(Boolean)
            .join(', ')}
        </p>
      {/if}
    </div>

    <div class="parkable">
      <div class="controls" inert={parked ? true : undefined}>
        <ManualMotion />

        <div class="inputs">
          <label>RA <input class="mono" bind:value={ra} placeholder="hh:mm:ss" disabled={!ready} /></label>
          <label>Dec <input class="mono" bind:value={dec} placeholder="±dd:mm:ss" disabled={!ready} /></label>
        </div>

        <div class="row actions">
          <!-- Slew & center is the usual choice; plain Slew is for when plate solving can't help (no camera, cloud, daylight). -->
          <button
            disabled={!ready || moving || mount.state === 'Parked' || !cameraReady || !solver?.available || centering?.running || !!mountLock()}
            title={mountLock() ?? (!solver?.available ? (solver?.problem ?? 'No plate solver') : !cameraReady ? 'Connect a camera to centre' : 'Slew, then plate solve and correct until centred')}
            onclick={() => act(() => api.center(ra, dec))}>Slew & center</button
          >
          <button
            class="secondary"
            disabled={!ready || moving || mount.state === 'Parked' || !!mountLock()}
            title={mountLock() ?? 'GoTo these coordinates, without plate solving'}
            onclick={() => act(() => api.slew(ra, dec))}
          >
            Slew
          </button>
          <button class="danger" disabled={!ready} onclick={() => act(api.abortMount)}>Stop</button>
          <div class="spacer"></div>
          {#if mount.state === 'Parked'}
            <button
              class="secondary"
              disabled={!ready || !!nova.status?.roof?.unparkBlocked}
              title={nova.status?.roof?.unparkBlocked ?? undefined}
              onclick={() => act(api.unpark)}>Unpark</button
            >
          {:else}
            <button class="secondary" disabled={!ready || moving} onclick={() => act(api.park)}>Park</button>
          {/if}
        </div>
      </div>
      {#if parked}
        <!-- Parked: the controls are frosted over, with Unpark where you're looking. -->
        <div class="parked-cover">
          <span class="lock emoji" aria-hidden="true">🔒</span>
          <strong>Mount parked</strong>
          <span class="hint">{nova.status?.roof?.unparkBlocked ?? 'Unpark to slew or move by hand'}</span>
          <button disabled={!ready || !!nova.status?.roof?.unparkBlocked} onclick={() => act(api.unpark)}>Unpark</button>
        </div>
      {/if}
    </div>
  {/if}

  {#if mount}
    <!-- The mount in 3D, where it is now: here, or popped out into a window over every tab (not on a phone). -->
    <div class="model">
      <div class="model-head">
        <button class="toggle" aria-expanded={mountView.open} onclick={() => setMountViewOpen(!mountView.open)}
          title="The mount and telescope in 3D, turned as the mount is now">
          <span class="chevron" class:closed={!mountView.open} aria-hidden="true">▾</span>
          3D view
        </button>
        {#if !isCompact()}
          <button class="link" onclick={() => ((mountFloat.layout.popped = !mountFloat.layout.popped), mountFloat.save())}
            title="The 3D view in a small window that stays on screen whichever tab is showing">{mountFloat.layout.popped ? 'Close pop-out' : 'Pop out'}</button>
        {/if}
      </div>
      {#if mountView.open}
        {#if mountFloat.layout.popped && !isCompact()}
          <p class="muted small">It's in its own window.</p>
        {:else}
          <MountModel />
        {/if}
      {/if}
    </div>

    <Fold id="mount-stellarium" title="Stellarium">
      {#snippet summary()}
        {#if nova.status?.stellarium}{nova.status.stellarium.clients > 0 ? `${nova.status.stellarium.clients} connected` : 'not connected'}{/if}
      {/snippet}
      <div class="stellarium">
        <button
        class="secondary"
        disabled={!ready || fetching}
        title="Use the object selected in Stellarium on this PC (Remote Control plugin, port {stellariumSettings.port})"
        onclick={grabFromStellarium}>{fetching ? 'Asking…' : 'From Stellarium'}</button
      >

        <label>
          Remote Control port
          <input
            type="number"
            min="1"
            max="65535"
            value={stellariumSettings.port}
            onchange={(e) => setPort(Number(e.currentTarget.value))}
          />
        </label>
        <label class="check" title="After each plate solve, turn Stellarium's Oculars sensor frame to the camera's real angle">
          <input type="checkbox" bind:checked={stellariumSettings.autoRotation} onchange={saveStellariumSettings} />
          Send camera angle to Oculars after each solve
        </label>
        <div class="calibrate">
          <label title="Added to the solved angle: adjust once until Stellarium's frame matches a real image">
            Angle offset (°)
            <input type="number" step="90" bind:value={stellariumSettings.offset} onchange={saveStellariumSettings} />
          </label>
          <label class="check" title="Reverse the direction of rotation if Stellarium turns the frame the wrong way">
            <input type="checkbox" bind:checked={stellariumSettings.mirror} onchange={saveStellariumSettings} /> Reverse
          </label>
        </div>
      {#if nova.status?.stellarium}
        {@const link = nova.status.stellarium}
        <p
          class="link-state muted"
          class:live={link.clients > 0}
          title="In Stellarium: Telescope Control → add → External software or a remote computer, host {location.hostname}, port {link.port}. Ctrl+1 then slews here (and plate solves to centre)."
        >
          Stellarium link on port {link.port}: {link.clients > 0 ? `${link.clients} connected` : 'not connected'}
        </p>
      {/if}
      {#if centering && !centering.running && centering.message}
        <!-- The last centring's result stays here, out of the way; it's in the activity log too. -->
        <p class="centering mono" class:done={centering.message.startsWith('Centred')}>Last centring: {centering.message}</p>
      {/if}
      </div>
    </Fold>
  {/if}

  <SiteEditor />
</Panel>

<style>
  /* While parked, the controls sit under a frosted cover with Unpark on it. */
  .parkable {
    position: relative;
  }
  .parked-cover {
    position: absolute;
    inset: -4px;
    z-index: 2;
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: 6px;
    text-align: center;
    border-radius: var(--radius);
    background: rgb(20 20 24 / 0.55);
    backdrop-filter: blur(3px) grayscale(0.6);
  }
  .parked-cover .lock {
    font-size: 22px;
    line-height: 1;
  }
  .parked-cover strong {
    font-size: var(--fs-body);
  }
  .parked-cover .hint {
    font-size: var(--fs-small);
    color: var(--muted);
    max-width: 90%;
  }
  /* Slew, Slew & center, Stop and Park/Unpark on one line, even in a narrow panel. */
  .actions {
    flex-wrap: nowrap;
    gap: 6px;
  }
  .actions button {
    padding: 5px 9px;
    font-size: var(--fs-label);
    white-space: nowrap;
  }
  .actions .spacer {
    flex: 1 0 0;
    min-width: 0;
  }
  .epoch {
    position: absolute;
    top: 6px;
    right: 8px;
    font-size: var(--fs-tiny);
    color: var(--muted);
    letter-spacing: 0.1em;
  }
  /* The meridian and pier side, along the bottom of the position box. */
  .pier {
    grid-column: 1 / -1;
    font-size: var(--fs-small);
    margin: 5px 0 0;
    padding-top: 5px;
    border-top: 1px solid rgb(255 255 255 / 0.06);
  }
  .pier.centring {
    color: var(--accent);
  }
  .pier.due {
    color: var(--warn);
  }
  .model {
    display: grid;
    gap: 6px;
    border-top: 1px solid var(--panel-border);
    padding-top: 8px;
    margin-top: 10px;
  }
  .model-head {
    display: flex;
    align-items: baseline;
    gap: 8px;
  }
  .toggle {
    all: unset;
    cursor: pointer;
    display: flex;
    align-items: baseline;
    gap: 6px;
    flex: 1;
    font-size: var(--fs-body);
    font-weight: 600;
  }
  .toggle:focus-visible {
    outline: 2px solid var(--accent);
    outline-offset: 2px;
  }
  .chevron {
    font-size: var(--fs-tiny);
    transition: transform 0.15s;
  }
  .chevron.closed {
    transform: rotate(-90deg);
  }
  .link {
    all: unset;
    cursor: pointer;
    font-size: var(--fs-label);
    color: var(--accent);
  }
  .link:hover {
    text-decoration: underline;
  }
  .small {
    font-size: var(--fs-label);
    margin: 0;
  }
  .centering {
    font-size: var(--fs-label);
    margin: 8px 0 0;
  }
  .centering.done {
    color: var(--ok);
  }
  .link-state {
    font-size: var(--fs-small);
    margin: 0;
  }
  .link-state.live {
    color: var(--ok);
  }
  /* A recessed readout: the position as a display, with its epoch in the corner. */
  .coords {
    position: relative;
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 0 12px;
    padding: 8px 10px 7px;
    margin-bottom: 8px;
    background: rgb(0 0 0 / 0.35);
    border-radius: var(--radius);
    box-shadow:
      inset 0 1px 3px rgb(0 0 0 / 0.6),
      inset 0 0 0 1px rgb(255 255 255 / 0.04);
  }
  .coords .label {
    font-size: var(--fs-tiny);
    color: var(--muted);
    text-transform: uppercase;
    letter-spacing: 0.08em;
  }
  .coords .value {
    font-size: 15px;
    white-space: nowrap;
  }
  .stellarium {
    display: grid;
    gap: 6px;
    margin-top: 6px;
    font-size: var(--fs-label);
  }
  .stellarium input[type='number'] {
    width: 100px;
  }
  .calibrate {
    display: flex;
    align-items: end;
    gap: 12px;
  }
  label.check {
    display: flex;
    align-items: center;
    gap: 6px;
  }
  /* The target waiting in the RA/Dec boxes below, at the bottom of the position box. */
  .picked {
    grid-column: 1 / -1;
    margin: 5px 0 0;
    padding-top: 5px;
    border-top: 1px solid rgb(255 255 255 / 0.06);
    font-size: var(--fs-small);
    color: var(--kind-mount);
  }
  .pier + .picked {
    border-top: 0;
    padding-top: 0;
    margin-top: 2px;
  }
  .inputs {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 8px;
    margin-bottom: 10px;
  }
  label {
    display: grid;
    gap: 2px;
    font-size: var(--fs-label);
    color: var(--muted);
  }
  label input {
    color: var(--text);
  }
  .spacer {
    flex: 1;
  }
</style>
