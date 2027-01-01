# Changelog

What changed in each release. The newest is first. A release's section here becomes its notes on GitHub.

## [Unreleased]

### Added

- **Imaging presets:** **Preset ▾** beside a target's frames saves them under a name ("LRGB broadband") and fills in
  another target's from it, or every target's at once, with **Undo**. A preset is only the frames (filters, exposures,
  counts, gain and so on) and their order; the target, its times and the rest of the plan stay as they are. They're
  kept on the mini PC, so every browser has them, and are in its backups.
- **Power box panel:** a power box gets a panel with its voltage, current and power, a switch for each 12 V output, and
  its dew heaters with their heat (or **Auto**, where the box can do that). Switching an output off asks first, **Lock**
  keeps one always on (the mount's or the mini PC's, say), and outputs can't be switched while a plan runs. It works
  with drivers that use INDI's standard power controls, in INDI 2.1.7 or newer. **Connect equipment** now connects the
  power box too, a few seconds before the rest; choose **None** in the panel if you'd rather it didn't. **Disconnect
  equipment** leaves it connected, as some boxes switch everything off and on when they connect again.
- **Camera settings restored on connect:** tick **Restore on connect** beside a camera's setting in its driver settings
  (⚙), such as its read mode or USB traffic, and NOVA sets it every time the camera connects, for cameras that start
  with the driver's own. Only what you tick is kept, and a **Restored on connect** tab lists it.
- **Installing on a computer you've set up your way:** `setup.sh --minimal` installs only NOVA, a plate solver and, if
  there's none, INDI. It leaves out Avahi, polkit, the hotspot, webcam, terminal and Bluetooth packages, doesn't touch
  the network, firewall or time settings, and lists what it left out. It's remembered; `nova setup --full` adds the rest.
- **Your own PHD2:** `nova setup --own-phd2` makes NOVA use the PHD2 you run yourself (one you built, say) and never
  start its own. `--nova-phd2` switches back.

### Changed

- **Power boxes and accessories:** power boxes say so in the Equipment list, with their own icon, and anything else NOVA
  has no panel for is an **Accessory** with an icon, instead of "Other" without one.
- **Save a plan before it's finished:** a plan only needs a name to be saved or downloaded, so you can add targets,
  coordinates or frames later. Starting it still needs all of them.
- **A plan you can read at a glance:** each target in the Plan tab is a card in its own colour, saying its name, when it
  runs, its frames and how long they take. **Change** opens one to edit, one at a time. The settings for the whole
  night (Start, Between frames, At the end) are a line each until you open them, and gain, offset, bin and type are
  behind a link. While a plan runs, the target being imaged is the one open.
- **Weather station:** **Automatic** no longer picks a mount whose driver also offers weather (OnStep's does, with or
  without sensors). If your mount does have weather sensors, choose it in the Observatory box.

### Fixed

- **Your own INDI and PHD2 services are left alone:** installing or updating NOVA replaced an `indiserver.service` or
  `phd2.service` of your own with NOVA's, and with `--own-indi` it also switched INDI off. With `--own-indi`, and for
  PHD2 always, yours now stay as they are and keep running through `nova stop` and `nova uninstall`. Without it, an
  `indiserver.service` that was there is kept as a copy beside NOVA's.
- **Equipment from drivers you've removed:** removing a driver in Drivers… now sets the roles that used its devices to
  None, so NOVA doesn't go on looking for them, and saving a profile leaves them out. In the profile in use, a device
  that isn't there says **(not found)**; press **Save current** to take out one whose driver is gone. A device that's
  only unplugged stays.
- **Setting up on Arch when PHD2 doesn't build:** `nova setup` stopped there, before installing NOVA (with wxWidgets
  3.4, say). It now carries on without PHD2, says so at the end, and tries it again the next time you run it.

## [0.6.0] - 2026-12-26

### Added

