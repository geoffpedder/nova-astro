<script lang="ts">
  import Info from './Info.svelte'
  import { ask } from '../lib/confirm.svelte'
  import { api } from '../lib/api'
  import { act, nick, nova } from '../lib/state.svelte'
  import { reveal } from '../lib/reveal.svelte'

  /** The imaging camera, edited by default; any other camera (e.g. the guide camera) can be picked. */
  let { defaultCamera, binning = 1, title = 'Optics', imaging = true }: { defaultCamera: string | null; binning?: number; title?: string; imaging?: boolean } =
    $props()

  const NewPreset = '\u0000new'
  const AddCamera = '\u0000add'

  let open = $state(false)
  // The setup guide's "Set the optics" button.
  $effect(() => {
    if (reveal.part !== 'optics' || !imaging) return
    reveal.part = null
    open = true
  })
  let chosenCamera = $state<string | null>(null)
  // The preset being edited: an existing name, or NewPreset.
  let editing = $state<string | null>(null)
  let label = $state('')
  let focalLength = $state<number | null>(null)
  let aperture = $state<number | null>(null)
  let loadedKey = $state<string | null>(null)

  const cameras = $derived(nova.status?.optics ?? [])
  // The default only if NOVA knows it (with nothing here, the camera chosen in Equipment may be one it's never seen).
  const camera = $derived(
    chosenCamera ?? (cameras.some((c) => c.camera === defaultCamera) ? defaultCamera : null) ?? cameras[0]?.camera ?? null,
  )
  const info = $derived(cameras.find((c) => c.camera === camera) ?? null)
  const presets = $derived(info?.presets ?? [])
  const isImagingCamera = $derived(imaging && camera === defaultCamera)
  const target = $derived(editing ?? info?.activePreset ?? (presets.length === 0 ? NewPreset : null))
  const existing = $derived(presets.find((p) => p.name === target) ?? null)
  const sharedWith = $derived((existing?.usedBy ?? []).map(nick).join(', '))

  // Load the fields when the camera or preset being shown changes; leave them alone while typing.
  $effect(() => {
    const key = `${camera}|${target}`
    if (key === loadedKey) return
    loadedKey = key
    label = existing?.name ?? ''
    focalLength = existing?.focalLength ?? null
    aperture = existing?.aperture ?? null
  })

  // ---- The camera itself: its sensor (typed in until it connects) and the gain and offset it connects with ----
  let adding = $state(false)
  let newCamera = $state('')
  let sensorWidth = $state<number | null>(null)
  let sensorHeight = $state<number | null>(null)
  let pixelSize = $state<number | null>(null)
  let gain = $state<number | null>(null)
  let offset = $state<number | null>(null)
  let loadedCamera = $state<string | null>(null)
  // Load when the camera or its saved values change (after a save, or when it connects); leave them while typing.
  $effect(() => {
    const key = JSON.stringify([camera, info?.sensorWidth, info?.sensorHeight, info?.pixelSize, info?.defaultGain, info?.defaultOffset])
    if (key === loadedCamera) return
    loadedCamera = key
    sensorWidth = info?.sensorWidth ?? null
    sensorHeight = info?.sensorHeight ?? null
    pixelSize = info?.pixelSize ?? null
    gain = info?.defaultGain ?? null
    offset = info?.defaultOffset ?? null
  })
  const sensorValid = $derived(!!sensorWidth && !!sensorHeight && !!pixelSize && sensorWidth >= 16 && sensorHeight >= 16 && pixelSize >= 0.5)
  const sensorChanged = $derived(
    sensorWidth !== (info?.sensorWidth ?? null) || sensorHeight !== (info?.sensorHeight ?? null) || pixelSize !== (info?.pixelSize ?? null),
  )
  const gainChanged = $derived(gain !== (info?.defaultGain ?? null) || offset !== (info?.defaultOffset ?? null))
  const sensorText = $derived(
    info?.sensorWidth && info?.sensorHeight ? `${info.sensorWidth} × ${info.sensorHeight} px` : null,
  )

  function startAdding() {
    adding = true
    newCamera = ''
  }

  async function addCamera() {
    const name = newCamera.trim()
    if (!name) return
    if (await act(() => api.addCamera(name))) {
      adding = false
      chooseCamera(name)
    }
  }

  async function forgetCamera() {
    if (!camera || info?.present) return
    if (!(await ask(`Forget ${nick(camera)}?`, { message: 'Its preset choice, sensor and gain are forgotten. The presets stay, for other cameras.', confirm: 'Forget', danger: true })))
      return
    if (await act(() => api.forgetCamera(camera!))) chosenCamera = null
  }

  function saveSensor() {
    if (camera && sensorValid) act(() => api.cameraSensor(camera!, sensorWidth!, sensorHeight!, pixelSize!))
  }

  function saveGain() {
    if (camera) act(() => api.cameraDefaults(camera!, gain ?? null, offset ?? null))
  }

  const ratio = $derived(focalLength && aperture ? focalLength / aperture : null)
  const scale = $derived(focalLength && info?.pixelSize ? (206.265 * info.pixelSize) / focalLength : null)
  const unsaved = $derived(
    !existing || label.trim() !== existing.name || focalLength !== existing.focalLength || aperture !== existing.aperture,
  )
  // The optics in one line. The guide scope leaves out its preset's name to fit; the tooltip has the lot.
  const optics = $derived(
    info?.activePreset
      ? `${info.focalLength} mm f/${info.focalRatio?.toFixed(1)}` +
          (info.imageScale ? `, ${(info.imageScale * (isImagingCamera ? binning : 1)).toFixed(2)}″/px` : '')
      : '',
  )
  const fullSummary = $derived(info?.activePreset ? `${info.activePreset}: ${optics}` : 'not set')
  const summary = $derived(info?.activePreset ? (imaging ? fullSummary : optics) : 'not set')

  function chooseCamera(name: string) {
    if (name === AddCamera) {
      startAdding()
      return
    }
    chosenCamera = name
    editing = null
  }

  function choosePreset(value: string) {
    if (value === NewPreset) {
      editing = NewPreset
      return
    }
    editing = null
    // Picking a preset makes it the one in use (and sends it to the driver if connected).
    if (camera) act(() => api.selectOptics(camera, value))
  }

  async function save() {
    if (!camera || !focalLength || !aperture || !label.trim()) return
    const originalName = existing ? existing.name : undefined
    if (await act(() => api.setOptics(camera, label.trim(), focalLength!, aperture!, originalName))) editing = null
  }

  async function remove() {
    if (!camera || !existing) return
    const message = sharedWith ? `It's also used by ${sharedWith}, which will have no optics until you pick another.` : undefined
    if (!(await ask(`Delete the optics preset "${existing.name}"?`, { message, confirm: 'Delete', danger: true }))) return
    if (await act(() => api.deleteOptics(camera, existing!.name))) editing = null
  }
