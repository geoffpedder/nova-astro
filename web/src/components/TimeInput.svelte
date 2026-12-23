<script lang="ts">
  import Icon from './Icon.svelte'
  import { portal } from '../lib/portal'
  import { formatTimeOfDay, parseTimeOfDay, uses12h } from '../lib/clock'

  // A time of day ("21:30") shown on NOVA's 12- or 24-hour clock. The browser's own time picker follows its
  // language instead, so this is a text box (it takes "21:30", "2130", "9:30 pm" or "9pm") with a picker beside
  // it: tap an hour, then the minutes.
  let {
    value,
    disabled = false,
    title = undefined,
    clearable = false,
    onchange,
  }: {
    value: string | null
    disabled?: boolean
    title?: string
    /** Offer Clear (for times that can be left empty). */
    clearable?: boolean
    onchange: (value: string | null) => void
  } = $props()

  let draft = $state<string | null>(null)
  const shown = $derived(draft ?? (value ? formatTimeOfDay(value) : ''))

  function commit(input: HTMLInputElement) {
    const text = input.value.trim()
    draft = null
    if (text === '') return onchange(null)
    const parsed = parseTimeOfDay(text)
    if (parsed) onchange(parsed)
    else input.value = value ? formatTimeOfDay(value) : '' // not a time: back to what it was
  }

  // ---------- The picker ----------
  let wrap = $state<HTMLElement | null>(null)
  let popup = $state<HTMLElement | null>(null)
  let open = $state(false)
  let place = $state({ left: 0, top: 0 })
  const twelve = $derived(uses12h())
  const pad = (n: number) => String(n).padStart(2, '0')
  const parts = $derived.by(() => {
    const [h, m] = (value ?? '').split(':').map(Number)
    return Number.isFinite(h) && Number.isFinite(m) ? { h, m } : null
  })
  const pm = $derived(parts ? parts.h >= 12 : true) // an empty box offers the evening first
  const hours = $derived(twelve ? [12, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11] : Array.from({ length: 24 }, (_, i) => i))
  const minutes = Array.from({ length: 12 }, (_, i) => i * 5)

  /** The 24-hour hour for a button (12-hour buttons go with AM or PM). */
  const hour24 = (h: number, afternoon = pm) => (twelve ? (h % 12) + (afternoon ? 12 : 0) : h)
  const hourOn = (h: number) => parts != null && parts.h === hour24(h)
  const set = (h: number, m: number) => onchange(`${pad(h)}:${pad(m)}`)

  function toggle() {
    if (open) return (open = false)
    const box = wrap!.getBoundingClientRect()
    const width = 232
    const height = twelve ? 196 : 232
    const below = box.bottom + 4 + height <= window.innerHeight
    place = {
      left: Math.max(4, Math.min(box.left, window.innerWidth - width - 4)),
      top: below ? box.bottom + 4 : Math.max(4, box.top - 4 - height),
    }
    open = true
  }
  function pickHour(h: number) {
    set(hour24(h), parts?.m ?? 0)
  }
  function pickMinute(m: number) {
    set(parts?.h ?? (twelve ? hour24(12) : 0), m)
    open = false
  }
  function pickHalf(afternoon: boolean) {
    if (parts) set((parts.h % 12) + (afternoon ? 12 : 0), parts.m)
    else set(afternoon ? 12 : 0, 0)
  }

  $effect(() => {
    if (!open) return
    const close = (e: PointerEvent) => {
      const t = e.target as Node
      if (!wrap?.contains(t) && !popup?.contains(t)) open = false
    }
    const key = (e: KeyboardEvent) => e.key === 'Escape' && (open = false)
    const away = () => (open = false)
    window.addEventListener('pointerdown', close, true)
    window.addEventListener('keydown', key)
    window.addEventListener('resize', away)
    window.addEventListener('scroll', away, true)
    return () => {
      window.removeEventListener('pointerdown', close, true)
      window.removeEventListener('keydown', key)
      window.removeEventListener('resize', away)
      window.removeEventListener('scroll', away, true)
    }
  })
</script>

<span class="time-wrap" bind:this={wrap}>
  <input
    class="time-input"
    type="text"
    inputmode="text"
    autocomplete="off"
    spellcheck="false"
    value={shown}
    {disabled}
    {title}
    placeholder={twelve ? 'h:mm PM' : 'hh:mm'}
    oninput={(e) => (draft = e.currentTarget.value)}
    onchange={(e) => commit(e.currentTarget)}
    onkeydown={(e) => {
      if (e.key === 'Escape') {
        draft = null
        e.currentTarget.blur()
      }
    }}
  />
  <button type="button" class="pick" {disabled} aria-label="Pick a time" aria-expanded={open} title="Pick a time" onclick={toggle}
    ><Icon name="clock" size={14} /></button
  >
</span>

{#if open}
  <div use:portal bind:this={popup} class="time-pop panel over" role="dialog" aria-label="Pick a time" style="left: {place.left}px; top: {place.top}px">
    {#if twelve}
      <div class="halves">
        <button type="button" class="secondary" class:on={!pm} onclick={() => pickHalf(false)}>AM</button>
        <button type="button" class="secondary" class:on={pm} onclick={() => pickHalf(true)}>PM</button>
      </div>
    {/if}
    <div class="label muted">Hour</div>
    <div class="grid">
      {#each hours as h (h)}
        <button type="button" class="secondary" class:on={hourOn(h)} onclick={() => pickHour(h)}>{twelve ? h : pad(h)}</button>
      {/each}
    </div>
    <div class="label muted">Minutes</div>
    <div class="grid">
      {#each minutes as m (m)}
        <button type="button" class="secondary" class:on={parts?.m === m} onclick={() => pickMinute(m)}>:{pad(m)}</button>
      {/each}
    </div>
    {#if clearable}
      <div class="foot">
        <button type="button" class="secondary" disabled={value == null} onclick={() => ((open = false), onchange(null))}>Clear</button>
      </div>
    {/if}
  </div>
{/if}

<style>
  .time-wrap {
    position: relative;
    display: inline-flex;
    align-items: center;
    width: 100%;
    min-width: 0;
  }
  .time-input {
    width: 100%;
    min-width: 0;
    padding-right: 26px;
  }
  .pick {
    position: absolute;
    right: 2px;
    top: 50%;
    transform: translateY(-50%);
    padding: 2px 4px;
    min-height: 0;
    background: transparent;
    border: none;
    color: var(--muted);
    display: flex;
  }
  .pick:hover:not(:disabled),
  .pick[aria-expanded='true'] {
    color: var(--accent);
  }
  .time-pop {
    position: fixed;
    z-index: 1000;
    width: 232px;
    padding: 8px;
    box-sizing: border-box;
  }
  .label {
    font-size: var(--fs-small);
    text-transform: uppercase;
    letter-spacing: 0.06em;
    margin: 6px 0 4px;
  }
  .halves {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 4px;
  }
  .grid {
    display: grid;
    grid-template-columns: repeat(6, minmax(0, 1fr));
    gap: 3px;
  }
  .grid button,
  .halves button {
    padding: 4px 0;
    font-family: var(--font-mono);
    font-size: var(--fs-label);
  }
  .grid button.on,
  .halves button.on {
    background: var(--accent);
    color: var(--accent-text);
    border-color: var(--accent);
  }
  .foot {
    display: flex;
    justify-content: flex-end;
    margin-top: 8px;
  }
</style>
