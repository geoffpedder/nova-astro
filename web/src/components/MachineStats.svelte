<script lang="ts">
  import { clockDateTime } from '../lib/clock'
  import { api } from '../lib/api'
  import { download } from '../lib/download'
  import type { SystemStats, TerminalStatus } from '../lib/types'
  import { nova } from '../lib/state.svelte'
  import { checkNow, refreshUpdates, setDailyCheck, updates } from '../lib/updates.svelte'

  // The mini PC at a glance (CPU, memory, temperature, disks, the driver server), read every few seconds while the Mini PC tab shows.
  let { active }: { active: boolean } = $props()
  let stats = $state<SystemStats | null>(null)
  let failed = $state(false)

  $effect(() => {
    if (!active) return
    let stop = false
    const read = async () => {
      try {
        stats = await api.systemStats()
        failed = false
      } catch {
        failed = true
      }
    }
    read()
    const timer = setInterval(() => !stop && read(), 4000)
    return () => {
      stop = true
      clearInterval(timer)
    }
  })

  const gb = (bytes: number) => (bytes >= 100 * 1024 ** 3 ? (bytes / 1024 ** 3).toFixed(0) : (bytes / 1024 ** 3).toFixed(1))
  const mb = (bytes: number) => `${Math.round(bytes / 1024 ** 2)} MB`
  const level = (percent: number) => (percent >= 90 ? 'danger' : percent >= 75 ? 'warn' : 'ok')
  function uptime(seconds: number) {
    const d = Math.floor(seconds / 86400)
    const h = Math.floor((seconds % 86400) / 3600)
    const m = Math.floor((seconds % 3600) / 60)
    return d > 0 ? `${d} d ${h} h` : h > 0 ? `${h} h ${m} min` : `${m} min`
  }
  // A terminal on the mini PC (ttyd through NOVA), below the stats when opened. Only behind NOVA's password.
  let terminal = $state<TerminalStatus | null>(null)
  let terminalOpen = $state(load('nova.terminalOpen') === '1')
  let terminalTall = $state(false)
  let terminalHeight = $state(Number(load('nova.terminalHeight')) || 280)
  $effect(() => {
    if (!active) return
    api.terminal().then((t) => (terminal = t)).catch(() => (terminal = null))
  })
  function load(key: string): string | null {
    try {
      return localStorage.getItem(key)
    } catch {
      return null
    }
  }
  function keep(key: string, value: string) {
    try {
      localStorage.setItem(key, value)
    } catch {
      // just for this visit
    }
  }
  // Everything needed to look into a problem, in one zip to download (or send on): logs, nova doctor, the settings.
  let preparing = $state(false)
  let diagnosticsError = $state<string | null>(null)
  async function saveDiagnostics() {
    preparing = true
    diagnosticsError = null
    try {
      await download('/api/diagnostics', 'nova-diagnostics.zip')
    } catch (e) {
      diagnosticsError = `Couldn't prepare the diagnostics: ${e instanceof Error ? e.message : e}`
    } finally {
      preparing = false
    }
  }

  function toggleTerminal() {
    terminalOpen = !terminalOpen
    keep('nova.terminalOpen', terminalOpen ? '1' : '0')
  }
  // Its height, dragged at the box's bottom edge: remembered per browser.
  function resized(node: HTMLElement) {
    const observer = new ResizeObserver(() => {
      if (!terminalTall && node.offsetHeight > 80) {
        terminalHeight = node.offsetHeight
        keep('nova.terminalHeight', String(terminalHeight))
      }
    })
    observer.observe(node)
    return { destroy: () => observer.disconnect() }
  }
  // NOVA's version, and whether a newer release is out.
  $effect(() => {
    if (active) refreshUpdates()
  })
  const update = $derived(updates.status)
  const checkedAt = (iso: string | null) =>
    iso ? clockDateTime(iso) : null
  const memPercent = $derived(stats?.memoryUsedBytes != null && stats.memoryTotalBytes ? (100 * stats.memoryUsedBytes) / stats.memoryTotalBytes : null)
</script>

