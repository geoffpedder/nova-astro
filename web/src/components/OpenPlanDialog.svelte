<script lang="ts">
  // Picks one of the plans saved on the mini PC, with what's in each.
  import { onMount } from 'svelte'
  import { portal } from '../lib/portal'
  import { api } from '../lib/api'
  import type { Sequence } from '../lib/types'

  let { saved, current, onpick, onclose }: { saved: string[]; current: string; onpick: (name: string) => void; onclose: () => void } = $props()

  let about = $state<Record<string, string>>({})
  onMount(() => {
    for (const name of saved)
      api
        .sequenceLoad(name)
        .then((plan) => (about[name] = describe(plan)))
        .catch(() => (about[name] = "Couldn't read what's in it"))
  })

  function describe(plan: Sequence): string {
    // Older plans have their one target at the top.
    const targets = plan.targets?.length ? plan.targets : [{ target: plan.target, rows: plan.rows }]
    const names = targets.map((t) => t.target?.name).filter(Boolean).join(', ') || 'Wherever the scope points'
    const rows = targets.flatMap((t) => t.rows ?? []).filter((r) => r.enabled)
    const frames = rows.reduce((n, r) => n + (r.count || 0), 0)
    const minutes = Math.round(rows.reduce((n, r) => n + (r.count || 0) * (r.exposureSeconds || 0), 0) / 60)
    const time = minutes >= 60 ? `${Math.floor(minutes / 60)} h ${String(minutes % 60).padStart(2, '0')} min` : `${minutes} min`
    return `${names}: ${frames} ${frames === 1 ? 'frame' : 'frames'}, ${time}`
  }

  let dialog = $state<HTMLElement | null>(null)
  $effect(() => dialog?.querySelector<HTMLButtonElement>('.plan')?.focus())
</script>

<svelte:window
  onkeydown={(e) => {
    if (e.key === 'Escape') onclose()
  }}
/>

<div use:portal class="backdrop" role="presentation" onclick={onclose}></div>
<div use:portal bind:this={dialog} class="dialog panel" role="dialog" aria-modal="true" aria-labelledby="open-plan-title">
  <h3 id="open-plan-title">Open a plan</h3>
  <div class="plans">
    {#each saved as name (name)}
      <button class="plan" onclick={() => onpick(name)}>
        <span class="name">{name}{#if name === current}<span class="muted now">open now</span>{/if}</span>
        <span class="muted about">{about[name] ?? '…'}</span>
      </button>
    {:else}
      <p class="muted">No saved plans yet. Give a plan a name and choose File, then Save.</p>
    {/each}
  </div>
  <div class="actions">
    <button class="secondary" onclick={onclose}>Cancel</button>
  </div>
</div>

<style>
  .backdrop {
    position: fixed;
    inset: 0;
    background: rgb(0 0 0 / 0.5);
    z-index: 60;
  }
  .dialog {
    position: fixed;
    z-index: 61;
    left: 50%;
    top: 30%;
    transform: translate(-50%, -30%);
    width: min(460px, calc(100vw - 32px));
    display: grid;
    gap: 12px;
    padding: 16px;
    box-shadow: 0 12px 32px rgb(0 0 0 / 0.45);
  }
  h3 {
    margin: 0;
    font-size: 16px;
  }
  p {
    margin: 0;
    font-size: var(--fs-body);
  }
  .plans {
    display: grid;
    gap: 6px;
    max-height: min(420px, 55vh);
    overflow-y: auto;
  }
  .plan {
    all: unset;
    box-sizing: border-box;
    display: grid;
    gap: 3px;
    min-width: 0;
    padding: 10px 12px;
    border: 1px solid var(--panel-border);
    border-radius: var(--radius);
    cursor: pointer;
  }
  .plan:hover,
  .plan:focus-visible {
    background: rgb(255 255 255 / 0.06);
    border-color: var(--accent);
  }
  .name {
    display: flex;
    justify-content: space-between;
    gap: 12px;
    font-weight: 600;
    overflow-wrap: anywhere;
  }
  .now {
    font-weight: 400;
    font-size: var(--fs-label);
    white-space: nowrap;
  }
  .about {
    font-size: var(--fs-label);
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  .actions {
    display: flex;
    justify-content: flex-end;
  }
</style>
