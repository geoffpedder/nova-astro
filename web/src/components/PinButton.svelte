<script lang="ts">
  import type { Drawer } from '../lib/drawer.svelte'

  // Pins a tucked-away column open beside the page, or lets it slide away again.
  let { drawer, what }: { drawer: Drawer; what: string } = $props()
</script>

<button
  class="secondary small pin-column"
  class:on={drawer.pinned}
  aria-pressed={drawer.pinned}
  aria-label="Pin {what} open"
  title={drawer.pinned
    ? `Pinned open. Click to tuck ${what} away: point at the strip at the edge (or tap it) and it slides in`
    : `Pin: keep ${what} open beside the page`}
  onclick={() => drawer.setPinned(!drawer.pinned)}
>
  <svg viewBox="0 0 16 16" width="13" height="13" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
    <path d="M5.5 2h5M6.2 2v4.5L4 9.2h8L9.8 6.5V2M8 9.2V14" />
  </svg>
</button>

<style>
  .pin-column {
    display: inline-flex;
    align-items: center;
    padding: 4px 7px;
    color: var(--muted);
  }
  .pin-column:hover,
  .pin-column.on {
    color: var(--accent);
  }
  svg {
    transform: rotate(45deg);
    transition: transform 0.15s;
  }
  .on svg {
    transform: none;
  }
</style>
