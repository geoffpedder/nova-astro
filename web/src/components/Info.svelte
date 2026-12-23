<script lang="ts">
  import type { Snippet } from 'svelte'

  // A small ⓘ that shows a note when tapped (or hovered, with a mouse): help text that's useful once, kept off the
  // screen the rest of the time. Optionally with a few words beside it, e.g. "How sequences use it".
  let { label, children }: { label?: string; children: Snippet } = $props()

  let open = $state(false)
  let box = $state<HTMLElement>()

  function outside(e: PointerEvent) {
    if (open && box && !box.contains(e.target as Node)) open = false
  }
</script>

<svelte:window onpointerdown={outside} onkeydown={(e) => e.key === 'Escape' && (open = false)} />

<span class="info" bind:this={box}>
  <button class="icon" class:labelled={label} aria-expanded={open} aria-label={label ?? 'More about this'} onclick={() => (open = !open)}
    ><span aria-hidden="true">ⓘ</span>{#if label}<span class="label">{label}</span>{/if}</button
  >
  {#if open}<span class="note" role="note">{@render children()}</span>{/if}
</span>

<style>
  .info {
    display: inline;
  }
  .icon {
    all: unset;
    cursor: pointer;
    color: var(--muted);
    font-size: var(--fs-body);
    line-height: 1;
    padding: 0 2px;
    display: inline-flex;
    align-items: baseline;
    gap: 4px;
  }
  .icon:hover,
  .icon[aria-expanded='true'] {
    color: var(--accent);
  }
  .icon:focus-visible {
    outline: 2px solid var(--accent);
    outline-offset: 2px;
    border-radius: var(--radius);
  }
  .label {
    font-size: var(--fs-label);
  }
  .note {
    display: block;
    margin: 6px 0 4px;
    padding: 8px 10px;
    font-size: var(--fs-label);
    line-height: 1.45;
    font-weight: normal;
    color: var(--text);
    background: var(--input);
    border: 1px solid var(--panel-border);
    border-radius: var(--radius);
    white-space: normal;
  }
</style>
