<script lang="ts">
  import { formatTimeOfDay, parseTimeOfDay, uses12h } from '../lib/clock'

  // A time of day ("21:30") shown on NOVA's 12- or 24-hour clock. The browser's own time picker follows its
  // language instead, so this is a text box: it takes "21:30", "2130", "9:30 pm" or "9pm".
  let {
    value,
    disabled = false,
    title = undefined,
    onchange,
  }: { value: string | null; disabled?: boolean; title?: string; onchange: (value: string | null) => void } = $props()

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
</script>

<input
  class="time-input"
  type="text"
  inputmode="text"
  autocomplete="off"
  spellcheck="false"
  value={shown}
  {disabled}
  {title}
  placeholder={uses12h() ? 'h:mm PM' : 'hh:mm'}
  oninput={(e) => (draft = e.currentTarget.value)}
  onchange={(e) => commit(e.currentTarget)}
  onkeydown={(e) => {
    if (e.key === 'Escape') {
      draft = null
      e.currentTarget.blur()
    }
  }}
/>
