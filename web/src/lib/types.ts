// Mirrors the C# records in src/Nova.Server/Services (serialized camelCase, enums as strings).

export type DeviceKind =
  | 'Camera' | 'Mount' | 'Focuser' | 'FilterWheel' | 'Rotator' | 'Guider' | 'Dome' | 'Weather' | 'FlatPanel' | 'Other'
export type CameraState = 'Idle' | 'Exposing' | 'Downloading' | 'Error'
export type MountState = 'Idle' | 'Tracking' | 'Slewing' | 'Parking' | 'Parked' | 'Error'
export interface NetworkInterfaceInfo {
  name: string
  kind: 'wifi' | 'wired'
  /** Wi-Fi: 'client' (joined a network) or 'hotspot' (the mini PC is the access point). */
  mode: 'client' | 'hotspot' | null
  ssid: string | null
  signalPercent: number | null
  addresses: string[]
  /** Has the route to the router: the connection actually in use. */
  gateway: boolean
}

export type MotionDirection = 'North' | 'South' | 'East' | 'West'

/** The Wi-Fi hotspot fallback's name and password, and when it starts and stops by itself. */
export interface HotspotSettings {
  ssid: string
  password: string
  /** Start it when no Wi-Fi (or cable with a route to the router) is found for 90 s. */
  fallback: boolean
  /** While nobody is on it, try joining Wi-Fi again every 5 minutes. */
  retry: boolean
}

/** The terminal on the mini PC: whether it can be opened, and why not. */
export interface TerminalStatus {
  available: boolean
  problem: string | null
  running: boolean
  sessions: number
}

/** A ZWO mount found by a Bluetooth search. rssi: signal in dBm (-40 strong, -90 weak). */
export interface BluetoothMount {
  name: string
  address: string
  rssi: number | null
}

/** Connecting a ZWO AM mount over Bluetooth instead of its USB cable. */
export interface MountBluetoothStatus {
  /** INDI with the ZWO mount driver: the only mounts this works for. */
  applicable: boolean
  enabled: boolean
  /** The chosen mount's Bluetooth name (Bluetooth only ever connects to a chosen mount). */
  mount: string | null
  address: string | null
  state: 'Off' | 'Choose' | 'Idle' | 'Searching' | 'Connecting' | 'Confirming' | 'Connected' | 'Error'
  detail: string | null
  scanning: boolean
  found: BluetoothMount[]
}

export interface HotspotStatus {
  state: 'Off' | 'Starting' | 'On' | 'Stopping' | 'Error'
  ssid: string
  /** A password is set, so it can start. */
  configured: boolean
  fallback: boolean
  retry: boolean
  /** Phones and laptops on it now. */
  stations: number | null
  /** How the mini PC runs it: networkd, networkmanager, iwd, simulator or none. */
  method: string
  /** Why it can't run here, or null. */
  problem: string | null
  error: string | null
  address: string
  /** Why it's on: no Wi-Fi found, or started from the page. */
  reason: string | null
  onSinceUtc: string | null
  /** Started from the page: back to Wi-Fi if nobody joins within 3 minutes. */
  manual: boolean
  /** No connection and the fallback on: seconds until it starts. */
  startsInSeconds: number | null
}

export type FrameType = 'Light' | 'Bias' | 'Dark' | 'Flat'

export interface DeviceInfo {
  name: string
  kinds: DeviceKind[]
  isConnected: boolean
}

export interface NumberSetting {
  value: number
  min: number
  max: number
  step: number
}

/** Temperatures in °C. canCool is false for uncooled cameras that only report temperature. */
export interface CoolerStatus {
  canCool: boolean
  on: boolean
  temperature: number | null
  targetTemperature: number | null
  powerPercent: number | null
}

/** Null members are not supported by this camera. */
export interface CameraControls {
  cooler: CoolerStatus | null
  gain: NumberSetting | null
  offset: NumberSetting | null
  binning: NumberSetting | null
  frameType: FrameType | null
  /** The anti-dew heater around the window (ZWO Pro cameras); null when the camera has none. */
  dewHeater: boolean | null
  /** A DSLR's ISO choices and the one in use; null for cameras with gain instead. */
  iso: ChoiceSetting | null
}

export interface ChoiceSetting {
  choices: string[]
  value: string | null
}

export interface CameraSettingsUpdate {
  iso?: string
  coolerOn?: boolean
  targetTemperature?: number
  gain?: number
  offset?: number
  binning?: number
  frameType?: FrameType
  dewHeater?: boolean
}

export interface CameraStatus {
  name: string
  connected: boolean
  state: CameraState
  controls: CameraControls | null
  /** A DSLR's shutter speeds under 1 s ("1/50"), to pick from; null for other cameras. */
  shortExposures: ExposurePreset[] | null
}

export interface ExposurePreset {
  label: string
  seconds: number
}

/** Coordinates are J2000 (converted from the mount's JNow, which is also given). */
export interface MountStatus {
  name: string
  connected: boolean
  state: MountState
  raHours: number
  decDegrees: number
  raText: string
  decText: string
  jNowRaText: string
  jNowDecText: string
  /** Side of the pier, if the mount reports it. */
  sideOfPier: 'East' | 'West' | null
  /** Hours from the meridian: negative = still east of it. Null without a site. */
  hourAngle: number | null
  /** Manual-motion speeds; the current one; directions moving now. */
  slewRates: { name: string; label: string }[] | null
  slewRate: string | null
  moving: MotionDirection[] | null
}

/** A plate solve of one image; the centre is J2000. */
export interface SolveInfo {
  imageId: number
  solved: boolean
  raHours: number | null
  decDegrees: number | null
  raText: string | null
  decText: string | null
  rotation: number | null
  imageScale: number | null
  flipped: boolean
  fieldWidth: number | null
  fieldHeight: number | null
  error: string | null
  seconds: number
  finishedUtc: string
}

export interface CenteringStatus {
  running: boolean
  attempt: number
  maxAttempts: number
  errorArcmin: number | null
  message: string
}

