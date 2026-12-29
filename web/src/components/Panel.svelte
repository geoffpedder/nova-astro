<script module lang="ts">
  /** Equipment kinds with their own colour (see --kind-* in app.css). */
  export type PanelKind = 'mount' | 'camera' | 'focuser' | 'filterwheel' | 'rotator' | 'guider' | 'flatpanel' | 'powerbox' | 'observatory'
</script>

<script lang="ts">
  import { tick, untrack, type Snippet } from 'svelte'
  import { reveal } from '../lib/reveal.svelte'
  import { getPanelHost } from '../lib/panelHost'
  import { mainView } from '../lib/inbox.svelte'
  import KindBadge from './KindBadge.svelte'

  let {
    id,
    title,
    kind,
    badge,
    compactBadge = true,
    follows,
    children,
  }: {
    /** Key for remembering collapsed state. */
    id: string
    /**
     * The tabs this panel is open for: it opens when one of them is shown and folds for the others. Opening or folding
     * it by hand is remembered for that tab. Without it, the panel stays as it was left.
     */
    follows?: (typeof mainView)['view'][]
    title: string
    kind?: PanelKind
    /** Shown in the header even when collapsed, e.g. a status badge. */
    badge?: Snippet
    /** Off for panels whose status box already says it: in the compact layout the badge is then left out. */
    compactBadge?: boolean
    children: Snippet
  } = $props()

  // Inside a layout that holds panels in its own containers (the compact layout): no header or box of its own.
  const host = getPanelHost()

  // Folded or not: for a panel that follows the tabs, per tab (what you chose there, else whether it's one of its
  // tabs); otherwise one state for all of them.
  const storageKey = $derived(follows ? `nova.panel.${id}.${mainView.view}.collapsed` : `nova.panel.${id}.collapsed`)
  let collapsed = $state(untrack(() => !host && load()))
  $effect(() => {
    void storageKey
    if (!host) collapsed = untrack(load)
  })

  function load(): boolean {
    try {
      const saved = localStorage.getItem(storageKey)
      if (saved !== null) return saved === '1'
    } catch {
      // storage unavailable: the default
    }
    return follows ? !follows.includes(mainView.view) : false
  }

  function toggle() {
    setCollapsed(!collapsed)
  }

  function setCollapsed(value: boolean) {
    collapsed = value
    try {
      localStorage.setItem(storageKey, collapsed ? '1' : '0')
    } catch {
      // storage unavailable; state just won't persist
    }
  }

  // The setup guide pointing here: open, scroll into view and flash.
  let section = $state<HTMLElement>()
  let flash = $state(false)
  $effect(() => {
    if (reveal.panel !== id) return
    reveal.panel = null
    if (host) {
      host.show(id)
      flash = true
      setTimeout(() => (flash = false), 1600)
      return
    }
    untrack(() => setCollapsed(false))
    tick().then(() => {
      section?.scrollIntoView({ behavior: 'smooth', block: 'start' })
      flash = true
      setTimeout(() => (flash = false), 1600)
    })
  })
</script>

{#if host}
  <section bind:this={section} class="hosted" class:flash style:--kind={kind ? `var(--kind-${kind})` : undefined} aria-label={title}>
    {#if badge && compactBadge}<div class="hosted-badge">{@render badge()}</div>{/if}
    {@render children()}
  </section>
{:else}
  <section bind:this={section} class="panel" class:flash class:tinted={kind} style:--kind={kind ? `var(--kind-${kind})` : undefined} class:collapsed>
    <h2>
      <button class="toggle" aria-expanded={!collapsed} onclick={toggle}>
        <span class="chevron" aria-hidden="true">▾</span>
        {#if kind}<KindBadge {kind} size={20} />{/if}
        {title}
      </button>
      {@render badge?.()}
    </h2>
    {#if !collapsed}
      <div class="body">{@render children()}</div>
    {/if}
  </section>
{/if}

<style>
  /* A kind of equipment: its icon badge in the title, and a light tint of its colour, so where one panel ends and the
     next begins is clear. */
  .tinted {
    background: color-mix(in srgb, var(--panel) 91%, var(--kind) 9%);
  }
  h2 {
    margin: 0;
  }
  .body {
    margin-top: 10px;
  }
  .toggle {
    all: unset;
    cursor: pointer;
    display: inline-flex;
    align-items: center;
    gap: 6px;
    flex: 1;
    color: inherit;
  }
  .toggle:focus-visible {
    outline: 2px solid var(--accent);
    outline-offset: 2px;
    border-radius: var(--radius);
  }
  .chevron {
    display: inline-block;
    transition: transform 0.15s;
    font-size: var(--fs-tiny);
  }
  .collapsed .chevron {
    transform: rotate(-90deg);
  }
  /* Laid out as the box's body is, so a panel looks the same inside either layout. */
  .hosted {
    display: block;
    border-radius: var(--radius);
  }
  .hosted-badge {
    display: flex;
    gap: 6px;
    flex-wrap: wrap;
    margin-bottom: 10px;
  }
  .flash {
    animation: flash 1.6s ease-out;
  }
  @keyframes flash {
    from {
      box-shadow: 0 0 0 2px var(--accent);
    }
    to {
      box-shadow: 0 0 0 2px transparent;
    }
  }
</style>