<div class="panel machine">
  <div class="head">
    <h2>Mini PC</h2>
    {#if stats}<span class="muted small">{stats.host}{stats.uptimeSeconds != null ? `, up ${uptime(stats.uptimeSeconds)}` : ''}</span>{/if}
    <span class="gap"></span>
    {#if terminalOpen && terminal?.available}
      <button class="secondary small-button" onclick={() => (terminalTall = !terminalTall)} aria-pressed={terminalTall}
        title={terminalTall ? 'Back to its own size' : 'Taller'}>{terminalTall ? '⤡' : '⤢'}</button>
    {/if}
    <button class="secondary small-button" disabled={preparing} onclick={saveDiagnostics}
      title="One zip to look into a problem, or to send with a bug report: the logs (NOVA's, the drivers', the USB messages), nova doctor, the system and NOVA's settings. Passwords, tokens and your sites' coordinates are left out."
      >{preparing ? 'Preparing…' : 'Diagnostics'}</button
    >
    <button class="secondary small-button" class:on={terminalOpen} aria-pressed={terminalOpen} onclick={toggleTerminal}
      title="A terminal on the mini PC: run commands (nova doctor, journalctl…) as NOVA's user">Terminal</button>
  </div>
  {#if diagnosticsError}<p class="small bad">{diagnosticsError}</p>{/if}
  {#if terminalOpen}
    {#if terminal?.available}
      <div class="terminal" class:tall={terminalTall} style:height={terminalTall ? '70vh' : `${terminalHeight}px`} use:resized>
        <iframe src="/terminal/" title="Terminal on the mini PC"></iframe>
      </div>
    {:else}
      <p class="muted small">{terminal?.problem ?? 'Checking the terminal…'}</p>
    {/if}
  {/if}
  {#if update}
    <div class="version">
      <span class="mono"><span class="label">NOVA</span> {update.devBuild ? 'built from source' : update.installed}</span>
      {#if update.available && update.latest}
        <button class="link" onclick={() => (updates.open = true)} title="What's new, and how to update">{update.latest.version} is out</button>
      {:else if update.devBuild}
        {#if update.latest}<button class="link" onclick={() => (updates.open = true)} title="Its release notes">latest release {update.latest.version}</button>{/if}
      {:else if update.latest && !update.problem}
        <span class="muted small">up to date</span>
      {/if}
      {#if update.installing || updates.updating}
        <span class="small">updating to {update.installing ?? updates.updating}…</span>
      {:else if update.available && update.latest && update.canInstall}
        <button class="small-button" onclick={() => (updates.open = true)} title="What's new in {update.latest.version}, and the Update button">Update…</button>
      {/if}
    </div>
    <!-- Its own line, so it's clear these are about NOVA's releases. -->
    <div class="version updates-line">
      <span class="label">Updates</span>
      <button class="secondary small-button" disabled={updates.checking} onclick={checkNow} title="Ask GitHub now whether a newer NOVA release is out">{updates.checking ? 'Checking…' : 'Check for updates'}</button>
      <label class="check small" title="Once a day the mini PC asks GitHub whether a newer release is out. Nothing about this install is sent. It only tells you: updating is still up to you">
        <input type="checkbox" checked={update.enabled} onchange={(e) => setDailyCheck(e.currentTarget.checked)} /> check daily
      </label>
      {#if update.problem}
        <span class="muted small" title={update.problem}>couldn't reach GitHub</span>
      {:else if update.checkedUtc}
        <span class="muted small">last checked {checkedAt(update.checkedUtc)}</span>
      {/if}
    </div>
  {/if}
  {#if stats}
    <div class="rows mono">
      {#if nova.status?.backend}
        <!-- Beside the CPU line rather than a line of its own. -->
        <span class="label drivers-label">Drivers</span>
        <span class="drivers" title="Where NOVA talks to the equipment drivers">{nova.status.backend}{nova.status.serverConnected ? '' : ', offline'}</span>
      {/if}
      <span class="label">CPU</span>
      {#if stats.cpuPercent != null}
        <span class="bar"><span class={level(stats.cpuPercent)} style:width="{stats.cpuPercent}%"></span></span>
        <span>{stats.cpuPercent.toFixed(0)}% of {stats.cores} cores{stats.load != null ? `, load ${stats.load.toFixed(2)}` : ''}{stats.cpuTemperature != null ? `, ${stats.cpuTemperature.toFixed(0)} °C` : ''}</span>
      {:else}
        <span class="bar"></span><span class="muted">{stats.cores} cores (usage shown on the mini PC's Linux)</span>
      {/if}

      <span class="label">Memory</span>
      {#if memPercent != null}
        <span class="bar"><span class={level(memPercent)} style:width="{memPercent}%"></span></span>
        <span class="span">{gb(stats.memoryUsedBytes!)} of {gb(stats.memoryTotalBytes!)} GB used ({memPercent.toFixed(0)}%), NOVA {mb(stats.novaMemoryBytes)}</span>
      {:else}
        <span class="bar"></span><span class="span">{stats.memoryTotalBytes ? `${gb(stats.memoryTotalBytes)} GB, ` : ''}NOVA {mb(stats.novaMemoryBytes)}</span>
      {/if}

      {#each stats.disks as disk (disk.label)}
        {@const used = disk.totalBytes > 0 ? (100 * (disk.totalBytes - disk.freeBytes)) / disk.totalBytes : 0}
        <span class="label" title={disk.path}>{disk.label}</span>
        <span class="bar"><span class={level(used)} style:width="{used}%"></span></span>
        <span class="span" title={disk.path}>{gb(disk.freeBytes)} GB free of {gb(disk.totalBytes)} GB</span>
      {/each}
    </div>
  {:else}
    <p class="muted small">{failed ? "Couldn't read the mini PC's stats." : 'Reading…'}</p>
  {/if}
</div>

<style>
  .machine {
    display: flex;
    flex-direction: column;
    gap: 6px;
  }
  .head {
    display: flex;
    align-items: baseline;
    gap: 12px;
  }
  .gap {
    flex: 1;
  }
  .version {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    gap: 4px 10px;
    margin-bottom: 6px;
    font-size: var(--fs-body);
  }
  .version .label {
    color: var(--muted);
    margin-right: 6px;
  }
  .version .check {
    display: flex;
    align-items: center;
    gap: 5px;
  }
  .version:has(+ .updates-line) {
    margin-bottom: 2px;
  }
  .small-button {
    font-size: var(--fs-label);
    padding: 2px 10px;
  }
  .bad {
    color: var(--danger);
    margin: 4px 0 0;
  }
  .small-button.on {
    color: var(--accent);
    border-color: var(--accent);
  }
  /* The terminal: its height dragged at the bottom edge. */
  .terminal {
    resize: vertical;
    overflow: hidden;
    min-height: 120px;
    max-height: 85vh;
    border: 1px solid var(--panel-border);
    border-radius: var(--radius);
    background: #141414;
  }
  .terminal.tall {
    resize: none;
  }
  .terminal iframe {
    display: block;
    width: 100%;
    height: 100%;
    border: 0;
  }
  :global(:root[data-theme='night']) .terminal iframe {
    filter: grayscale(1) sepia(1) saturate(6) hue-rotate(-50deg) brightness(0.8);
  }
  .small {
    font-size: var(--fs-label);
    margin: 0;
  }
  .rows {
    display: grid;
    grid-template-columns: auto minmax(60px, 160px) 1fr auto auto;
    gap: 4px 10px;
    align-items: center;
    font-size: var(--fs-label);
  }
  /* The driver server takes the end of the CPU line; the other lines run on under it. */
  .drivers-label {
    grid-row: 1;
    grid-column: 4;
    padding-left: 12px;
  }
  .drivers {
    grid-row: 1;
    grid-column: 5;
  }
  .span {
    grid-column: span 3;
  }
  .label {
    color: var(--muted);
  }
  .bar {
    height: 6px;
    background: var(--input);
    border-radius: var(--radius);
    overflow: hidden;
  }
  .bar > span {
    display: block;
    height: 100%;
    transition: width 0.6s ease;
  }
  .bar .ok {
    background: var(--ok);
  }
  .bar .warn {
    background: var(--warn);
  }
  .bar .danger {
    background: var(--danger);
  }
  @media (max-width: 600px) {
    .rows {
      grid-template-columns: auto 1fr;
    }
    .drivers-label,
    .drivers,
    .span {
      grid-row: auto;
      grid-column: auto;
      padding-left: 0;
    }
    .drivers-label,
    .drivers {
      order: 1; /* a line of its own at the end */
    }
    .rows .bar {
      display: none;
    }
  }
</style>