/** Turning the camera by hand to the planned framing angle (no rotator). Angles: position angle of the frame's top. */
export interface RotationStatus {
  running: boolean
  /** Waiting for the camera to be turned (Check again) or kept as it is. */
  waiting: boolean
  plannedAngle: number
  cameraAngle: number | null
  /** Degrees on the sky, + towards east. */
  turnDegrees: number | null
  /** 'clockwise' | 'anticlockwise', seen from behind the camera. */
  direction: string | null
  /** The quickest turn frames the plan upside down (the same sky). */
  upsideDown: boolean
  checks: number
  message: string
  /** The sequencer is waiting on this. */
  fromSequence: boolean
  tolerance: number
  /** The rotator doing the turning, if there is one. */
  rotator: string | null
}

/** A named focuser position, e.g. with and without a reducer. */
export interface FocusPreset {
  name: string
  position: number
}

/** One line of an exposure plan. Null gain/offset/binning keep the camera's current setting. */
export interface SequenceRow {
  filter: string | null
  exposureSeconds: number
  count: number
  gain: number | null
  offset: number | null
  binning: number | null
  frameType: FrameType
  enabled: boolean
  /** A DSLR's ISO ("800"), in place of gain and offset; null keeps the camera's. */
  iso?: string | null
}

export interface SequenceTarget {
  name: string
  /** J2000, "hh:mm:ss" or decimal hours */
  ra: string
  /** J2000, "±dd:mm:ss" or decimal degrees */
  dec: string
  /** Planned camera angle (position angle of the frame's top, degrees); null/absent: any. */
  rotation?: number | null
}

/** One target of a night's plan: where, which frames, and when. */
export interface SequenceTargetPlan {
  target: SequenceTarget | null
  rows: SequenceRow[]
  order: 'ByRow' | 'Cycle'
  /** Local "22:30": don't start before. */
  startAfter: string | null
  /** Local "01:15": move on then. */
  stopAt: string | null
  /** Degrees: wait until this high, move on when lower. Null = the horizon. */
  minAltitude: number | null
  /** Stack its frames as they come (saved in its Stacked folder when the target ends). */
  liveStack?: boolean
}

/** A night's imaging plan (J2000). Older single-target plans use target/rows/order instead of targets. */
export interface Sequence {
  name: string
  target: { name: string; ra: string; dec: string } | null
  /** openRoof: with a roof, open it (once the weather is safe) and unpark before the first target. */
  start: {
    coolCamera: boolean
    coolTo: number
    centerTarget: boolean
    autofocus: boolean
    startGuiding: boolean
    matchRotation: boolean
    openRoof?: boolean
  }
  rows: SequenceRow[]
  order: 'ByRow' | 'Cycle'
  dither: { everyFrames: number; pixels: number; raOnly: boolean; settlePixels: number; settleSeconds: number; settleTimeout: number }
  autofocus: {
    afterFilterChange: boolean
    temperatureChange: number | null
    hfrIncreasePercent: number | null
    everyFrames: number | null
  }
  /** stopAt: when the night ends for every target: AstronomicalDawn, NauticalDawn, Sunrise, a local time ("05:30") or Never. */
  /** closeRoof: with a roof, park (even with park off), then close it. */
  end: { stopGuiding: boolean; warmCamera: boolean; park: boolean; stopAt?: string | null; closeRoof?: boolean }
  targets?: SequenceTargetPlan[] | null
  meridianFlip: {
    enabled: boolean
    minutesAfterMeridian: number
    maxMinutesAfterMeridian: number
    recenter: boolean
    autofocusAfter: boolean
    settleSeconds: number
  }
  /** Flats with a hand-placed panel: before the camera is turned for the next target, and at the end. */
  flats?: { enabled: boolean } | null
  /** With a weather station: close up when it says unsafe, and open again once it's been safe this long. */
  weather?: { closeWhenUnsafe: boolean; resumeAfterMinutes: number } | null
}

/** How flats are taken (the flats wizard's settings, also used by sequences). */
export interface FlatsSettings {
  /** Median brightness to aim for, % of full scale. */
  targetPercent: number
  /** Flats, and as many dark flats. */
  count: number
  darkFlats: boolean
  minExposure: number
  maxExposure: number
  /** With a flat panel connected, NOVA switches it, sets its brightness and closes its cover. */
  usePanel: boolean
}

export interface FlatsStatus {
  running: boolean
  phase: 'Panel' | 'Calibrating' | 'Flats' | 'Cover' | 'DarkFlats' | 'Done' | 'Skipped' | 'Failed' | 'Cancelled'
  message: string
  /** What NOVA is waiting for you to do. */
  ask: 'PanelOn' | 'Dimmer' | 'Brighter' | 'Cover' | null
  name: string | null
  targetAdu: number
  exposure: number | null
  median: number | null
  flats: number
  darkFlats: number
  count: number
  takeDarkFlats: boolean
  tests: { exposure: number; median: number }[]
  fromSequence: boolean
  folder: string | null
  /** The flat panel NOVA is driving, if any. */
  panel: string | null
  panelBrightness: number | null
}

export interface FlatsInfo {
  running: boolean
  settings: FlatsSettings
  status: FlatsStatus | null
}

export interface SequencerStatus {
  state: 'Running' | 'Paused' | 'Done' | 'Failed' | 'Aborted'
  sequenceName: string
  target: string | null
  step: string
  message: string
  pauseRequested: boolean
  framesDone: number
  framesTotal: number
  rows: { done: number; count: number; skipped: boolean }[]
  currentRow: number | null
  lastHfr: number | null
  autofocuses: number
  dithers: number
  failures: number
  startedUtc: string
  etaUtc: string | null
  finishedUtc: string | null
  flips: number
  /** When the next meridian flip is due, while one is. */
  flipDueUtc: string | null
  /** The latest the flip can be (the frames' limit past the meridian). */
  flipLatestUtc?: string | null
  /** How the flip is timed: after this frame, after the frame running at the flip time, or waiting for it. */
  flipNote?: string | null
  /** Every target's progress; state is Waiting, Running, Done, Skipped or Stopped. */
  targets: { name: string; state: string; rows: { done: number; count: number; skipped: boolean }[]; note: string | null }[] | null
  currentTarget: number
  /** When the night ends for the sequence (dawn by default), and how to say it ("astronomical dawn (05:12)"). */
  nightEndUtc: string | null
  nightEnd: string | null
}