</script>

<div class="optics">
  <button class="toggle" aria-expanded={open} onclick={() => (open = !open)}>
    <span class="chevron" class:closed={!open} aria-hidden="true">▾</span>
    {title} <span class="muted summary" title={fullSummary}>{summary}</span>
  </button>

  {#if open}
    {#if adding || cameras.length === 0}
      <div class="add">
        <label class="wide">
          {cameras.length === 0 ? 'No cameras yet: add one by name to set it up before it connects' : 'Add a camera'}
          <input type="text" maxlength="100" placeholder="e.g. ZWO CCD ASI2600MC Pro" bind:value={newCamera}
            onkeydown={(e) => e.key === 'Enter' && addCamera()} />
        </label>
        <div class="row actions">
          <button disabled={!newCamera.trim()} onclick={addCamera}>Add</button>
          {#if cameras.length > 0}<button class="secondary" onclick={() => (adding = false)}>Cancel</button>{/if}
        </div>
        <p class="hint"><Info>The name its driver gives it, which Equipment shows once it's plugged in. What the camera reports when it
          first connects replaces anything typed in here.</Info></p>
      </div>
    {:else}
      <label class="wide">
        For
        <select value={camera} onchange={(e) => chooseCamera(e.currentTarget.value)}>
          {#each cameras as c (c.camera)}
            <option value={c.camera}
              >{nick(c.camera)}{c.camera === nova.status?.camera?.name ? ' (imaging)' : ''}{c.present ? '' : ' (away)'}</option
            >
          {/each}
          <option value={AddCamera}>+ Add a camera…</option>
        </select>
      </label>
    {/if}

    <label class="wide">
      <span>Preset <Info>The preset marked ✓ is sent to the driver whenever this camera connects (also when PHD2 connects it).
        Presets are shared by every camera: pick the same one for a camera on the same telescope.</Info></span>
      <select value={target ?? ''} onchange={(e) => choosePreset(e.currentTarget.value)} title="Picking a preset makes it the one in use">
        {#each presets as p (p.name)}
          <option value={p.name}
            >{p.name}{p.name === info?.activePreset ? ' ✓' : ''} — {p.focalLength} mm f/{p.focalRatio.toFixed(1)}{p.usedBy?.length
              ? ` (also ${p.usedBy.map(nick).join(', ')})`
              : ''}</option
          >
        {/each}
        <option value={NewPreset}>+ New preset…</option>
      </select>
    </label>

    <div class="fields">
      <label class="name">Label<input type="text" maxlength="60" placeholder="e.g. RedCat 51 + 0.8× reducer" bind:value={label} /></label>
      <label>Focal length (mm)<input type="number" min="1" step="1" bind:value={focalLength} /></label>
      <label>Aperture (mm)<input type="number" min="1" step="1" bind:value={aperture} /></label>
    </div>

    <p class="muted derived mono">
      {ratio ? `f/${ratio.toFixed(1)}` : 'f/—'},
      {info?.pixelSize ? `${info.pixelSize} µm pixels` : 'pixel size not known yet'}{#if scale},
        {scale.toFixed(2)}″/px{#if isImagingCamera && binning > 1} ({(scale * binning).toFixed(2)}″/px at {binning}×{binning}){/if}{/if}
    </p>

    <div class="row actions">
      <button disabled={!camera || !label.trim() || !focalLength || !aperture || !unsaved} onclick={save}>
        {existing ? 'Save changes' : 'Add preset'}
      </button>
      {#if existing}<button class="secondary" onclick={remove}>Delete</button>{/if}
    </div>
    {#if existing && sharedWith}
      <p class="muted hint">Shared with {sharedWith}: changes apply there too.</p>
    {/if}

    {#if info && !adding}
      <h4 class="sub">Sensor
        <Info>{#if info.connected}This camera's driver doesn't report its sensor (DSLRs and mirrorless cameras don't), and won't take a
          frame without one: NOVA gives it this. Find the size in pixels and the pixel size on the maker's page.{:else}{sensorText
            ? 'As last seen, or typed in.'
            : "Type it in from the maker's page, for framing and the image scale."} When the camera connects, what it reports is used
          (a DSLR's driver doesn't report one, so it's given this).{/if}</Info></h4>
      {#if info.connected && info.sensorFromCamera}
        <p class="muted derived mono">{sensorText ?? 'size not reported'}{info.pixelSize ? `, ${info.pixelSize} µm pixels` : ''} (from the camera)</p>
      {:else}
        <div class="fields three">
          <label>Width (px)<input type="number" min="16" step="1" bind:value={sensorWidth} /></label>
          <label>Height (px)<input type="number" min="16" step="1" bind:value={sensorHeight} /></label>
          <label>Pixel size (µm)<input type="number" min="0.5" step="0.01" bind:value={pixelSize} /></label>
        </div>
        <div class="row actions">
          <button class="secondary" disabled={!sensorValid || !sensorChanged} onclick={saveSensor}>Save sensor</button>
        </div>
      {/if}

      {#if !info.connected}
        <h4 class="sub">When it connects
          <Info>{info.builtInDefaults ? "NOVA's own for a ZWO camera until you choose. " : ''}Set on the camera every time it
            connects; empty leaves the driver's own.</Info></h4>
        <div class="fields">
          <label>Gain<input type="number" min="0" step="1" bind:value={gain} placeholder="driver's" /></label>
          <label>Offset<input type="number" min="0" step="1" bind:value={offset} placeholder="driver's" /></label>
        </div>
        <div class="row actions">
          <button class="secondary" disabled={!gainChanged} onclick={saveGain}>Save gain and offset</button>
        </div>
      {/if}

      {#if !info.present}
        <div class="row actions"><button class="link" onclick={forgetCamera}>Forget {nick(camera)}</button></div>
      {/if}
    {/if}
  {/if}
</div>

<style>
  /* Spaced like the folds above it (Fold.svelte), so a column of folded sections lines up evenly. */
  .optics {
    border-top: 1px solid var(--panel-border);
    padding-top: 8px;
    margin: 10px 0 8px;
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
    white-space: nowrap;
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
  .summary {
    font-weight: 400;
    font-size: var(--fs-label);
    margin-left: auto;
    text-align: right;
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  label {
    display: grid;
    gap: 2px;
    font-size: var(--fs-label);
    color: var(--muted);
  }
  label input,
  label select {
    width: 100%;
    color: var(--text);
  }
  .wide {
    margin-top: 8px;
  }
  .fields {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 8px;
    margin-top: 8px;
  }
  .fields .name {
    grid-column: 1 / -1;
  }
  .fields.three {
    grid-template-columns: 1fr 1fr 1fr;
  }
  .link {
    all: unset;
    cursor: pointer;
    text-decoration: underline;
    font-size: var(--fs-label);
    color: var(--muted);
  }
  .sub {
    margin: 14px 0 0;
    font-size: var(--fs-label);
    font-weight: 600;
  }
  .derived {
    margin: 6px 0 0;
    font-size: var(--fs-label);
  }
  .actions {
    margin-top: 8px;
  }
  .hint {
    margin: 6px 0 0;
    font-size: var(--fs-small);
  }
</style>
