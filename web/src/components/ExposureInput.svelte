<script lang="ts">
  import { exposureText, parseExposure } from '../lib/exposure.svelte'
  import { portal } from '../lib/portal'
  import type { ExposurePreset } from '../lib/types'

  /**
   * An exposure time box: type seconds (5, 0.5) or a shutter speed (1/250), or pick one of the usual times from the
   * pop-up that opens under it. A DSLR's own shutter speeds under 1 s are offered there too, when NOVA has them.
   */
  let {
    value = $bindable(),
    speeds = null,
    disabled = false,
    class: className = '',
    ariaLabel = 'Exposure (seconds, or a shutter speed such as 1/250)',
    title = 'Exposure in seconds (5, 0.5) or as a shutter speed (1/250)',
  }: {
    value: number
    speeds?: ExposurePreset[] | null
    disabled?: boolean
    class?: string
    ariaLabel?: string
    title?: string
  } = $props()

  const presets = [1, 2, 5, 10, 15, 30, 60, 90, 120, 180, 240, 300, 600]

  let input: HTMLInputElement | undefined = $state()
  let menu: HTMLDivElement | undefined = $state()
  let open = $state(false)
  let at = $state({ left: 0, top: 0, above: false })

  function show() {
    if (disabled || !input) return
    const r = input.getBoundingClientRect()
    const above = r.bottom + 240 > innerHeight && r.top > 240
    at = { left: Math.min(r.left, innerWidth - 248), top: above ? r.top - 4 : r.bottom + 4, above }
    open = true
  }

  function pick(seconds: number) {
    value = seconds
    open = false
  }

  function commit() {
    if (!input) return
    const seconds = parseExposure(input.value, speeds)
    if (seconds != null) value = seconds
    input.value = exposureText(value, speeds)
  }

  function outside(e: PointerEvent) {
    if (open && !input?.contains(e.target as Node) && !menu?.contains(e.target as Node)) open = false
  }
</script>

<svelte:window onpointerdown={outside} onresize={() => (open = false)} onscrollcapture={(e) => !menu?.contains(e.target as Node) && (open = false)} />

<input
  bind:this={input}
  class="mono {className}"
  type="text"
  inputmode="decimal"
  autocomplete="off"
  value={exposureText(value, speeds)}
  {disabled}
  aria-label={ariaLabel}
  role="combobox"
  aria-haspopup="listbox"
  aria-expanded={open}
  aria-controls="exposure-presets"
  {title}
  onfocus={show}
  onclick={show}
  onchange={commit}
  onkeydown={(e) => {
    if (e.key === 'Escape' || e.key === 'Tab') open = false
    else if (e.key === 'Enter') {
      commit()
      open = false
    } else if (e.key === 'ArrowDown') show()
  }}
/>

{#if open}
  <div
    bind:this={menu}
    use:portal
    id="exposure-presets"
    class="exposure-presets"
    class:above={at.above}
    style:left="{at.left}px"
    style:top="{at.top}px"
    role="listbox"
    aria-label="Exposure presets"
  >
    <div class="grid">
      {#each presets as p (p)}
        <button type="button" role="option" aria-selected={value === p} class:on={value === p} onclick={() => pick(p)}>
          {p < 60 ? `${p} s` : p % 60 === 0 ? `${p / 60} min` : `${p} s`}
        </button>
      {/each}
    </div>
    {#if speeds?.length}
      <div class="label muted">The camera's shutter speeds</div>
      <div class="grid short">
        {#each speeds as p (p.seconds)}
          {@const on = Math.abs(value - p.seconds) < 1e-6}
          <button type="button" role="option" aria-selected={on} class:on onclick={() => pick(p.seconds)}>{p.label}</button>
        {/each}
      </div>
    {/if}
    <div class="hint muted">Or type seconds, or a speed like 1/250</div>
  </div>
{/if}

<style>
  .exposure-presets {
    position: fixed;
    z-index: 60;
    width: 240px;
    padding: 6px;
    display: grid;
    gap: 6px;
    background: var(--panel);
    border: 1px solid var(--cut-line, var(--panel-border));
    border-radius: var(--radius);
    box-shadow: 0 12px 32px rgb(0 0 0 / 0.5);
  }
  .exposure-presets.above {
    transform: translateY(-100%);
  }
  .grid {
    display: grid;
    grid-template-columns: repeat(4, 1fr);
    gap: 3px;
  }
  .grid.short {
    max-height: 120px;
    overflow-y: auto;
  }
  .grid button {
    all: unset;
    padding: 5px 0;
    text-align: center;
    border-radius: var(--radius);
    background: var(--input);
    color: var(--text);
    font: 12px var(--font-mono);
    white-space: nowrap;
    cursor: pointer;
    border: 1px solid transparent;
  }
  .grid button:hover {
    background: var(--button);
  }
  .grid button.on {
    border-color: var(--accent);
    color: var(--accent);
  }
  .label,
  .hint {
    font-size: var(--fs-small);
    padding: 0 2px;
  }
</style>