export interface SequencerInfo {
  running: boolean
  status: SequencerStatus | null
  saved: string[]
}

export interface PolarAlignmentSettings {
  /** ThreePoint: three solves anywhere, turning RA between them (N.I.N.A.'s TPPA). Pole: the camera on the pole with Polaris in view, RA turned about 90° between two solves (as SharpCap). */
  method: 'ThreePoint' | 'Pole'
  /** Three-point: how far RA turns between the points. */
  stepDegrees: number
  direction: 'West' | 'East'
  exposureSeconds: number
  refraction: boolean
  manual: boolean
  /** GoTo the start first (the mount roughly polar aligned, e.g. at home); false: wherever it points. */
  startAutomatically: boolean
  /** Three-point start: degrees above the pole, and east of it. */
  altitudeOffset: number
  azimuthOffset: number
  /** Pole method: how far RA turns between the two frames. */
  poleTurnDegrees: number
}

/** + altitude: axis above the pole (lower it). + azimuth: axis right of the pole as you face it (move it left). */
export interface PolarError {
  altitudeArcmin: number
  azimuthArcmin: number
  totalArcmin: number
  axisAltitude: number
  axisAzimuth: number
  /** Why the numbers may be unreliable right now (field due east/west or overhead, very large error). */
  warning: string | null
}

export interface PolarAlignmentRun {
  running: boolean
  phase: 'Measuring' | 'Adjusting' | 'Done' | 'Failed' | 'Cancelled'
  message: string
  point: number
  waitingForRotation: boolean
  northernHemisphere: boolean
  error: PolarError | null
  initialError: PolarError | null
  history: { utc: string; altitudeArcmin: number; azimuthArcmin: number; totalArcmin: number }[]
  frames: number
  startedUtc: string
  method: 'ThreePoint' | 'Pole'
  /** How many points this method measures (3 or 2). */
  points: number
  /** Pole method: where the axis, the pole and Polaris are in the latest frame (full-size pixels; may lie outside). */
  overlay: {
    imageId: number
    width: number
    height: number
    arcsecPerPixel: number
    axis: [number, number] | null
    pole: [number, number] | null
    polaris: [number, number] | null
    upFromAxis: [number, number] | null
  } | null
  /** The last frame polar alignment took (the tab shows only its own frames, not an image opened meanwhile). */
  imageId: number | null
}

export interface PolarAlignmentInfo {
  running: boolean
  settings: PolarAlignmentSettings
  status: PolarAlignmentRun | null
  /** Simulator only: the true error and virtual knobs. */
  knobs: { altitudeErrorArcmin: number; azimuthErrorArcmin: number } | null
}

export interface AutofocusSettings {
  /** Focuser steps between measurements. */
  stepSize: number
  /** Measurements either side of the start (2 × this + 1 in all). */
  stepsPerSide: number
  exposureSeconds: number
  /** Backlash compensation for every focuser move: a move arriving the wrong way overshoots by this and comes back; 0 = off. */
  backlash: number
  /** The direction every focuser move finishes in (backlash compensation overshoots the other way). */
  approach: 'Inward' | 'Outward'
}

export interface FocusPoint {
  position: number
  hfr: number
  stars: number
}

/** HFR(x) = √(a + b·(x − c)²); c is best focus. */
export interface FocusFit {
  a: number
  b: number
  c: number
  rSquared: number
  bestPosition: number
  bestHfr: number
}

export interface AutofocusRun {
  running: boolean
  message: string
  succeeded: boolean | null
  startPosition: number
  points: FocusPoint[]
  fit: FocusFit | null
  bestPosition: number | null
  finalHfr: number | null
  /** HFR at the start position; the result must not be worse. */
  startHfr: number | null
  temperature: number | null
  filter: string | null
  startedUtc: string
}

export interface AutofocusInfo {
  running: boolean
  settings: AutofocusSettings
  last: AutofocusRun | null
}

export interface SolverStatus {
  name: string
  available: boolean
  problem: string | null
  solving: boolean
  last: SolveInfo | null
  centering: CenteringStatus | null
  rotation: RotationStatus | null
}

export interface ExposureStatus {
  elapsedSeconds: number
  totalSeconds: number
  state: CameraState
}

export interface ImageStatistics {
  min: number
  max: number
  mean: number
  median: number
  mad: number
}

/** Star measurements for one frame. HFR (half-flux radius) is the focus measure: smaller is sharper. */
export interface StarSummary {
  count: number
  medianHfr: number | null
  hfrArcsec: number | null
  medianFwhm: number | null
  fwhmArcsec: number | null
}

export interface HfrPoint {
  imageId: number
  capturedUtc: string
  hfr: number | null
  stars: number
}

/** Named catalog stars placed on the image by its plate solution (full-resolution pixels). */
export interface Annotations {
  imageId: number
  width: number
  height: number
  stars: { x: number; y: number; label: string; detail: string; magnitude: number }[]
}

/** Detected stars in the frame's full-resolution pixels. */
export interface StarOverlay {
  imageId: number
  width: number
  height: number
  stars: { x: number; y: number; hfr: number }[]
}

export interface ImageInfo {
  id: number
  capturedUtc: string
  durationSeconds: number
  width: number
  height: number
  previewWidth: number
  previewHeight: number
  statistics: ImageStatistics
  savedPath: string | null
  /** Set when this image is a FITS file opened from the user's computer rather than a capture. */
  openedFile: string | null
  /** From the FITS header (e.g. "RGGB"); null for mono cameras. */
  bayerPattern: string | null
  stars: StarSummary
}

export interface FitsHeaderCard {
  key: string
  value: string
  comment: string | null
}

/** How the preview is rendered: mono, auto (debayer if the header has a pattern) or a forced pattern. */
export type PreviewMode = 'mono' | 'auto' | 'RGGB' | 'BGGR' | 'GRBG' | 'GBRG'

