<script lang="ts">
  // Picks one of the templates saved on the mini PC, and looks after them: download, delete, upload.
  import { portal } from '../lib/portal'
  import { api } from '../lib/api'
  import { ask } from '../lib/confirm.svelte'
  import { describeTemplate, freeName } from '../lib/planTemplates'
  import { nova } from '../lib/state.svelte'
  import type { Sequence } from '../lib/types'

  let {
    title,
    about,
    onpick,
    onclose,
  }: {
    title: string
    /** What picking one does. */
    about: string
    onpick: (template: Sequence) => void
    onclose: () => void
  } = $props()

  const saved = $derived(nova.status?.sequencer.templates ?? [])
  let contents = $state<Record<string, string>>({})
  let problem = $state<string | null>(null)
  let note = $state<string | null>(null)
  let busy = $state(false)
  let fileInput = $state<HTMLInputElement | null>(null)

  const asked = new Set<string>()
  $effect(() => {
    for (const name of saved) {
      if (asked.has(name)) continue
      asked.add(name)
      api
        .templateLoad(name)
        .then((template) => (contents[name] = describeTemplate(template)))
        .catch(() => (contents[name] = "Couldn't read what's in it"))
    }
  })

  // Problems are said here: the page's own message would be behind the dialog.
  async function run(action: () => Promise<unknown>) {
    if (busy) return
    busy = true
    problem = note = null
    try {
      await action()
    } catch (e) {
      problem = e instanceof Error ? e.message : String(e)
    } finally {
      busy = false
    }
  }

  const pick = (name: string) => run(async () => onpick(await api.templateLoad(name)))
  const save = (name: string) => run(() => api.templateDownload(name))
  async function remove(name: string) {
    if (await ask(`Delete the template '${name}'?`, { message: 'Plans made from it stay as they are.', confirm: 'Delete', danger: true }))
      await run(async () => {
        await api.templateDelete(name)
        asked.delete(name)
      })
  }
  async function upload(e: Event) {
    const input = e.currentTarget as HTMLInputElement
    const file = input.files?.[0]
    input.value = ''
    if (!file) return
    await run(async () => {
      if (file.size > 1_000_000) throw new Error("That isn't a NOVA template file")
      const read = await api.templateParse(await file.text())
      // One of the same name stays as it is.
      const was = read.name || file.name.replace(/(\.nova-template)?\.json$/i, '')
      const name = freeName(was, await api.templates())
      await api.templateSave({ ...read, name })
      note = name === was ? `Saved as '${name}'.` : `Saved as '${name}', as there's already a '${was}'.`
    })
  }

  let dialog = $state<HTMLElement | null>(null)
  $effect(() => (dialog?.querySelector<HTMLButtonElement>('.pick') ?? dialog?.querySelector<HTMLButtonElement>('.actions button'))?.focus())
</script>

<svelte:window
  onkeydown={(e) => {
    // Not when Escape has just answered a question on top of this.
    if (e.key === 'Escape' && !e.defaultPrevented) onclose()
  }}
/>

<div use:portal class="backdrop" role="presentation" onclick={onclose}></div>
<div use:portal bind:this={dialog} class="dialog panel" role="dialog" aria-modal="true" aria-labelledby="template-title">
  <h3 id="template-title">{title}</h3>
  {#if saved.length}<p class="muted">{about}</p>{/if}
  <div class="templates">
    {#each saved as name (name)}
      <div class="template">
        <button class="pick" disabled={busy} onclick={() => pick(name)}>
          <span class="name">{name}</span>
          <span class="muted what">{contents[name] ?? '…'}</span>
        </button>
        <button class="secondary small" disabled={busy} onclick={() => save(name)} aria-label="Download {name}" title="Save this template as a file on this computer"
          >Download</button
        >
        <button class="secondary small" disabled={busy} onclick={() => remove(name)} aria-label="Delete {name}">Delete</button>
      </div>
    {:else}
      <p class="muted">No templates yet. Set up a plan's settings and frames in the Plan tab and choose File, then Save as template…</p>
    {/each}
  </div>
  {#if problem}<p class="problem" role="alert">{problem}</p>{/if}
  {#if note}<p class="muted" role="status">{note}</p>{/if}
  <div class="actions">
    <button class="secondary" disabled={busy} onclick={() => fileInput?.click()} title="A template downloaded from NOVA, here or on another computer"
      >Upload a template…</button
    >
    <button class="secondary" onclick={onclose}>Cancel</button>
  </div>
  <input bind:this={fileInput} type="file" accept=".json,application/json" hidden onchange={upload} />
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
    width: min(520px, calc(100vw - 32px));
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
  .problem {
    color: var(--danger);
  }
  .templates {
    display: grid;
    gap: 6px;
    max-height: min(420px, 50vh);
    overflow-y: auto;
  }
  .template {
    display: flex;
    align-items: center;
    gap: 6px;
    min-width: 0;
  }
  .pick {
    all: unset;
    box-sizing: border-box;
    flex: 1;
    display: grid;
    gap: 3px;
    min-width: 0;
    padding: 10px 12px;
    border: 1px solid var(--panel-border);
    border-radius: var(--radius);
    cursor: pointer;
  }
  .pick:hover,
  .pick:focus-visible {
    background: rgb(255 255 255 / 0.06);
    border-color: var(--accent);
  }
  .name {
    font-weight: 600;
    overflow-wrap: anywhere;
  }
  .what {
    font-size: var(--fs-label);
    overflow-wrap: anywhere;
  }
  .small {
    font-size: var(--fs-label);
  }
  .actions {
    display: flex;
    justify-content: space-between;
    gap: 8px;
  }
</style>
