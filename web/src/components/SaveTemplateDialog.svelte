<script lang="ts">
  // Names a template made from the plan on screen, and picks whose frames it takes.
  import { untrack } from 'svelte'
  import { portal } from '../lib/portal'
  import { api } from '../lib/api'
  import { ask } from '../lib/confirm.svelte'
  import type { Sequence } from '../lib/types'

  let {
    plan,
    name: suggested,
    onsaved,
    onclose,
  }: {
    plan: Sequence
    /** The template this plan was started from, if any. */
    name: string
    onsaved: (name: string) => void
    onclose: () => void
  } = $props()

  const targets = $derived(plan.targets ?? [])
  let name = $state(untrack(() => suggested))
  let target = $state(0)
  let problem = $state<string | null>(null)
  let busy = $state(false)

  async function save(e: SubmitEvent) {
    e.preventDefault()
    const wanted = name.trim()
    if (!wanted || busy) return
    busy = true
    problem = null
    try {
      const existing = (await api.templates()).find((n) => n.toLowerCase() === wanted.toLowerCase())
      if (
        existing &&
        !(await ask(`Replace the template '${existing}'?`, { message: 'Plans made from it stay as they are.', confirm: 'Replace' }))
      )
        return
      await api.templateSave({ ...plan, name: wanted }, target, existing != null)
      onsaved(existing ?? wanted)
    } catch (e) {
      problem = e instanceof Error ? e.message : String(e)
    } finally {
      busy = false
    }
  }

  let input = $state<HTMLInputElement | null>(null)
  $effect(() => input?.focus())
</script>

<svelte:window
  onkeydown={(e) => {
    if (e.key === 'Escape' && !e.defaultPrevented) onclose()
  }}
/>

<div use:portal class="backdrop" role="presentation" onclick={onclose}></div>
<div use:portal class="dialog panel" role="dialog" aria-modal="true" aria-labelledby="save-template-title">
  <form onsubmit={save}>
    <h3 id="save-template-title">Save as template</h3>
    <label>
      Name
      <input bind:this={input} bind:value={name} maxlength="80" placeholder="e.g. LRGB broadband" />
    </label>
    {#if targets.length > 1}
      <label>
        Frames from
        <select bind:value={target}>
          {#each targets as t, i (i)}<option value={i}>{t.target?.name || `Target ${i + 1}`}</option>{/each}
        </select>
      </label>
    {/if}
    <p class="muted">
      Keeps the plan's settings and the target's frames, minimum altitude and live stacking. The target itself and its start and stop times aren't
      saved.
    </p>
    {#if problem}<p class="problem" role="alert">{problem}</p>{/if}
    <div class="actions">
      <button type="button" class="secondary" onclick={onclose}>Cancel</button>
      <button type="submit" disabled={!name.trim() || busy}>Save</button>
    </div>
  </form>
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
    width: min(420px, calc(100vw - 32px));
    padding: 16px;
    box-shadow: 0 12px 32px rgb(0 0 0 / 0.45);
  }
  form {
    display: grid;
    gap: 12px;
  }
  h3 {
    margin: 0;
    font-size: 16px;
  }
  p {
    margin: 0;
    font-size: var(--fs-body);
  }
  label {
    display: grid;
    gap: 4px;
    font-size: var(--fs-label);
    color: var(--muted);
  }
  .problem {
    color: var(--danger);
  }
  .actions {
    display: flex;
    justify-content: flex-end;
    gap: 8px;
  }
</style>