/** Chosen device names per role; null means automatic (first found). */
export interface EquipmentSelection {
  camera: string | null
  mount: string | null
  focuser: string | null
  filterWheel: string | null
  rotator: string | null
  flatPanel: string | null
  /** The roof: a roll-off roof, or a dome's shutter. */
  roof: string | null
  weather: string | null
}

/** A saved equipment setup. drivers, mountConnection and guideCamera are null where they don't apply. */
export interface EquipmentProfile {
  name: string
  /** "(none)" for a role left empty. */
  devices: EquipmentSelection
  drivers: string[] | null
  mountConnection: { bluetooth: boolean; mount: string | null; address: string | null } | null
  /** "nova" or "phd2". */
  guider: string
  guideCamera: string | null
}

export interface EquipmentProfilesStatus {
  active: string | null
  profiles: EquipmentProfile[]
}

export interface OpticsPreset {
  name: string
  focalLength: number
  aperture: number
  focalRatio: number
  imageScale: number | null
  /** The other cameras using this preset (presets are shared by every camera). */
  usedBy?: string[]
}

/** Telescope optics for one camera; the top-level values are the active preset's. imageScale is arcsec per unbinned pixel. */
export interface CameraOpticsInfo {
  camera: string
  connected: boolean
  activePreset: string | null
  presets: OpticsPreset[]
  focalLength: number | null
  aperture: number | null
  pixelSize: number | null
  focalRatio: number | null
  imageScale: number | null
  /** The driver lists this camera now (connected or not); otherwise NOVA only remembers it. */
  present: boolean
  /** Connected, and its driver reports its own pixel size (a DSLR's doesn't: NOVA gives it the one typed in). */
  sensorFromCamera: boolean
  /** Full sensor in unbinned pixels, as last seen while the camera was connected (or typed in before it ever was). */
  sensorWidth: number | null
  sensorHeight: number | null
  /** Set whenever the camera connects; null leaves the driver's own. */
  defaultGain: number | null
  defaultOffset: number | null
  /** The defaults are NOVA's own (100/50 for a ZWO imaging camera), not ones chosen for this camera. */
  builtInDefaults: boolean
}

export interface FilterWheelStatus {
  name: string
  connected: boolean
  /** 1-based slot. */
  position: number
  /** Index 0 = slot 1. */
  names: string[]
  isMoving: boolean
}

/** A flat panel: its light and, on a flip-flat, its cover. */
export interface FlatPanelStatus {
  name: string
  connected: boolean
  hasLight: boolean
  lightOn: boolean
  brightness: { value: number; min: number; max: number; step: number } | null
  hasCover: boolean
  /** Null without a cover. */
  coverClosed: boolean | null
  coverMoving: boolean
}

export type RoofState = 'Unknown' | 'Open' | 'Closed' | 'Opening' | 'Closing' | 'Error'

/** The observatory's roof. */
export interface RoofStatus {
  name: string
  connected: boolean
  state: RoofState
  /** Why it can't close now (the mount isn't parked), or null. */
  closeBlocked: string | null
  /** Why the mount can't unpark now (the roof isn't open), or null. */
  unparkBlocked: string | null
}

export type WeatherSafety = 'Unknown' | 'Safe' | 'Warning' | 'Unsafe'

export interface WeatherReading {
  name: string
  label: string
  value: number
  state: WeatherSafety
}

/** A weather station or safety monitor. */
export interface WeatherStatus {
  name: string
  connected: boolean
  safety: WeatherSafety
  readings: WeatherReading[]
  /** What it's unhappy about, when it isn't safe. */
  why: string | null
}

export interface RotatorStatus {
  name: string
  connected: boolean
  angle: number
  isMoving: boolean
}

export type GuiderState =
  | 'Disconnected' | 'Stopped' | 'Selected' | 'Calibrating' | 'Guiding' | 'LostLock' | 'Paused' | 'Looping'

export interface GuideStats {
  rmsRa: number
  rmsDec: number
  rmsTotal: number
  peakRa: number
  peakDec: number
  samples: number
  /** "arcsec" once PHD2 knows the pixel scale, else "px". */
  units: string
}

export interface GuiderStatus {
  host: string
  connected: boolean
  state: GuiderState
  settling: boolean
  version: string | null
  pixelScale: number | null
  snr: number | null
  hfd: number | null
  stats: GuideStats
  /** Recent guide steps; settling ones (after starting or a dither) aren't counted in the RMS. */
  history: { ra: number; dec: number; settling: boolean; dither: boolean }[]
  profiles: { id: number; name: string }[]
  profile: { id: number; name: string } | null
  /** PHD2 has its own camera and mount connected. */
  equipmentConnected: boolean
  /** noVNC port for PHD2's screen, or null. */
  screenPort: number | null
  /** NOVA keeps trying to reach PHD2 (false after the user pressed Disconnect). */
  autoConnect: boolean
  /** A steady Dec drift guiding keeps correcting, once there are 5 minutes of guiding to tell from. */
  drift: DecDrift | null
  /** Which guider is in use: PHD2 or NOVA's own. */
  backend: 'phd2' | 'nova'
  /** NOVA's own guider (also while PHD2 is in use, for switching). */
  nova: NovaGuiderStatus | null
  /** Whether the recent guiding is seeing-limited or settings could improve it (after 30 steady steps). */
  diagnosis: GuideDiagnosis | null
  /** Dither and settle defaults for the mount (smaller and tighter for ZWO's AM mounts). */
  defaults: GuideDefaults | null
}

export interface GuideDefaults {
  /** "ZWO AM" when the mount is one, else "". */
  mount: string
  ditherPixels: number
  ditherEveryFrames: number
  settlePixels: number
  settleSeconds: number
  settleTimeout: number
}

export interface WebcamSettings {
  /** Null: the first webcam found. */
  device: string | null
  width: number
  height: number
  fps: number
}

/** One of the webcam's controls (V4L2): a slider, a switch or a choice; inactive ones are set automatically for now. */
export interface WebcamControl {
  name: string
  label: string
  group: string
  type: 'int' | 'bool' | 'menu'
  min: number
  max: number
  step: number
  default: number
  value: number
  inactive: boolean
  menu: { value: number; label: string }[]
}

