<script lang="ts">
  import { untrack, type Snippet } from 'svelte'

  // A folded section inside a panel: a title and a one-line summary, opened when needed. Remembered per browser.
  let {
    id,
    title,
    summary,
    open = $bindable(),
    children,
  }: {
    /** Key for remembering whether it's open. */
    id: string
    title: string
    /** What's inside, in a few words, shown beside the title. */
    summary?: Snippet
    open?: boolean
    children: Snippet
  } = $props()

  const key = untrack(() => `nova.fold.${id}`)
  if (open === undefined) {
    try {
      open = localStorage.getItem(key) === '1'
    } catch {
      open = false
    }
  }

  function toggle() {
    open = !open
    try {
      localStorage.setItem(key, open ? '1' : '0')
    } catch {
      // not remembered
    }
  }
</script>

<div class="fold">
  <button class="toggle" aria-expanded={open} onclick={toggle}>
    <span class="chevron" class:closed={!open} aria-hidden="true">▾</span>
    <span class="title">{title}</span>
    {#if summary}<span class="summary muted">{@render summary()}</span>{/if}
  </button>
  {#if open}<div class="inside">{@render children()}</div>{/if}
</div>

<style>
  .fold {
    border-top: 1px solid var(--panel-border);
    padding-top: 8px;
    margin-top: 10px;
  }
  .toggle {
    all: unset;
    cursor: pointer;
    display: flex;
    align-items: baseline;
    gap: 6px;
    width: 100%;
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
  /* The title stays on one line; a long summary gives way (ellipsis) instead. */
  .title {
    white-space: nowrap;
    flex: none;
  }
  .summary {
    font-weight: normal;
    font-size: var(--fs-label);
    margin-left: auto;
    text-align: right;
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  .inside {
    margin-top: 4px;
  }
</style>
