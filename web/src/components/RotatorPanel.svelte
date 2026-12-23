<script lang="ts">
  import { api } from '../lib/api'
  import { act, nova } from '../lib/state.svelte'
  import DevicePicker from './DevicePicker.svelte'
  import Panel from './Panel.svelte'

  const rotator = $derived(nova.status?.rotator)
  const ready = $derived(rotator?.connected ?? false)
  const moving = $derived(rotator?.isMoving ?? false)

  let target = $state<number | null>(null)

  const nudge = (delta: number) => rotator && act(() => api.rotatorMove((((rotator.angle + delta) % 360) + 360) % 360))
</script>

<Panel id="rotator" title="Rotator" kind="rotator" compactBadge={false} follows={['image', 'targets', 'sequence']}>
  {#snippet badge()}
    {#if rotator && ready}
      <span class="badge {moving ? 'info' : 'muted'}" title="Angle">{moving ? 'Moving' : `${rotator.angle.toFixed(1)}°`}</span>
    {/if}
  {/snippet}

  <DevicePicker kind="Rotator" disabled={moving} />

  {#if !rotator}
    <p class="muted">No rotator found.</p>
  {:else}
    <div class="readout">
      <div class="reading">
        <span class="label">Angle</span>
        <span class="angle mono">{rotator.angle.toFixed(2)}°</span>
      </div>
      <svg viewBox="-12 -12 24 24" class="dial" aria-hidden="true">
        <circle r="10" />
        <line x1="0" y1="0" x2="0" y2="-9" style:transform="rotate({rotator.angle}deg)" />
      </svg>
    </div>

    <div class="row nudges">
      {#each [-10, -1, 1, 10] as delta (delta)}
        <button class="secondary" disabled={!ready || moving} onclick={() => nudge(delta)}>
          {delta > 0 ? '+' : '−'}{Math.abs(delta)}°
        </button>
      {/each}
    </div>

    <div class="row">
      <input
        class="mono target"
        type="number"
        min="0"
        max="360"
        step="0.1"
        placeholder={rotator.angle.toFixed(1)}
        bind:value={target}
        disabled={!ready}
        aria-label="Target angle (degrees)"
        onkeydown={(e) => e.key === 'Enter' && target !== null && act(() => api.rotatorMove(target!))}
      />
      <button class="secondary" disabled={!ready || moving || target === null} onclick={() => act(() => api.rotatorMove(target!))}>
        Go to
      </button>
      <div class="spacer"></div>
      <button class="danger" class:quiet={!moving} disabled={!ready} onclick={() => act(api.rotatorHalt)}>Halt</button>
    </div>
  {/if}
</Panel>

<style>
  /* A recessed readout, like the Mount panel's position: a small label over the figure, the dial on the right. */
  .readout {
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: 8px 10px 7px;
    margin-bottom: 8px;
    background: rgb(0 0 0 / 0.35);
    border-radius: var(--radius);
    box-shadow:
      inset 0 1px 3px rgb(0 0 0 / 0.6),
      inset 0 0 0 1px rgb(255 255 255 / 0.04);
  }
  .reading {
    display: grid;
  }
  .label {
    font-size: var(--fs-tiny);
    color: var(--muted);
    text-transform: uppercase;
    letter-spacing: 0.08em;
  }
  .angle {
    font-size: 15px;
    white-space: nowrap;
  }
  .dial {
    width: 28px;
    height: 28px;
  }
  .dial circle {
    fill: none;
    stroke: color-mix(in srgb, var(--kind) 45%, transparent);
    stroke-width: 1.5;
  }
  .dial line {
    stroke: var(--kind);
    stroke-width: 2;
    stroke-linecap: round;
    transition: transform 0.2s linear;
  }
  .nudges {
    margin-bottom: 8px;
  }
  .nudges button {
    flex: 1;
    padding: 5px 0;
  }
  .target {
    width: 90px;
  }
  .spacer {
    flex: 1;
  }
</style>