- **Plans as files:** **File ▾** in the Plan tab downloads the plan on screen to your computer and uploads one made
  elsewhere, so you can plan on another computer (one running NOVA's simulator, say) and take it to the telescope. An
  uploaded plan is checked, saved with your other plans and opened for you to look over. **New**, **Open** (now a window
  showing what's in each plan) and **Save** are in that menu too, and **Delete** is now a trash can.
- **Stretch controls:** **Stretch ▾** in the Image tab has a histogram of what's on screen and sliders for the black
  point, brightness and white point; the picture changes as you drag them. They follow each frame's sky and noise, so one setting suits the whole night, the
  live stack included; **Auto** goes back.
- **Crashed drivers:** when an INDI driver crashes over and over and INDI stops restarting it, NOVA says so in the
  Activity log and marks it **crashed** in Drivers…, instead of its camera or mount just not showing up.

### Changed

- **Terminal:** a line at the top says which user the shell is and that `sudo` wants that user's Linux password, not
  the NOVA password.
- **Panels and image history that tuck away:** a pin at the top of each replaces hiding them. Unpinned, they wait as a
  strip at the edge and slide in over the page when you point at it (or tap it), so the picture never moves. The
  panels' strip has an icon for each panel, with a dot when a device drops out or the guide star is lost.
- **A tidier Image tab:** the toolbar is grouped (take, look, solve, file, view) and shorter: opening, the FITS header
  and the download are in **File ▾**, colour and preview resolution in **⚙**. The heading above it is gone, so the
  picture gets that space.
- **Easier to read:** text is a little larger, secondary text is lighter, and buttons, fields and corners are the same
  size throughout.
- **Colours that always mean the same:** gold is the main action and what's chosen, green is connected or going well,
  blue is busy, orange wants a look, red stops or has failed, and grey is off. A device that isn't connected has a
  ring instead of a filled dot.

### Fixed

- **Stuck on "NOVA connecting" with an OnStep mount:** without a weather sensor its driver sends "not a number" for the
  temperature, humidity and so on, and NOVA cut the web page off each time it passed them on. Such values now count as
  no reading, from any INDI driver.
- **Polar alignment's picture blinking out** at every frame: it now stays until the next one is ready. The picture's
  outline lights up briefly as a new frame comes in, and a line above says how long ago that was.

## [0.5.1] - 2026-12-17

### Added

- **Your own INDI server:** `nova setup --own-indi [HOST:PORT]` makes NOVA use an INDI server you already run (your own
  build or systemd unit, or another computer) and switches NOVA's own off for good: updates and `nova restart` leave
  INDI alone, Drivers… points you to your server, and `nova doctor` checks it answers. `--nova-indi` switches back.

### Changed

- **A tidier sidebar:** the equipment panels open for the tabs they're used with and fold to one line for the others
  (a hand-opened or folded panel stays so on that tab). The Mount panel's set-once settings (Sun protection, settle,
  the site) are folded under Settings with a one-line summary, everything for Stellarium (From Stellarium included) is
  in its own folded section, and the position reads more compactly
  (RA and Dec side by side).
  Panel headers show only what tells you something (parked, the filter in use, the focuser's position, the camera's
  temperature), not "Not connected" or "Ready". Help text is behind a small ⓘ. NOVA's guider folds its camera and
  profile, and its calibration, to one line each, puts Loop, Calibrate, Guide and Stop on one row with the RMS and
  graph under it, puts the exposure, binning and gain under Guide camera settings, and the RMS figures show once there are guide
  steps. The Camera panel puts the exposure first, with
  Cooling and Settings folded below it. The Focuser panel puts **Autofocus** right under the position, with its
  settings, filter offsets and saved positions folded below. On the Image tab, the frame's numbers fold into **Image stats**,
  whose folded line still shows the HFR and star count. The Guider panel no longer has a Dither button (sequences dither; the Guiding tab still can). The Guiding tab's side column folds the Assistant's result,
  the calibration, PEC and backlash, and the guide logs to one line each.

## [0.5.0] - 2026-12-16

### Added

- **Curved horizons:** in a site's Horizon editor, a point's handles can be dragged out to bend the skyline smoothly
  through it (Bézier curves; straight by default), and clicking the chart adds a point there. Tonight's list, the sky
  chart and sequences follow the curve.
- **Horizon labels:** names such as "House" or "Big oak" placed anywhere round a site's sky, in the Horizon editor,
  and shown on the Targets sky chart to help find your way.
- **Phases on the sky chart:** the Moon is drawn as it looks (a crescent, half or gibbous, lit on the Sun's side), and
  Venus and Mercury show their phases once zoomed in far enough to see their discs.
- **Webcam Night boost:** the Webcam tab can average the last 2, 5 or 10 seconds of frames and brighten them, to see
  the rig on a dark night without an infrared light. It's done in the browser, so the mini PC does no more work;
  Snapshot saves the boosted picture.
- **Asterion plate solving:** setup offers [Asterion](https://github.com/asterion-solver/asterion) as well as ASTAP
  (`nova setup --solver asterion`, and `--solver astap` to go back). It answers ASTAP's command line, so NOVA
  solves with it the same way, much faster when solving blind. NOVA's log and `nova doctor` name it.
- **Your own horizon:** each site can have its trees and houses (Site → Horizon…), made by pointing the telescope
  at the tops of them, importing a N.I.N.A. or Stellarium horizon file, or typing and dragging points, with a margin
  for setting up in a slightly different spot. The Tonight list only counts time clear of it, the altitude and sky
  charts show it, and sequences wait for a target to come out from behind it, ending a target that goes behind it
  for good.
- **Roof and weather:** NOVA works with an observatory's roll-off roof (or a dome's shutter) and weather station
  through INDI, in a new Observatory box (Roof in the compact layout). The roof only closes with the mount parked,
  and the mount doesn't unpark under a closed roof. A sequence opens the roof and unparks before the first target,
  closes it at the end, and closes up as soon as the weather turns unsafe (abandoning the frame running), opening
  again and re-centring once it has been safe for a while (15 minutes by default). A sequence that fails parks and
  closes the roof too. The simulator has a roof and a weather station, with buttons to change the weather.

### Fixed

- **The Moon and planets at another time:** with the Targets chart set to another time, searching for the Moon or a
  planet placed it where it is now, not where it is then. The search now uses the chart's time, and a Moon or planet
  that's already the target moves (with its frame) when the time changes.
- **Running setup again:** `nova setup` no longer asks about PHD2 or the GSC catalogue when they're already
  installed, and leaves a NOVA built from its source as it is, instead of replacing it with the latest release
  (which could be older). With only plate solver options (`nova setup --solver asterion`) it changes just the
  solver, without going through the packages again.
- **Arch without `hostname`:** the setup, install and doctor scripts, `nova` and the `.local` check used the
  `hostname` command, which Arch doesn't install by default. They use `uname -n` now.
- **StellarMate OS:** `setup.sh` stops with an explanation on systems built on Arch that don't use Arch's own
  packages (no `[core]` in `/etc/pacman.conf`), instead of failing with "target not found" for every package.
- **Loading the profile in use again:** after starting other drivers, picking the profile marked in use did nothing.
  It now has a **Load again** button, which goes back to exactly that profile's drivers and devices.
- **Compact layout buttons:** the zoom and Solve buttons on the Image view have labels (Zoom/Fit, Solve), and the
  Solve tooltips no longer name ASTAP, since it may be Asterion doing the solving.

## [0.4.5] - 2026-12-13

### Added

- **Update from the page:** the release notes dialog has an **Update** button that installs the new release (as
  `nova update` does) and reloads the page when NOVA is back. Not while something is running; a failure shows why.
  It needs this release's installer once (`nova update` in the terminal), then works from the page.
- **Exposure presets:** clicking an exposure box (the Image tab, the Camera panel, the Plan's rows) opens the usual
  times, 1 s to 10 min, to pick from, and a DSLR's shutter speeds when NOVA offers them. The box also takes a shutter
  speed typed as 1/250.
- **DSLRs are set to RAW** when they connect, if their driver is on a JPEG size. A DSLR that still sends JPEGs while
  saving to its own memory (a Canon EOS R8 always does) is switched to save to its memory card, which gives RAW; if
  they're still JPEGs, the activity log says to set RAW in the camera's menu. The user guide notes that some cameras
  (the R8) ignore ISO from NOVA, so it's set on the camera.

### Changed

- **The Mini PC box's update controls** are on a line of their own, labelled **Updates**: **Check for updates**
  and **check daily**, with when it last checked.
- **The rotation and flats pop-ups close by themselves** a few seconds after they finish (kept as it is, turned
  into place, flats done); a failure stays until it's dismissed.
- **A DSLR's list of shutter speeds under 1 s** (1/50…) is gone when NOVA can read its mode dial (Canon, Nikon):
  on M they don't work, and on B bulb times them. NOVA now reads a Nikon's mode too. Where the speeds are still
  offered, they're in the exposure box's presets, not a second list beside it.

### Fixed

- **Changing a DSLR's ISO** shows in the activity log (it was a blank line).
- **Guiding kept running through parking and flats**, chasing a guide star that was gone and sending full-length
  corrections to a parked mount (and spoiling the night's guiding numbers). It's now stopped before parking (by
  hand, at the end of a sequence, or before a shutdown) and before flats.
- **A GoTo while the mount is parked** says to unpark it first, instead of resending the site and time and
  trying again several times.

## [0.4.4] - 2026-12-12

### Added

- **Restart a driver from the Drivers dialog:** a ↻ button on each ticked driver, for devices switched on or
  plugged in after their driver started (many INDI drivers only look for devices when they start). Not while a
  camera on that driver is taking a frame.

## [0.4.3] - 2026-12-11

### Added

- **DSLR and mirrorless cameras plugged in after the driver started** (Canon, Nikon, Sony, Fujifilm): their INDI
  drivers (gphoto) only look for cameras when they start, so a camera plugged in or switched on later was never
  found, and one unplugged and plugged back in was left with a dead link. NOVA now notices such a camera arriving or
  leaving on USB, restarts its driver, and connects it again. A device that comes back and refuses its first
  connection (a camera just switched on) is tried once more.
- **DSLRs stay awake while connected:** their own auto power off (30 s on a Canon EOS R8) put them to sleep between
  frames. While one is connected and idle, NOVA sends it the ISO it already has every 15 seconds, which keeps it
  awake. On a Canon EOS it also turns auto power off off, and **Disconnect equipment** puts back what it had.
- **ISO for DSLRs** in the Camera panel (and on the compact layout's shooting bar, in place of gain), and an ISO
  column in place of gain and offset in the Plan tab when the camera is a DSLR.
- **Exposures under 1 s with a DSLR:** with the mode dial on M, INDI's DSLR driver takes them at the camera's own
  shutter speed, which fails on some cameras (a Canon EOS R8: the picture is taken but never found); on B (bulb)
  they work. The failure now says to set the dial to B, and the activity log suggests it when a Canon connects on
  another mode. On M, the camera's shutter speeds under 1 s (1/50…) can be picked next to the exposure time.
  Automatic flats with a DSLR stay at 1 s or longer.

### Fixed

- **DSLR exposures failed every time** (*"Please update the CCD Information…"*, then *Exposure failed*): their drivers
  won't take a frame until they know the sensor's pixel size, and they only learn it from a frame. NOVA now gives the
  driver the sensor typed in under **Optics** every time the camera connects (after a restart the driver can show the
  pixel size it saved without using it); the sensor can be typed in with the camera connected. Without one, the
  failure now says what to do.

## [0.4.2] - 2026-12-10

### Added

- **12- or 24-hour times** (⏻ → *Clock on every browser*): every time in the page (the log, image times, the
  Targets chart and list, the Plan tab, file dates) can show as 12-hour or 24-hour. It's one setting on the mini PC,
  so every browser follows it. **Automatic**, the default, leaves it to each browser's language, as before. The time
  boxes (the Plan tab's *Start after*, *Stop at* and *Stop at a set time*, and the Targets page's *Show the sky at*)
  follow it too, and take times typed either way ("21:30", "9:30 pm", "9pm"). The clock at the end of each
  box opens a picker: tap an hour (and AM or PM), then the minutes.

## [0.4.1] - 2026-12-09

### Added

- **Building INDI yourself** (Debian, Raspberry Pi OS, Ubuntu): the install guide shows how to build INDI and your
  equipment's drivers from INDI's own source, for when the ready-made packages are broken. `setup.sh` notices INDI
  built this way and leaves it alone (it then leaves out PHD2, whose packages would overwrite it), and `nova doctor`
  shows it as built by hand.
- **Set up the optical train with the equipment away** (indoors, before a night out): the optics presets, each
  camera's sensor and the gain and offset it connects with, the filter names and the filter offsets can all be set
  with nothing connected, and are given to each device when it connects. A camera NOVA has never seen can be added
  by name, with its sensor typed in; what it reports when it connects replaces that. Filter names are now kept by
  NOVA as well as the wheel's driver (**Rename filters…** in the Filter wheel panel), so the Plan tab keeps its
  filters with the wheel away, and filter offsets follow a renamed filter.

### Fixed

- **Phones, planning ahead on the Targets page:** with another time shown, the bar across the top made the whole
  page wider than the screen, so the chart's middle and half the toolbar were off to the right. The page now keeps
  to the screen's width, and on a phone the bar shows just the time and *Back to now*.
- **Phones, guiding:** the guiding graph over the image sat under the shutter. It's now above it.

## [0.4.0] - 2026-11-12

### Changed

- **Calibrate carries on into guiding** (NOVA's guider): when the calibration finishes, guiding starts, instead of
  going back to looping. So calibrating and then slewing to a target leaves guiding on when the mount gets there.
  Press Stop after calibrating to stay unguided.
- **Live stacking takes frame after frame by itself:** with Live stack on, Expose (or the shutter) keeps taking
  frames until Abort. Before, it took one frame and stopped unless Loop was also on. Loop shows as on while live
  stacking. A new frame only starts another on the browser that pressed Expose, and never while a sequence runs.
- **Compact layout (phones and tablets):** the flat panel has its own icon in the equipment rail (*Flats*), like
  the mount and camera, instead of sitting at the bottom of the Equipment drop-down. The *Pop out* buttons (guide
  graph, webcam) are gone there: the compact layout has no floating windows for them to open.
- **Guiding resumes after a slew made by hand:** with guiding on, **Slew**, **Centre** and a GoTo from Stellarium
  now stop guiding first and start it again when the mount gets there, on a star in the new field (as sequences
  already did). Before, guiding was left running through the slew and lost its star. It isn't restarted when the
  slew fails or is stopped.
- **Predictive PEC's *PE period* is a hint:** a period you enter was used exactly, so a figure a few percent out
  left the model drifting out of step with the mount. Now the real period is looked for within 10% of it once two
  cycles have been seen; a second period elsewhere is still found, and a hint with nothing near it is dropped.
- **A wrong clock on the mini PC is caught, and can be set from your device:** with no internet (a dark site, the
  hotspot) nothing corrects the mini PC's clock, and targets' positions, twilight and the mount's GoTos all come from
  it. The page now compares it with the clock of the phone, tablet or computer it's open on, and when they're more
  than a minute apart says by how much and offers *Set it from this device* (a connected mount is sent the new time
  too). A clock that's set from the internet is left alone. Needs the install run again (it adds the permission);
  `nova doctor` checks it.
- **A serial device plugged in after Connect connects by itself** (a flat panel, say): when a new USB serial port
  appears, NOVA connects the chosen devices that aren't connected, finding the new port, without *Scan Ports*.
- **"USB link is failing" only for real failures:** it counts a device dropping off USB and the kernel's USB errors,
  no longer plain resets. ZWO's cameras are reset at the start of every exposure, so a camera taking flats or
  looping set it off while working perfectly. It now warns at 3 in a minute, and no longer suggests a camera
  shouldn't share a hub "with the main camera" when it's the main camera.
- **Phone top bar:** the logo is the star alone and the profile chip its dot and arrow, so the Image | Targets
  tabs no longer overlap them. The profile's name is in the Equipment sheet the chip opens.
- **Mini PC tab on a phone (or any narrow screen):** the page scrolls as a whole, with Storage at its full height
  instead of in a small box of its own to scroll.
- **The power and network buttons are drawn icons** instead of the ⏻ and 📶 characters, which some phones'
  fonts don't have (they showed blank).
- **The driver server (INDI localhost) has moved from the top bar to the Mini PC box**, shown as *Drivers*
  at the end of the CPU line.
- **Sequence is now Plan** in the desktop layout's tabs (and the view's title), the same as the compact layout.
- **Mini PC and Activity are separate tabs** in both layouts: Mini PC holds its health, terminal, diagnostics and
  the new file browser; Activity the whole log (the tab's dot still says a warning or error came in).
- **Storage has moved to the Mini PC tab** (from the Camera panel), beside the file browser: where frames are saved,
  ejecting the USB drive and copying a night to it.
- **The file browser shows a USB drive whenever one is plugged in**, mounting it the first time it's browsed, not only
  while frames are saved to it. Its tab comes and goes as it's plugged in, pulled out or ejected.

### Added

- **NOVA says when a newer release is out:** the mini PC asks GitHub once a day, and when there's a newer release
  an *Update* button appears in the top bar and the Mini PC box says so beside NOVA's version. Either opens the
  release's notes and how to update (`nova update`). It only tells: NOVA never updates itself. *Not now* puts a
  release away; *Check now* and *Check daily* (to turn it off) are in the Mini PC box.
- **Plan ahead on the Targets page:** *Time* in the chart's toolbar shows the sky at another moment (tonight
  before it's dark, or another night): type a time, drag along the night, or jump to sunset, dark, the middle or
  dawn. The chart, Sun, Moon and planets, the target's altitude, the Tonight list and the altitude chart follow it,
  and the chart stays on the target as the sky turns.
  It can't be mistaken for now: a *Planning view* bar, a dashed border round the chart, the mount not drawn, and
  Slew, Centre and Match rotation off until *Back to now*. Add to sequence still works.
- **`nova stop` and `nova start`:** stop NOVA, INDI and PHD2 to use the equipment with another program (KStars,
  say), and start them again. They come back when the computer starts unless stopped with `nova stop --boot`.
- **`nova uninstall`** removes NOVA: its services, program, permissions and firewall openings. Settings are kept
  unless you add `--purge`; your pictures and the programs installed alongside (INDI, ASTAP, PHD2) are never touched.

- **The mount in 3D** (Mount panel, *3D view*): the mount and telescope drawn where they are now, on their tripod:
  the polar axis at your latitude and both axes turned as the mount reports, so the side of the pier and how near
  the meridian it is show at a glance, and a slew or meridian flip can be watched. Drag to look round it, scroll or
  pinch to zoom; *Pop out* keeps it in a small window over every tab. A likeness (a ZWO AM3-style mount with a small
  refractor), in red in night mode, and loaded only when opened.

- **NOVA's guider has more of what other guiders have** (all in Guiding settings):
  - **Auto exposure**: chooses the guide exposure, between a shortest and longest, to keep the star near a target SNR,
    longer when it fades or is lost.
  - **Brightness jumps** are skipped: a frame whose guide star suddenly brightens or fades by more than 50% (a
    satellite, a cloud edge, another star) isn't corrected; a lasting change is accepted after five frames.
  - **Lowpass2** for Dec, besides Resist Switch: corrects to a line fitted through the recent errors.
  - **Off-axis guider**: the calibration turns with the main camera (its rotator, or plate solves), so turning the
    camera doesn't need a new calibration; *Reversed* for a guide image that turns the other way.
  - **Comet guiding**: the lock position moves at the object's RA and Dec rates (″/h).

- **Files** in the Mini PC tab: the image folders on the mini PC (and a mounted USB drive), night by night. Open a
  FITS file in the Image tab, view a picture (a live stack's PNG) in a new browser tab, or download any file to the
  device you're using. Each frame has a thumbnail (made once on the mini PC, then kept), and 🗑 deletes a file or a
  folder with everything in it after asking for NOVA's password, every time (nothing can be deleted without a
  password set). Image → Open ▾ → From the mini PC is the same browser, showing just FITS files.

- **Turn the planned frame on the chart:** the yellow target frame's label shows its rotation (*Target 35.0°*),
  and a small right angle just outside its bottom-right corner turns it by dragging, to the nearest half degree.

- **Compact layout for phones and tablets:** the image fills the screen, with the bars and controls floating over it
  and most able to be put away (everything but the top bar and the shutter, with a tap on the image). Icons open the equipment
  panels, sliding out over the image; the top bar has your equipment profile and **Image** | **Targets**; the shutter
  has the mode (Preview, Live stack, Autorun), the exposure, Loop and Save. It's the same NOVA: the same panels,
  settings and live state. Phones and iPads use it automatically; ⏻ → *Layout on this browser* picks
  **Automatic**, **Desktop** or **Compact** per browser.

- **Live stacking** (optional): frames stacked as they come, so the target builds up on screen. The Image tab's
  **Live stack** switch stacks Expose and Loop frames, and **Frame** | **Stack** picks which is shown (the pop-out
  follows); a sequence target with **Live stack** ticked has its frames stacked and the stack saved (FITS and PNG,
  in its `Stacked` folder) when it ends. Frames are lined up on their stars, so dithers and meridian flips don't
  matter; satellite trails are left out, as are frames with too few stars lining up (clouds) or fat stars (wind,
  focus). The frames themselves are saved as always.

- **Back up and restore settings** (⏻ menu): all of NOVA's settings in one zip (sites, optics, equipment profiles,
  sequences, the guider with its calibration and darks, notifications, the password, the driver list and the
  hotspot), to keep or to move to another mini PC. Restoring replaces every setting with the backup's and restarts
  NOVA to finish.
- **Diagnostics zip** (Activity tab, Mini PC box): one download with what's needed to look into a problem or attach
  to a bug report: NOVA's activity and service logs, the INDI drivers' log, the kernel's USB messages, `nova doctor`,
  the system and NOVA's settings, with passwords, tokens, the Bluetooth code and the sites' coordinates blanked.
- **Failing USB devices named:** when the kernel resets or drops a USB device 5 or more times in a minute (a guide
  camera on a bad cable or a shared hub, say), the activity log names it and suggests checking its cable and hub.
  The install adds NOVA's user to `systemd-journal` so it can read the kernel log; `nova doctor` checks it.

### Fixed

- **A saved colour stack opened in grey:** a live stack's FITS holds three planes (red, green, blue), and opening
  one in the Image tab read only the first, so it showed as mono ("no Bayer pattern in header"). Colour files of
  three planes, NOVA's own stacks and other programs', now open in colour, thumbnail included; *Mono* still shows
  them in grey. The file browser's thumbnails of them are in colour too (ones made before are made again).
- **Targets: the planned frame was sized for the guide camera:** with a guide camera connected (for NOVA's
  guider), the frame and the mount's frame on the chart used the first connected camera in the list, which could be
  the guide camera with its guide scope, so they came out smaller than the plate solve's box. They now use the
  imaging camera unless you pick another in *Framing*.
- **Polar alignment on the pole, started again, turned RA a second 90°:** a run leaves RA turned, and starting
  again began from there and turned the same again, swinging the telescope down towards the tripod. Now it first
  turns RA back to where the last run started (also after a Stop part way through the turn), and makes its turn
  from there. When it can't tell how far RA is already turned (NOVA restarted, or the mount moved since) it doesn't
  turn RA, and asks for the mount to be sent home first.
- **Finding a serial device on another port** (when its driver's own port fails) set the driver's port to the
  port list's short name (`1a86_USB_Serial`, say) rather than its path, so it never connected, and left the driver
  pointing nowhere. It now picks the port from the list, as *Scan Ports* and a click do by hand.
- **A device that had failed to connect gave up on the next try straight away**, taking the old failure for the
  answer, while its driver was still connecting (a serial device just plugged in takes several seconds). The flat
  panel showed "Could not connect" and then connected anyway. NOVA now waits for the answer to its own request.
- **Guiding settings changed in quick succession undid each other:** the second change was built on settings up to
  a second old, so it put the first one back. Each change now builds on the last, and they're saved in order.
- **Equipment list:** a device with several roles (*Camera, Filter wheel, Guider*) squeezed its name into a column
  of letters. The roles now wrap onto a second line and the name stays whole.
- **Drop-down menus** (Layers, Time, the power menu): the cut corner is see-through instead of a dark square, and
  the power menu has no sideways scrollbar.
- **A driver's refusal says why:** when a driver refuses a command (the Gemini flat panel's cover before its open
  and closed positions are set, say) the error now carries the driver's own reason ("Flatpanel not ready. Click the
  configure button to start configuration.") instead of only "reported an error for CAP_PARK".

## [0.3.22] - 2026-10-24

### Changed

- **No Simulators switch:** the simulators are ordinary drivers now, running when they're in the driver list
  (Drivers…), and equipment profiles switch between them and real equipment: loading one starts its drivers and
  stops the others. Profiles saved before this need saving again.

- **Image tab, loading:** while a frame is still on its way (slow on a weak Wi-Fi link: the history thumbnail
  arrives first) the viewer says **Loading image…**, and if it couldn't load, says so, instead of showing the
  previous frame dimmed with no explanation.
- **Sequence tab:** the current-exposure line stays put for the whole run (between frames it shows what's
  happening, e.g. autofocus), so the page below no longer jumps up and down as autofocus, slews and dithers run.
- **Guiding tab:** the RMS and peak figures sit beside the big guiding graph, instead of in the side column.
- **Altitude chart key:** a key along the top says what each line is: the target, the minimum altitude ("Above
  30°", dashed yellow), the Moon (dashed grey) and now.

### Fixed


- **A guide camera that drops out:** when the guide camera stops sending frames (an ASI120 sharing the ASI2600's
  USB hub kept being reset), NOVA's guider used to stop with "Guiding stopped", or wait up to two minutes for a lost
  frame first. Now a guide frame more than 15 s late counts as lost, NOVA says plainly that the camera stopped
  sending (and to check its cable and hub), waits for it to come back, reconnects it and carries on guiding with the
  same calibration and lock position. It gives up after 5 minutes.
- **Equipment profiles keep what was connected:** a role with nothing in it is saved as None (each device picker has
  **None** too), so loading the profile doesn't connect, say, a simulated rotator just because a simulator driver is
  running. Profiles now also keep the guider (NOVA's or PHD2) and its guide camera.
- **Streaked stars after a GoTo:** drivers report a slew finished when they next poll the mount, which can be
  before it has stopped, so the settle time sometimes ran out with the mount still moving and centring frames came
  out streaked. NOVA now waits until the mount's position holds still, then settles.
- **Sequences that can't guide say so:** when guiding couldn't start at a sequence's start (with NOVA's guider:
  no guide camera), the only sign was "Guiding skipped: PHD2 isn't connected", even with PHD2 not in use. Now the
  warning gives the real reason, a running sequence says once that its frames are unguided, and it still starts
  guiding before the next frame as soon as it can.

## [0.3.21] - 2026-10-23

### Removed

- **Mount limits (from 0.3.20):** they stopped GoTos working. NOVA no longer checks or sets altitude limits beyond
  the horizon. A mount that was given limits by 0.3.20 keeps them in its own settings: switch them off in its
  driver settings (ZWO AM5: Altitude Limits).

## [0.3.20] - 2026-10-23

**Withdrawn:** its mount limits stopped GoTos (see 0.3.21). Use 0.3.21 or later.

### Added

- **Mount limits:** a lower and an upper altitude (Mount panel, Limits) to keep the telescope off the tripod and the
  pier: near the zenith the camera end swings down towards the legs. GoTos outside them (NOVA's and Stellarium's)
  are refused with the reason, every move is watched and stopped at a limit if it's heading further out (whoever
  started it), and sequences wait while a target is outside them and move on once it leaves. NOVA writes them into
  the mount's own altitude limits too where its driver has them (ZWO's), so they hold without NOVA.

### Fixed

- **Turning RA at the pole could keep going:** NOVA turns the RA axis until the RA the mount reports has changed
  by the amount wanted, but right at the pole (a mount at home reports Dec 90°) that RA hardly changes, so polar
  alignment on the pole started from home turned the mount far past 90°. It now first steps just off the pole in
  Dec alone (slowly, to Dec 89.7°, watching the reported Dec), then turns RA watching the reported RA, and won't
  turn RA at all right at the pole. Both moves stop the mount at once if the reading stops changing for 2 s.
- **Turning RA lands on the angle:** the RA a driver reports lags the mount (it's read about once a second), so a
  turn watched only by its reading overshot. NOVA now measures the real speed from the readings and stops early by
  how far the mount will have moved since the last one. It also stops the mount if the reading jumps further than
  any mount moves, reverses, or goes backwards.
- **Hand moves that didn't stop:** a ZWO AM3 (over Bluetooth) carried on moving after NOVA turned its motion off,
  so stepping off the pole kept going south through the whole polar alignment. Every hand move (polar alignment's
  and the Mount panel's buttons) now also ends with a full abort, which the mount obeys, then NOVA watches the
  position for a moment: if it's still moving, it aborts again and says so. Tracking is put back as it was.
  A Mount panel button held through a Wi-Fi hiccup now has 2 s (was 1.2 s) before NOVA stops the move.

## [0.3.19] - 2026-10-23

**Withdrawn:** polar alignment on the pole, started from the mount's home position, could turn the mount far
past 90° (see 0.3.20). Use 0.3.20 or later.

### Fixed

- **Polar alignment on the pole, from home:** with the mount already at the pole (its home position), NOVA now
  takes the first frame there and turns RA once, by 90°. Before, it first made a GoTo to a point beside the pole,
  which could swing RA up to half a turn round to Polaris's side, and the 90° turn on top could take the scope
  down near the tripod.

## [0.3.18] - 2026-10-22

### Added

- **Equipment profiles:** save the equipment in use (the device for each role, the INDI drivers, the Simulators
  switch and how the mount connects) under a name, and load it later in one go, like the site and optics presets.
  In the Equipment panel under Connect equipment; loading one (while disconnected) starts its drivers, stops the
  others and chooses its devices, ready for Connect equipment.
- **NOVA on the Home Screen:** added to an iPad's or phone's Home Screen (Safari: Share, Add to Home Screen),
  NOVA opens as its own full-screen app, without Safari's bars or its swipe-down that leaves full screen by
  accident. The Full screen button hides there, as it's not needed.

### Changed

- **Bluetooth mounts are locked to your NOVA:** each NOVA has its own code for the mount, and the first time it
  connects the Mount panel asks you to press the mount's **BT** button; after that the mount remembers it. NOVA
  only connects to the mount you picked (no more "the first ZWO mount found"), so at a site with several ZWO
  mounts it can't take over someone else's, and another NOVA can't use yours without someone pressing its button.
  When the search finds several mounts, the panel says to pick yours by name.

## [0.3.17] - 2026-10-22

### Added

- **ZWO mounts over Bluetooth:** an AM3, AM5 or AM7 can connect without its USB cable. In the Mount panel set
  Connection to Bluetooth and pick the mount from the ones found in range; Connect equipment then connects it over
  Bluetooth, and NOVA keeps the link up (reconnecting if it drops) until Disconnect, which frees the mount for
  ZWO's phone app again. A small helper (`nova-mount-ble.py`) offers the mount's Bluetooth to INDI's
  `indi_lx200am5` driver as a serial port, so the driver works as it does over USB. `nova setup` installs BlueZ and
  Python's Bleak and turns Bluetooth on; `nova doctor` checks them.
- **Dew heater switch:** cameras with an anti-dew heater around the window (ZWO's cooled Pro cameras, such as the
  ASI2600MC Pro) get a Dew heater switch in the Camera panel, under the cooler. The INDI driver only offers it as
  an "AntiDewHeater" number among its controls, which was easy to miss.

### Changed

- **Camera cooler:** a switch instead of the "Cooler on" / "Cooler off" button, so it's clear at a glance whether
  the cooler is on.
- **Image tab:** the HFR trend's space under the image is kept from the first frame (and on frames with no stars), so
  the page no longer jumps when the chart appears.

### Fixed

- **The clock on networks that block Ubuntu's secure time servers:** Ubuntu's chrony only trusts its NTS
  servers, which need TCP port 4460 as well as UDP 123, so behind many home routers the clock was never set.
  `nova setup` adds the ordinary public servers (pool.ntp.org) as a fallback, used only while no secure server
  answers.

## [0.3.16] - 2026-10-20

### Changed

- **Optics presets are shared by every camera:** another camera on the same telescope just picks the same
  preset instead of having it typed in again. Each camera still remembers its own choice, the list says which
  other cameras use a preset, and changing one changes it for all of them. Presets saved per camera are pooled
  (a name two cameras used for different optics gets the camera's name added).

## [0.3.15] - 2026-10-20

### Added

- `nova doctor` checks the clock: says when the time zone is still UTC (Ubuntu Server's default) and how to
  set yours, and whether the clock is synced from the internet.
- INDI CCD Simulator: a "Sensor like" list in its driver settings (Simulator Settings) sets the resolution and
  pixel size of a ZWO cooled camera (ASI2600, ASI2400, ASI6200, ASI071, ASI294, ASI1600, ASI183, ASI533, ASI585).

## [0.3.14] - 2026-10-20

### Added
- **"Mini PC ready" notification:** after a boot, once NOVA is up and the network with it, your phone is told,
  with the address to open (Notifications: *the mini PC has started and NOVA is ready*, on by default).

## [0.3.13] - 2026-10-20

### Fixed
- **`nova update` from NOVA's own terminal** finishes: the install stops NOVA, which ended the terminal and the
  install with it, half way. Run from there, the installer now carries on as a job of its own
  (`journalctl -fu nova-install-…` follows it); NOVA restarts and the page comes back.

## [0.3.12] - 2026-10-20

### Added
- **A terminal on the mini PC** in the Activity tab's Mini PC box: run `nova doctor`, `journalctl`, `sudo apt …` from
  the browser, with colours, resizing and programs like `htop`. Only once a NOVA password is set, and only for a
  browser signed in with it. It uses ttyd (setup installs it), started while a terminal is open and listening on a
  file only NOVA's user can open, never on the network.

### Fixed
- **A fresh install couldn't save anything** (settings, sites, optics, equipment, even frames: "Access to the path
  '/opt/nova/nova' is denied"). With no `~/.config` folder yet (a new Ubuntu Server user), .NET gave no settings
  folder, so NOVA used `nova` relative to `/opt/nova`. It now always uses `~/.config/nova`, made at start.

## [0.3.11] - 2026-10-15

### Fixed
- **The mini PC stays at `<name>.local`:** Avahi sometimes renamed itself `<name>-2.local` (at boot, or after a
  network change) and never changed back. A check every 30 seconds (`nova-mdns.timer`, added by the install) now
  sets the name back.

## [0.3.10] - 2026-10-15

### Added
- **Focuser backlash for every move:** the autofocus settings' backlash now applies to all focuser moves (filter
  offsets, In/Out, Go to and saved positions, not just autofocus), and *Final approach* chooses whether moves finish
  inward (as before) or outward, for a focuser whose load pushes it in. Like NINA's overshoot method.
- **Change refocus and end-of-night settings while a sequence runs** (*Refocus when* and *At the end*, including
  when the night ends), as well as the frame counts.
- **Clearer meridian flip timing:** the Sequence tab shows when the flip will actually happen (flips wait for the
  frame running then: "flip ≈ 22:31, after this frame (latest 22:41)"), and the log warns about 5 minutes ahead, as
  does a phone notification (Notifications: *a meridian flip is about 5 minutes away*, on by default).

### Changed
- **NOVA's own guider is the default on a new install** (PHD2 is still installed and one click away in the
  Guider panel). An install that's been used already keeps the guider it had.
- New sequences refocus when the temperature moves 2 °C (was 1 °C).
- *Reverse Dec after flip* is on for ZWO AM mounts (NOVA's guider), including setups that already had the AM defaults.
- The guiding verdict (seeing-limited, chasing…) is worked out every 30 seconds instead of every second, so it
  doesn't keep changing.

### Fixed
- **Copying a night to a USB drive could leave damaged files.** Linux kept much of each copy in memory to write
  later, so the copy "finished" early, and a drive unplugged before then kept files of the right size with only their
  start in them; a later copy then skipped them as already there. Every file written to the drive (copies, and frames
  saved straight to it) is now flushed to the drive before it counts as done, and a file only counts as already
  copied if its size, time and first and last 64 KB match. Copy the night again: damaged files are replaced.
- Night mode: the guide frame (Guiding tab, its close-up, and the Guider panel's) is red too.
- The Camera panel's **Storage** (USB drive, copying a night's frames) shows with no camera connected too.
- The Guiding tab fits the window without a few pixels of scrolling: the guide frame takes whatever height is left.
- The Image tab's Abort button keeps one width while it counts down (and while downloading).

## [0.3.9] - 2026-10-14

### Added
- **Dec backlash compensation** (NOVA's guider, on by default): calibration measures the Dec backlash (how far
  short the South steps come of the North ones), and when a Dec correction reverses, guiding adds that much pulse to
  take up the slack, adjusting it as it goes (more if the star still lags, less if it overshoots). The Guiding tab
  shows the backlash and the pulse; the guide log records it. In the simulation tests it cut Dec RMS by about a
  quarter on reversing Dec corrections with 3 px of backlash.
- **Exposure time on the Image tab:** a seconds box joined to **Expose**, the same setting as the Camera panel's.
- **Docs:** choosing a computer (a used ex-office mini PC such as a ThinkCentre M710q is cheaper than a Raspberry
  Pi kit and ideal for NOVA), giving Ubuntu Server the whole drive (its installer leaves part of it unused), and new
  screenshots.

### Changed
- Sites show by name only (the Site line, the setup guide and the activity log), so screenshots don't give your
  location away; the coordinates show only while the Site section is open.
- The altitude chart's hour labels thin out (every 4, 6 or 12 hours) when it's too narrow for every 2.

### Fixed
- Night mode: text box placeholders, colour emoji (network, pin, folder, lock, map), the direction pad's stop
  square, the pop-out pictures and the zoomed image's overview are all red now.
- Filter wheel buttons fit long names (Luminance, H_Alpha) instead of the text running over.
- The Sequence tab no longer shows a sideways scroll bar that moves a pixel or so.

## [0.3.8] - 2026-10-14

### Added
- **Wi-Fi hotspot fallback:** when the mini PC finds no Wi-Fi to join for 90 seconds, it starts its own network
  (name and password set in the new **Network** dialog: click the network name in the header), reachable at
  http://10.42.0.1:5000. While nobody is on it, it tries Wi-Fi again every 5 minutes; **Start hotspot now** tries it
  out (back to Wi-Fi in 3 minutes if nobody joins) and **Back to Wi-Fi** ends it. Works with Ubuntu Server's
  netplan (systemd-networkd, with hostapd, which setup now installs), NetworkManager and iwd; `nova doctor` checks it.
- **An icon:** a four-pointed star in the browser tab, and for an iPhone or iPad home screen (Share → Add to Home Screen).

### Fixed
- A popped-out window (webcam, image, guiding) no longer ends up off screen when the browser window is made smaller: it stays inside, and goes back where you put it when the window grows again.
- The cut corner of dialogs and pop-outs is see-through (it was a patch of the page's colour over the dimmed page or a
  picture), and the FITS header, driver settings and map dialogs open above any pop-outs.

## [0.3.7] - 2026-10-13

### Added
- **Webcam view:** a USB webcam on the mini PC in a **Webcam** tab, to watch the rig from indoors, with **Pop out** to
  keep a floating view (moved and resized as you like) over the other tabs, and **Snapshot**. It runs only while watched and passes the
  webcam's MJPEG on unconverted, so it costs next to nothing. Setup installs ffmpeg; the install adds NOVA's user to
  the `video` group. **Controls** beside it sets the webcam's own brightness, exposure, white balance, focus and so
  on (v4l2-ctl), kept per webcam and set again when it starts.
- **Image and guiding pop-outs:** **Pop out** on the Image tab keeps the latest image in a floating window over the
  tabs, updated with each frame; on the Guiding tab (or under the Guider panel's graph, PHD2 too) the guiding graph and
  RMS. Moved and resized as you like, and opened without leaving the tab you're on.
- **Targets tab panels:** the target list, framing controls and altitude chart can be moved and resized over the
  sky chart (double-click a heading, or **Layers → Put panels back**, to return them).
- **Drivers dialog filter:** *All installed*, *Ticked* (your equipment's drivers) or *Running* (a device connected
  now), with counts, next to the search.
- **Predictive PEC** (NOVA's guider, RA): learns the mount's periodic error while guiding (its period found
  automatically, or set) and corrects it ahead of time, with a gentler reactive part; for strain-wave mounts like the
  AM3. In the simulation tests it cut RA RMS by about 65% against Hysteresis on a strong periodic error. The Guiding
  tab shows it learning or predicting; the guide log records it; the guiding assistant reports the PE period; built-in
  profile *ZWO AM mount + PEC*.

### Fixed
- The Targets tab's sky chart no longer shows stretched for a moment when opened after the browser window was resized.
- The whole page no longer scrolls a little when the mouse wheel turns over the header: the main area now takes
  exactly the height the header leaves (it was a fixed guess that a slightly taller header overran).

## [0.3.6] - 2026-10-13

### Added
- **NOVA's own guider** (new; PHD2 stays the default): pick **NOVA** at the top of the Guider panel to guide with no
  PHD2 at all. Guide camera and output (the mount's pulse guiding, or a camera's ST4 port), Loop with a live view of
  the guide star, Calibrate (Dec backlash taken up first, the result kept and adjusted for Dec and meridian flips),
  Guide with PHD2's Hysteresis (RA) and Resist Switch (Dec) algorithms, multi-star averaging, Dither, settling, lost
  star recovery and the Dec drift warning. Sequences use whichever guider is chosen.
- **Dark library for the guide camera** (NOVA's guider): take darks once with the guide scope covered, and they're
  subtracted from every guide frame, so hot pixels and warm clusters aren't taken for guide stars. Kept per camera,
  binning and gain; the nearest exposure is scaled when there's no exact match.
- **Guide frames shown less noisy:** a gentler stretch by default, with Low / Med / High in the Guiding tab.
- **Calibration graph** (NOVA's guider), as PHD2 draws it: the star's path through the West/East and North/South
  steps with the fitted directions, to see at a glance how square the calibration is. In the Guiding tab and behind
  **Graph** in the Guider panel.
- **Guide camera gain** in the Guider panel (NOVA's guider), with the camera's range; set before every guide frame
  and for darks, instead of digging in the driver settings.
- **Guiding tab** for NOVA's guider: the whole guide frame with the guide star and the stars averaged with it marked
  (click another star to guide on it), the guide star close up, RMS and peaks, the calibration, a large graph of the
  last 300 steps, and all the buttons.
- **Mini PC stats** at the top of the Activity tab: CPU use, load and temperature, memory in use (and NOVA's own),
  free space on the image disk (and the USB drive when frames go there), uptime. Refreshed every few seconds while
  the tab is open.
- **Guide profiles** (NOVA's guider): save the guide settings under a name and switch between them; built-in
  *NOVA defaults*, *ZWO AM mount* and *Poor seeing*.
- **ZWO AM mount defaults:** with an AM3/AM5, NOVA's guider starts at 1.5 s exposures and gain 60 (unless already
  changed), and dithers default to 2.5 guide pixels, settling within 0.7 px for 8 s (panels and new sequences).
- **Seeing or settings?** Under the guiding graphs, a verdict on recent guiding: seeing-limited, within the min move,
  see-sawing (lower the aggressiveness) or lagging (raise it), and how much guiding adds to star size next to the
  latest frame's FWHM.
- **Guiding assistant** (NOVA's guider), like PHD2's: corrections off for a few minutes to measure the seeing, drift,
  polar error and periodic error; suggests min moves (and longer exposures in poor seeing), with **Apply**.
- **Exposure progress in the header:** while a sequence runs, a thin bar along the bottom of its status box fills as
  the current exposure goes.
- **Guide logs** for NOVA's guider, in PHD2's guide-log format (so PHD2's log viewers can open them): every
  calibration step and guide frame, dithers, settling, lost stars and setting changes. One per night in the night's
  image folder (the USB drive when frames go there); the Guiding tab lists them to download.

### Fixed
- The guide camera's Dark library section opens by itself only once the camera is connected.
- **Dithers no longer spoil the guiding RMS and graph** (PHD2 and NOVA's guider): the steps while guiding settles
  after a dither (or after starting) are left out of the RMS and peaks, and the graph marks the dither with a dashed
  line and shades the settling instead of drawing a spike that rescaled everything.
- **Noise measured on coarse frames:** a ZWO guide camera's 12-bit values (multiples of 16) on a quiet background
  left most pixels on one exact value, so NOVA measured no noise at all. Star detection then took hundreds of noise
  specks for stars, and the stretch showed the frame as white noise whatever the setting. Affected any frame like
  that, guide frames most.

## [0.3.5] - 2026-10-11

### Added
- **Activity tab:** the whole log, with *Warnings and errors only*, and a dot on the tab when one came in. Under the
  main view the log is now always a single line with the latest entry; click it to open the tab.
- **Expose in the Image tab's toolbar** (Abort while exposing), with the Camera panel's settings.
- **Settle after slews** (Mount panel, 3 s by default): after every GoTo NOVA waits that long before exposing, solving
  or moving on. Centring used to start its solve frame the moment the slew ended.
- **Pinch to zoom** on a phone or tablet: the image (smoothly from fitted up to 16×, around the fingers, and two
  fingers pan) and the Targets tab's sky chart.

## [0.3.4] - 2026-10-11

### Added
- **More room on a tablet:** the panel column folds away to a strip (◂ Hide panels), and the Activity log folds down
  to one line showing its latest message. Each browser remembers its layout.

## [0.3.3] - 2026-10-11

### Added
- **Open ▾ → From the mini PC** (Image tab): browse the mini PC's image folders, and a mounted USB drive, night by
  night, and open a frame saved there. **From this computer** is the old Open….

### Changed
- **From Stellarium frames the object in the Targets tab** (the yellow frame) as well as filling the Mount panel's
  boxes.
- The Polar alignment tab shows only its own frames, not an image opened from the computer (or taken elsewhere) since.

## [0.3.2] - 2026-10-11

### Added
- **Guide scope optics in the Guider panel:** the guide camera's focal length and aperture, sent to its driver when
  PHD2 connects it, so INDI stops warning that they're missing.

### Changed
- **ZWO imaging cameras start at gain 100, offset 50** (the driver's own gain is 200), unless you've chosen other
  defaults for the camera. A ZWO guide camera is left to PHD2.
- The Camera panel's cooling target starts at -10 °C.
- `nova setup --database d50` adds that star database even when another is installed (it used to do nothing).
- **PHD2's screen uses IceWM** instead of Openbox: a taskbar along the bottom lists PHD2's windows (click one to
  bring it to the front), and every window has a title bar to move it by. PHD2 starts again if its window is
  closed. New installs get IceWM; a mini PC set up before keeps Openbox until it's installed (Arch:
  `sudo pacman -S icewm`, Debian/Ubuntu: `sudo apt install icewm`), then `nova update --force`.

### Fixed
- Default gain and offset could be sent before the driver had defined them, and then weren't set at all.
- Clicks in the PHD2 tab could stop working after Alt+Tab away from the browser (its Alt release was lost, and the
  window manager took every click as Alt+click). Alt+click no longer does anything there, and keys left held are
  cleared when the screen starts.
- **PHD2's INDI camera window opened behind the setup wizard** (choosing *INDI Camera*), leaving PHD2 waiting on a
  window that couldn't be seen.

## [0.3.1] - 2026-10-10

### Added
- **Save frames to a USB drive** (Camera panel → Storage), as an ASIAIR does: the drive is mounted when it's
  plugged in, a sequence warns if it won't fit, and frames go to the mini PC instead if the drive is missing, full
  or pulled out (with a phone notification, if those are on). **Eject** unmounts it safely, and a night saved on
  the mini PC can be copied to the drive afterwards. New installs get udisks2 for this; on a mini PC set up
  before, install `udisks2` (Arch: `sudo pacman -S udisks2`, Debian/Ubuntu: `sudo apt install udisks2`), then
  `nova update --force`.

### Changed
- **The install opens NOVA's ports in the firewall** when `ufw` (on in Omarchy) or `firewalld` is running: 5000, 10001
  and mDNS for `.local` names. Before, browsers couldn't connect until port 5000 was opened by hand.
- **A mount (or other serial device) on another port connects anyway:** when it fails on the port its driver expects
  (say it was plugged in after INDI started), NOVA rescans the ports and tries each, as the driver's Scan Ports does.
- **Moving the mount by hand starts at 720x** (the fastest up to 720x), set as soon as the mount connects. In ZWO's
  Heavy Duty Mode it used to start at 60x.
- **The framing rotation starts at 0°** each time the page opens.

### Fixed
- **Clicks in the PHD2 tab did nothing on a fresh install:** PHD2's New Profile Wizard opened behind its own
  full-screen window, and while it waits PHD2 ignores every other click. Its dialogs now stay on top.
- Setup on Arch installs ASTAP's command-line version from SourceForge (the AUR package's source download had
  gone missing).

## [0.3.0] - 2026-10-08

### Added
- **Sequences stop at dawn:** astronomical dawn by default, or nautical dawn, sunrise, a set time or never (At
  the end → Stop the night at). No frame is started that would run past it; then the end steps run.
- **Per-filter focus offsets** (Focuser panel): measured by autofocusing on each filter (averaged over several
  passes, corrected for drift) or typed in; filter changes then move the focuser by the difference instead of
  refocusing.
- **Notifications to your phone** through ntfy (⏻ → Notifications…): when a sequence finishes or fails, a
  target is skipped, NOVA is waiting for you (flat panel, turning the camera), or guiding loses its star.
- **Polar alignment check while guiding:** when PHD2's Dec corrections keep going one way, NOVA says how fast
  the star drifts and the least polar error that explains it, in the Guider panel and the activity log.
- **Default gain and offset per camera** (Camera panel → Make these the default): set every time the camera
  connects, instead of whatever the driver starts with (the INDI ASI driver's is 200).
- **Calibration area** layer on the Targets chart: where PHD2 calibrates best (near Dec 0 and the meridian).
- **Polar alignment on the pole** (as SharpCap): two frames with Polaris in view and RA turned 90° between them;
  the live frame marks the mount's axis, the pole and Polaris, and you turn the knobs to bring the pole into the
  axis rings.
- **Pause, resume and abort a running sequence** from its status in the header.

### Changed
- **Polar alignment has its own tab,** with the error in degrees, minutes and seconds and a target chart that
  zooms in as it shrinks (rings at 30″, 1′ and 5′).
- **Three-point polar alignment starts just above the pole** (as N.I.N.A. does: 2° above, 1° east, turning RA 10°
  east), so the field no longer climbs to the zenith by the third point, and there's no longer a limit on starting
  near the pole.
- The Guider panel's graph scrolls left as steps come in, instead of stretching to fill the graph.
- Bug reports ask for `nova doctor`'s output.

### Fixed
- Town names on the site map were drawn backwards with gaps between the letters.
- Releases attached the setup test's builds as well as the release builds.

## [0.2.0] - 2026-10-07

The first public release.

### Added
- **One-step setup** (`deploy/setup.sh`) for Arch (and Omarchy, EndeavourOS, Manjaro), Debian 13, 64-bit
  Raspberry Pi OS and Ubuntu 26.04: INDI and your equipment's drivers, ASTAP with a star database, headless
  PHD2, Avahi and polkit, then the latest release. On Arch it asks whose equipment you have and installs
  those makers' drivers.
- **The `nova` command** on the mini PC: `nova update`, `nova doctor`, `nova setup`, `nova status`,
  `nova logs` and `nova restart`.
- **Getting started** checklist in the page: site, drivers, connecting, the camera's optics and a test
  plate solve (plus PHD2), each ticked by itself with a button that opens the place where it's done, and
  what the mini PC is missing with the command that fixes it.
- **Full screen** button in the header.
- **An optional password** (⏻ → Set a password…, or `nova password` on the mini PC): browsers sign in once and
  stay signed in for 30 days; it guards the API, live updates and PHD2's screen.
- Documentation: install guide, user guide, developer guide, NOTICE.
- NOVA is licensed under the GNU GPL, version 3 or later.

### Changed
- `nova doctor` works on Debian, Raspberry Pi OS and Ubuntu as well as Arch, treats PHD2 as optional, and
  names the package for a missing driver (updating Arch first, so pinned AUR drivers install).
- The Drivers dialog names the right package for each system, including ToupTek-family cameras and
  Celestron AUX mounts.

### Fixed
- The target lists ran a catalogue name into its common name ("M 31Andromeda Galaxy").
- A full-resolution preview of a colour camera's frame was only half size: the colours are now filled in at
  every pixel instead of combining each 2×2 block.

## [0.1.0] - 2026-10-07

The first release: ready-made downloads for 64-bit PCs (`linux-x64`) and the Raspberry Pi 4 and 5
(`linux-arm64`), installed and updated with `deploy/update.sh`.

- **Equipment:** an INDI client written from scratch; choosing drivers from the page (Equipment →
  Drivers…), devices, nicknames and every driver setting; simulators.
- **Camera:** exposure, gain, offset, binning, frame type, cooling; FITS files with full headers; a
  stretched, debayered preview; stars, HFR and FWHM for every frame; optics presets.
- **Mount:** J2000 and JNow, the site and time sent on connect, Sun protection, moving by hand, parking;
  the 720× slew limit in ZWO's Heavy Duty Mode.
- **Plate solving** with ASTAP: solve, sync, slew and centre; named stars on solved frames.
- **Focuser:** presets and V-curve autofocus. **Filter wheel**, **rotator** and **flat panel** (light box
  and flip-flat) panels.
- **Polar alignment:** three-point, with live adjustment.
- **Guiding** through PHD2, which runs headless on the mini PC and shows in a tab.
- **Targets:** offline deep-sky and star catalogues, tonight's best targets, a Stellarium-style sky chart
  with stored DSS imagery, framing with rotation and mosaics, matching framing to any image, and a
  rotation helper (by hand or with a rotator).
- **Sequences:** several targets with start and stop times and altitude limits; cooling, centring,
  autofocus, guiding, dithering, meridian flips; flats before the camera is turned and at the end.
- **Flats wizard:** automatic exposure, dark flats, by hand or with a controllable panel.
- **Image history:** the last few images with pins, and side-by-side or blink comparison.
- **Stellarium:** take its selection, act as its telescope, and turn its Oculars frame to the camera's angle.
- **The mini PC:** restart and shut down from the page, network status, night mode.

[Unreleased]: https://github.com/geoffpedder/nova-astro/compare/v0.6.0...HEAD
[0.6.0]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.6.0
[0.5.1]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.5.1
[0.5.0]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.5.0
[0.4.5]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.4.5
[0.4.4]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.4.4
[0.4.3]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.4.3
[0.4.2]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.4.2
[0.4.1]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.4.1
[0.4.0]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.4.0
[0.3.22]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.22
[0.3.21]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.21
[0.3.20]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.20
[0.3.19]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.19
[0.3.18]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.18
[0.3.17]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.17
[0.3.16]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.16
[0.3.15]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.15
[0.3.14]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.14
[0.3.13]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.13
[0.3.12]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.12
[0.3.11]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.11
[0.3.10]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.10
[0.3.9]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.9
[0.3.8]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.8
[0.3.7]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.7
[0.3.6]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.6
[0.3.5]: https://github.com/geoffpedder/nova-astro/releases/tag/v0.3.5