export interface WebcamControls {
  device: string | null
  controls: WebcamControl[]
  /** Why they can't be shown (v4l-utils missing, no webcam). */
  error: string | null
}

export interface WebcamStatus {
  devices: { path: string; name: string }[]
  settings: WebcamSettings
  /** The webcam in use (or that would be). */
  device: string | null
  /** Waiting: watched, but no webcam plugged in yet (it starts by itself when one is). Error: it tries again every couple of seconds. */
  state: 'Idle' | 'Waiting' | 'Starting' | 'Streaming' | 'Error'
  viewers: number
  fps: number | null
  error: string | null
  /** e.g. that it has to convert the webcam's frames. */
  note: string | null
}

/** The installed NOVA against the newest release (asked of GitHub daily). */
export interface UpdateStatus {
  installed: string
  /** Built from source: no release version to compare, so never "available". */
  devBuild: boolean
  /** The daily check. */
  enabled: boolean
  latest: { version: string; url: string; notes: string; publishedUtc: string | null } | null
  available: boolean
  checkedUtc: string | null
  problem: string | null
  /** The Update button works on this mini PC (set up by the installer). */
  canInstall: boolean
  /** The version being installed from the page now. */
  installing: string | null
  /** Why the last update from the page failed (the end of its log). */
  installProblem: string | null
}

/** The mini PC's clock. */
export interface ClockStatus {
  utc: string
  /** Set from the internet (NTP); null when that can't be told. */
  synchronized: boolean | null
  canSet: boolean
  problem: string | null
}

/** The mini PC at a glance (null members aren't available on this system). */
export interface SystemStats {
  /** All cores together, 0–100. */
  cpuPercent: number | null
  cores: number
  /** 1-minute load average. */
  load: number | null
  /** °C, the hottest thermal zone. */
  cpuTemperature: number | null
  memoryUsedBytes: number | null
  memoryTotalBytes: number | null
  novaMemoryBytes: number
  disks: { label: string; path: string; totalBytes: number; freeBytes: number }[]
  uptimeSeconds: number | null
  host: string
}

/** Something added to the Monitoring tab: one of NOVA's readings (reading), or a value from a device's driver. */
export interface MonitoringItem {
  /** The server's name for it: the reading's, or the device, property and element joined. */
  id: string
  reading?: string | null
  device?: string | null
  property?: string | null
  /** Null for a switch with one choice on at a time, shown as that choice. */
  element?: string | null
  /** What the driver calls it. */
  label?: string | null
  /** Has a chart as well as a tile. */
  chart: boolean
}

export interface MonitoringStatus {
  items: MonitoringItem[]
  /** The driver values among the items, by id; one that can't be read now isn't in it. */
  values: Record<string, { text: string; number: number | null }>
}

/** A saved light frame. Times in the history are milliseconds since 1970. */
export interface HistoryFrame {
  /** When its exposure started. */
  t: number
  target?: string | null
  filter?: string | null
  seconds: number
  hfr?: number | null
  stars: number
}

export interface HistoryEvent {
  t: number
  kind: 'autofocus' | 'flip' | 'dither' | 'lost' | 'target' | 'paused' | 'resumed' | 'warn' | 'error'
  text: string
}

export interface HistorySequence {
  /** When it started, which also tells sequences apart. */
  id: number
  name: string
  /** Null while it runs. */
  end?: number | null
  state: 'Running' | 'Paused' | 'Done' | 'Failed' | 'Aborted'
  framesDone: number
  framesTotal: number
  message?: string | null
}

/** The history since NOVA started, or (whole: false) what's new since the last answer's cursor. One column per reading. */
export interface HistoryPart {
  cursor: string
  whole: boolean
  times: number[]
  values: Record<string, (number | null)[]>
  words: Record<string, (string | null)[]>
  frames: HistoryFrame[]
  events: HistoryEvent[]
  sequences: HistorySequence[]
}

export interface GuideDiagnosis {
  /** One line for under the graph. */
  summary: string
  axes: { axis: string; rms: number; lag1: number; verdict: 'seeing-limited' | 'chasing' | 'lagging' | 'random'; text: string }[]
  /** How much guiding widens the stars (FWHM, ″): 2.355 × total RMS. */
  blurArcsec: number | null
}

/** What the guiding assistant measured with corrections off (distances in `units`; min moves in pixels). */
export interface GuidingAssistantResult {
  utc: string
  seconds: number
  frames: number
  axes: 'RA/Dec' | 'X/Y'
  units: 'arcsec' | 'px'
  jitterRa: number
  jitterDec: number
  driftRa: number
  driftDec: number
  periodicRa: number
  polarErrorArcmin: number | null
  recommendedRaMinMove: number
  recommendedDecMinMove: number
  recommendedExposure: number | null
  summary: string
  /** RA's periodic error period(s), seconds (when the run saw two cycles). */
  pePeriods: number[] | null
}

export type DecGuideMode = 'Auto' | 'North' | 'South' | 'Off'

export interface GuideAlgorithmSettings {
  raHysteresis: number
  raAggressiveness: number
  raMinMove: number
  decAggressiveness: number
  decMinMove: number
  decFastSwitch: boolean
  decMode: DecGuideMode
  maxRaPulseMs: number
  maxDecPulseMs: number
  /** RA: Hysteresis, or Predictive PEC (also corrects the learned periodic error ahead of time). */
  raAlgorithm: 'Hysteresis' | 'PredictivePec'
  /** Predictive PEC: the period if known (s); 0 finds it. */
  pecPeriodSeconds: number
  /** Predictive PEC: how much of the predicted motion to correct ahead (0–1). */
  pecPredictionGain: number
  /** Predictive PEC: the reactive part's aggressiveness. */
  pecReactiveAggressiveness: number
  /** Add a pulse to take up Dec backlash when a Dec correction reverses (measured at calibration, adjusted as it guides). */
  decBacklashCompensation: boolean
  /** Dec: Resist Switch (slow to reverse), or Lowpass2 (follows a line fitted through the recent errors). */
  decAlgorithm: 'ResistSwitch' | 'Lowpass2'
}

/** Predictive PEC's model: learning or predicting, the period(s), the share of RA motion it explains, its size (px). */
export interface PecStatus {
  state: 'Learning' | 'Predicting'
  periods: number[]
  quality: number
  amplitudePixels: number
  minutes: number
  /** Guiding needed before it predicts (two cycles of the longest period), when known. */
  minutesNeeded: number | null
}

export interface NovaGuiderSettings {
  /** Null: the first camera that isn't the imaging camera. */
  camera: string | null
  /** Null: the mount; otherwise a camera's ST4 port. */
  output: string | null
  exposureSeconds: number
  binning: number
  /** 0: worked out from the image scale and guide rate. */
  calibrationStepMs: number
  reverseDecAfterFlip: boolean
  algorithms: GuideAlgorithmSettings
  /** Subtract the guide camera's dark library from every guide frame. */
  useDarks: boolean
  /** The guide camera's gain, set before every frame; null leaves it as the driver has it. */
  gain: number | null
  /** Write a guide log (PHD2's format) into each night's image folder. */
  guideLog: boolean
  /** Choose the exposure (minimum to maximum) to keep the guide star near the target SNR. */
  autoExposure: boolean
  minExposureSeconds: number
  maxExposureSeconds: number
  targetSnr: number
  /** Skip a frame whose guide star's brightness changes by more than this (fraction); 0 = off. */
  starMassTolerance: number
  /** An off-axis guider: the calibration turns with the main camera (rotator, or plate solves). */
  rotateCalibration: boolean
  /** The guide image turns the other way from the main camera. */
  rotationReversed: boolean
  /** Follow a moving object: the lock moves at these rates (″/h; RA on the sky, east +; Dec north +). */
  cometTracking: boolean
  cometRaRate: number
  cometDecRate: number
}

/** A guide log file of NOVA's guider (one per night, in the night's image folder). */
export interface GuideLogFile {
  name: string
  night: string
  /** On the USB drive rather than the mini PC. */
  onDrive: boolean
  bytes: number
  modifiedUtc: string
}

/** The guide camera's dark library at the current binning. */
export interface GuideDarkInfo {
  exposures: number[]
  frames: number
  utc: string
  gain: number | null
  /** Taken at the camera's gain now (darks at another gain aren't used). */
  gainMatches: boolean
  hotPixels: number
  inUse: boolean
}

export interface GuideCalibrationInfo {
  raAngle: number
  decAngle: number
  raRate: number
  decRate: number
  raArcsecPerSecond: number | null
  decArcsecPerSecond: number | null
  orthogonality: number
  decDegrees: number
  pierSide: 'East' | 'West' | null
  utc: string
  warning: string | null
  /** Where the star went after each calibration step (pixels from where the West steps began), for the graph. */
  points: { phase: 'West' | 'East' | 'North' | 'South'; x: number; y: number }[] | null
  /** Dec backlash measured at calibration: how far short the South steps came of the North ones. */
  decBacklashPixels: number
  decBacklashMs: number
  /** How far the main camera has turned since calibrating (degrees), when the calibration turns with it. */
  cameraTurn: number | null
}

/** Dec backlash compensation now: measured, the pulse added on a reversal now, and reversals compensated. */
export interface DecBacklashStatus {
  enabled: boolean
  measuredPixels: number
  measuredMs: number
  pulseMs: number
  applied: number
}

export interface NovaGuiderStatus {
  settings: NovaGuiderSettings
  cameras: string[]
  outputs: { name: string | null; label: string }[]
  camera: string | null
  activity: string | null
  calibration: GuideCalibrationInfo | null
  star: { x: number; y: number; lockX: number; lockY: number; snr: number; hfr: number; found: number; tracked: number } | null
  /** Counts guide frames, so the view knows when to fetch the next. */
  frame: number
  frameWidth: number | null
  frameHeight: number | null
  /** The stars it follows (frame pixels): the guide star (lock) and the ones averaged with it. */
  stars: { x: number; y: number; lock: boolean; found: boolean }[]
  darks: GuideDarkInfo | null
  /** While taking darks: which one ("Dark 2 s, 3 of 5"). */
  darkProgress: string | null
  /** The guide camera's gain now and its range (when connected). */
  cameraGain: { value: number; min: number; max: number; step: number } | null
  /** The guiding assistant's last result for this guide camera. */
  assistant: GuidingAssistantResult | null
  cameraConnected: boolean
  /** Saved profiles (the user's, everything included) and built-in presets (exposure, gain, algorithms). */
  profiles: { name: string; builtIn: boolean; description: string | null }[]
  /** The profile the current settings are exactly, or null when changed since. */
  profile: string | null
  /** Predictive PEC's state, when it's the RA algorithm. */
  pec: PecStatus | null
  /** Once a calibration has measured some Dec backlash. */
  backlash: DecBacklashStatus | null
  /** The guide exposure now (s): the setting, or what automatic exposure chose. */
  exposure: number | null
}

export interface DecDrift {
  arcsecPerMinute: number
  /** Which way guiding keeps pushing. */
  direction: 'North' | 'South'
  /** Share of Dec corrections that went that way (0–1). */
  oneWay: number
  minutes: number
  /** The least polar error that drifts this fast. */
  polarErrorArcmin: number
  /** Steady and fast enough that polar aligning again would help. */
  significant: boolean
}

/** Positions in steps; "in" is decreasing, "out" increasing. */
export interface FocuserStatus {
  name: string
  connected: boolean
  canMoveAbsolute: boolean
  position: number
  minPosition: number
  maxPosition: number
  isMoving: boolean
  temperature: number | null
  presets: FocusPreset[]
  /** Per-filter focus offsets (steps from the reference filter), and a measurement in progress or just done. */
  offsets: FocusOffsetsInfo | null
}

export interface FocusOffsetsInfo {
  enabled: boolean
  reference: string | null
  offsets: Record<string, number>
  measuring: { running: boolean; message: string; results: { filter: string; position: number | null; message: string }[]; drift: number | null } | null
}

export interface GeoLocation {
  latitude: number
  longitude: number
  elevation: number
}

/** Latitude +N, longitude +E (-180..180), elevation in metres. */
/** Messages to your phone through ntfy (GET/POST /api/notifications). The token never comes back: hasToken says if one is set. */
export interface NotificationSettings {
  enabled: boolean
  server: string
  topic: string
  sequenceDone: boolean
  sequenceFailed: boolean
  targetSkipped: boolean
  needsYou: boolean
  guidingLost: boolean
  guidingLostMinutes: number
  /** Frames had to go to the mini PC although a USB drive is chosen. */
  storage: boolean
  /** About 5 minutes before a sequence's meridian flip. */
  meridianFlip: boolean
  /** The mini PC has started and NOVA is ready (after a boot). */
  ready: boolean
}
export interface NotificationSettingsView extends NotificationSettings {
  hasToken: boolean
  lastError: string | null
}

/** Something on the mini PC that stops part of NOVA working, and the command that fixes it. */
export interface SetupProblem {
  text: string
  fix: string | null
  /** NOVA works without it (e.g. PHD2). */
  optional: boolean
}

/** The first-run guide's view of the mini PC (GET /api/setup). */
export interface SetupCheck {
  solvedOnce: boolean
  hidden: boolean
  driversApplicable: boolean
  driversChosen: number
  driversInstalled: number
  problems: SetupProblem[]
}

/** A point on a site's skyline (the top of a tree or roof), degrees; azimuth from north through east. */
export interface HorizonPoint {
  azimuth: number
  altitude: number
  /** Its curve handle towards the next point (azimuth ≥ 0, and the rise); mirrored towards the point before. 0, 0: straight. */
  handleAz?: number
  handleAlt?: number
}

/** A name put on the sky round a site ("House", "Big oak"), to help find your way; anywhere, not tied to a point. */
export interface HorizonLabel {
  text: string
  azimuth: number
  altitude: number
}

export interface Site {
  name: string
  latitude: number
  longitude: number
  elevation: number
  /** The site's own horizon (trees, houses), sorted by azimuth; null for a level one. */
  horizon?: HorizonPoint[] | null
  /** Degrees kept clear above the horizon. */
  horizonMargin?: number
  /** Names round the site's sky, by azimuth; null for none. */
  horizonLabels?: HorizonLabel[] | null
}

export interface SiteStatus {
  sites: Site[]
  active: string | null
  mountLocation: GeoLocation | null
  mountMismatch: boolean
  /** The mini PC's clock (ISO, UTC). */
  serverUtc: string
  /** Degrees from the Sun the telescope is kept while the Sun is up (0 = off). */
  sunAvoidance: number
  /** The Sun's altitude now, when the site is known. */
  sunAltitude: number | null
  /** Whether Sun protection is switched on (sunAvoidance is kept while it's off). */
  sunProtection: boolean
  /** Seconds the mount is left to settle after every GoTo. */
  settleSeconds: number
}

export interface StatusSnapshot {
  backend: string
  /** NOVA is talking to the INDI server (always true for the simulator). */
  serverConnected: boolean
  /** The user pressed Connect: the chosen camera and mount should be connected. */
  equipmentConnected: boolean
  /** Raw driver settings are available (INDI only). */
  hasDriverSettings: boolean
  devices: DeviceInfo[]
  selection: EquipmentSelection
  camera: CameraStatus | null
  mount: MountStatus | null
  focuser: FocuserStatus | null
  filterWheel: FilterWheelStatus | null
  rotator: RotatorStatus | null
  flatPanel: FlatPanelStatus | null
  roof: RoofStatus | null
  weather: WeatherStatus | null
  /** What's been added to the Monitoring tab, and the driver values among it. */
  monitoring: MonitoringStatus | null
  guider: GuiderStatus
  optics: CameraOpticsInfo[]
  site: SiteStatus
  plateSolve: SolverStatus
  autofocus: AutofocusInfo
  polarAlignment: PolarAlignmentInfo
  /** Live stacking: the Image tab's switch, and the stacks building. */
  liveStack: LiveStackStatus | null
  sequencer: SequencerInfo
  /** Restart / shut down the mini PC: whether allowed, why not, and whether it's under way. */
  power: { available: boolean; problem: string | null; pending: string | null }
  /** How the mini PC is connected (refreshed every 15 s). */
  network: { primary: NetworkInterfaceInfo | null; interfaces: NetworkInterfaceInfo[]; hostname: string | null }
  /** NOVA as a telescope for Stellarium's Telescope Control plugin; null when turned off. */
  stellarium: { port: number; clients: number } | null
  hfrHistory: HfrPoint[]
  exposure: ExposureStatus | null
  latestImage: ImageInfo | null
  /** Friendly names the user gave devices (device name → nickname). */
  nicknames: Record<string, string>
  flats: FlatsInfo | null
  imageHistory: { size: number; images: HistoryImage[] } | null
  /** NOVA's version: "0.2.0", or "0.0.0-dev" for a local build. */
  version: string | null
  /** Where frames are saved: the mini PC or a USB drive. */
  storage: StorageStatus | null
  /** The Wi-Fi hotspot fallback. */
  hotspot: HotspotStatus | null
  /** The mount's Bluetooth connection (ZWO AM mounts). */
  mountBluetooth: MountBluetoothStatus | null
  /** Saved equipment setups. */
  equipmentProfiles: EquipmentProfilesStatus | null
  /** Filter names NOVA keeps for every wheel it knows, so they can be set with the wheel away. */
  filterNames: FilterWheelNames[] | null
  /** Every focuser's saved filter offsets, here or not. */
  focusOffsets: FocuserOffsets[] | null
  /** Clock times on every browser: 12- or 24-hour, or 'auto' (each browser's language decides). */
  clock: 'auto' | '12' | '24'
}

export interface FilterWheelNames {
  wheel: string
  /** The driver lists this wheel now (connected or not); otherwise NOVA only remembers it. */
  present: boolean
  connected: boolean
  /** By slot (index 0 = slot 1). */
  names: string[]
}

export interface FocuserOffsets {
  focuser: string
  offsets: FocusOffsetsInfo
}

/** A folder or FITS file in the mini PC's image folders (Open… → From the mini PC). */
export interface FileEntry {
  name: string
  folder: boolean
  bytes: number | null
  modifiedUtc: string | null
  /** A file's kind: 'fits', 'image' (PNG, JPEG, TIFF) or 'other'; null for a folder. */
  kind: 'fits' | 'image' | 'other' | null
}

export interface FolderListing {
  /** 'local' (the mini PC's image folder) or 'usb' (the mounted USB drive). */
  root: string
  /** Relative to the root, '' at its top, '/' between folders. */
  path: string
  entries: FileEntry[]
  roots: { id: string; label: string }[]
}

export interface DriveView {
  device: string
  name: string
  model: string | null
  sizeBytes: number
  /** While it's mounted. */
  freeBytes: number | null
  mounted: boolean
  /** The drive frames go to when saving to USB. */
  selected: boolean
  fileSystem: string | null
}

export interface StorageStatus {
  target: 'local' | 'usb'
  /** Whether this system can use USB drives at all (udisks2 on the mini PC). */
  available: boolean
  drives: DriveView[]
  /** The folder new frames go to right now. */
  savingTo: string
  onUsb: boolean
  localFolder: string
  /** Why frames aren't going to the chosen drive. */
  warning: string | null
  copy: { night: string; running: boolean; filesDone: number; filesTotal: number; bytesDone: number; bytesTotal: number; error: string | null; skipped: number } | null
  /** Nights saved on the mini PC, newest first. */
  nights: { night: string; files: number; bytes: number }[]
}

/** An INDI driver, as Equipment → Drivers… lists it. */
export interface DriverEntry {
  exec: string
  labels: string[]
  manufacturer: string | null
  group: string
  installed: boolean
  selected: boolean
  devices: string[]
  package: string | null
  /** INDI gave up on it after it crashed over and over; ↻ starts it again. */
  crashed: boolean
}

export interface DriverSetup {
  applicable: boolean
  liveControl: boolean
  envFile: string
  writable: boolean
  problem: string | null
  drivers: DriverEntry[]
}

/** An image kept to look back at and compare. */
export interface HistoryImage {
  info: ImageInfo
  pinned: boolean
  solve: SolveInfo | null
}

/** The image viewer: one image, two side by side, or two blinking. */
export type CompareMode = 'single' | 'side' | 'blink'

export interface LogEntry {
  timeUtc: string
  level: 'info' | 'warn' | 'error'
  message: string
}

export type DevicePropertyKind = 'Number' | 'Switch' | 'Text' | 'Light' | 'Blob'

export interface DevicePropertyElement {
  name: string
  label: string
  /** Raw value ("On"/"Off" for switches). */
  value: string
  /** Formatted as the driver asks, e.g. sexagesimal. */
  display: string
  min: number | null
  max: number | null
  step: number | null
}

export interface DeviceProperty {
  name: string
  label: string
  group: string
  kind: DevicePropertyKind
  permission: 'ro' | 'wo' | 'rw'
  state: 'Idle' | 'Ok' | 'Busy' | 'Alert'
  rule: 'OneOfMany' | 'AtMostOne' | 'AnyOfMany' | null
  elements: DevicePropertyElement[]
}

// ---- Targets and framing ----

export interface Visibility {
  maxAltitude: number
  bestUtc: string
  /** Hours of darkness above the minimum altitude. */
  hoursAbove: number
  moonSeparation: number
}

/** A deep-sky object from NOVA's catalog (J2000). */
export interface TargetInfo {
  label: string
  commonName: string | null
  names: string[]
  type: string
  typeName: string
  group: 'galaxy' | 'nebula' | 'cluster' | 'planetary' | 'star' | 'planet'
  raHours: number
  decDegrees: number
  ra: string
  dec: string
  majorArcmin: number | null
  minorArcmin: number | null
  angleDegrees: number | null
  magnitude: number | null
  surfaceBrightness: number | null
  visibility: Visibility | null
}

export interface NightInfo {
  sunset: string
  sunrise: string
  nauticalDusk: string | null
  nauticalDawn: string | null
  astronomicalDusk: string | null
  astronomicalDawn: string | null
  darkStart: string
  darkEnd: string
  moonIllumination: number
  moonWaxing: boolean
}

export interface TonightResult {
  night: NightInfo
  /** How many matched (more than are listed). */
  count: number
  targets: TargetInfo[]
}

export interface AltitudeCurve {
  night: NightInfo
  /** horizon: the site's own horizon (plus its margin) in the target's direction then, if it has one. */
  points: { utc: string; altitude: number; moonAltitude: number; sunAltitude: number; horizon?: number | null }[]
}

export interface SkyField {
  stars: { raHours: number; decDegrees: number; magnitude: number; label: string | null }[]
  objects: TargetInfo[]
}

export interface SolvedFrame {
  imageId: number
  corners: { raHours: number; decDegrees: number }[]
  center: { raHours: number; decDegrees: number }
}

export interface TonightFilters {
  groups: string[]
  minSize: number | null
  maxSize: number | null
  maxMagnitude: number | null
  minAltitude: number
  minHours: number
  minMoonDistance: number | null
  sort: 'best' | 'size' | 'brightness' | 'transit' | 'altitude'
}

/** A stack building up: one per target, filter and exposure. */
export interface LiveStackInfo {
  key: string
  /** e.g. "M 31, L 120 s" or "Live stack, 30 s". */
  label: string
  target: string | null
  filter: string | null
  exposureSeconds: number
  frames: number
  /** Frames left out (too few stars lined up, trailed or out of focus). */
  rejected: number
  integrationSeconds: number
  /** Why the last frame left out was. */
  lastRejected: string | null
  updatedUtc: string
  /** Goes up with each frame: the preview's cache key. */
  version: number
  color: boolean
  width: number
  height: number
  savedPath: string | null
}

export interface LiveStackStatus {
  /** Stacking Expose and Loop frames. */
  enabled: boolean
  /** A frame is being stacked. */
  busy: boolean
  /** The stack last added to. */
  current: LiveStackInfo | null
  stacks: LiveStackInfo[]
}
