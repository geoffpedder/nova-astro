# Using NOVA

- [Getting started](#getting-started)
- [The page](#the-page)
- [Equipment and drivers](#equipment-and-drivers)
- [Mount and site](#mount-and-site)
- [Camera and optics](#camera-and-optics)
- [Plate solving](#plate-solving)
- [Focusing](#focusing)
- [Polar alignment](#polar-alignment)
- [Guiding](#guiding)
- [Targets and framing](#targets-and-framing)
- [Sequences](#sequences)
- [Flats](#flats)
- [Image history](#image-history)
- [Live stacking](#live-stacking)
- [Stellarium](#stellarium)
- [Webcam](#webcam)
- [Notifications](#notifications)
- [The mini PC](#the-mini-pc)
  - [Wi-Fi hotspot](#wi-fi-hotspot-no-wi-fi-at-the-site)

## Getting started

![The Getting started checklist on a fresh install](images/first-run.png)

The first time you open NOVA, a **Getting started** checklist at the top of the left column leads you
through the setup:

1. **Site:** where the telescope is. NOVA needs it for targets' altitudes, the mount's clock and Sun
   protection.
2. **Drivers:** the INDI drivers for your equipment (Equipment → Drivers…).
3. **Connect:** the camera and mount.
4. **Camera optics:** your telescope's focal length, so plate solving knows how big the field is.
5. **Test plate solve:** a short frame of the night sky, solved. It proves the camera, optics and the plate
   solver work together.
6. **Guiding** (optional): with NOVA's own guider, a guide camera, calibrated (Guiding tab); with PHD2, PHD2
   running with a profile for your guide camera and mount.

Each step ticks itself when it's done and has a button that opens the place where it's done. Below the
steps, **On the mini PC** lists anything missing there (a chosen driver that isn't installed, the plate
solver, PHD2), each with the command that fixes it; click a command to copy it.

The checklist goes away once the steps are done. **Setup** in the header brings it back: it reads
"Setup ✓", or how many things are left to do. **Put away** hides it before then.

## The page

- **Left column:** the equipment panels (Equipment, Mount, Camera, Focuser, Filter wheel, Rotator, Flat
  panel, Guider). Click a panel's title to fold it away; NOVA remembers.
- **Main area:** the **Image**, **Plan**, **Targets**, **Polar alignment**, **PHD2** (or **Guiding**, with NOVA's
  own guider), **Webcam**, **Mini PC** and **Activity** tabs.
  - **Mini PC:** its CPU use (with load and temperature), memory in use (and NOVA's share), free space on the image
    disk (and the USB drive when frames go there), the driver server NOVA uses (INDI and its address, or the
    simulator) and how long it's been up; the bars turn yellow at 75% and red at
    90%. **Terminal** and **Diagnostics** are there too, and **Files** (below).
  - **Activity:** the whole log, with *Warnings and errors only* to pick out problems. A dot on the tab means a
    warning or error came in since you last looked. Under every tab, one line shows the latest activity (yellow for
    a warning, red for an error); click it for the Activity tab.
- **Files** (Mini PC tab): the image folders on the mini PC, and a USB drive whenever one is plugged in (mounted
  the first time you look at it, even while frames are saved on the mini PC; its tab comes and goes as it's plugged
  in, pulled out or ejected), night by night.
  **Open** a FITS file in the Image tab (to solve it, check its stars or match framing to it), **View** a picture
  (a live stack's PNG, say) in a new browser tab, or download any file to the phone, tablet or laptop you're
  using. Each frame has a thumbnail (made on the mini PC the first time it's shown, then kept; untick
  **Thumbnails** on a slow link). 🗑 deletes a file, or a folder and everything in it, after asking for NOVA's
  password every time: with no password set nothing can be deleted, so nobody else on the network can. There's no
  bin to get it back from. Nothing outside the image folders can be listed, downloaded or deleted. Image →
  **File ▾** → *Open from the mini PC…* is the same browser, showing just FITS files.
- **Header:** the connection, the network (click it for the **Network** dialog and the
  [Wi-Fi hotspot](#wi-fi-hotspot-no-wi-fi-at-the-site)), a running sequence's progress (from any tab), **Setup**,
  **Full screen**, **Night** (everything in red, to keep your night vision) and ⏻ (restart or shut down the
  mini PC).

Everything runs on the mini PC: closing the browser, or a laptop going to sleep, doesn't stop an exposure or
a sequence. Open NOVA from as many browsers as you like; they all show the same thing.

**On an iPad or phone, add NOVA to the Home Screen** (Safari: Share, then *Add to Home Screen*). It then opens
as its own app, filling the screen without Safari's bars. That's steadier than Safari's **Full screen**, which a
swipe down (easy to make by accident while using NOVA) closes.

**More room in the desktop layout:** the pin at the top of the panel column lets it tuck away to a strip of icons down
the left edge. Point at the strip (or tap it) and the panels slide in over the page, then away again when you move off
them, press elsewhere or press Esc; an icon goes straight to its panel, and gets a dot when a device has dropped out or
the guide star is lost. The pin keeps them open again. The Image tab's history has the same pin. Each browser remembers
its own layout.

**On a tablet:** pinch with two fingers to zoom the image and the
Targets tab's sky chart. To open NOVA like an app, add it to the home screen (Safari: Share → Add to Home Screen); it
gets NOVA's star icon.

### The compact layout (phones and tablets)

![The compact layout on a tablet: the image full screen with the icons, shutter and guiding graph over it](images/ipad-image.webp)

On a phone or an iPad NOVA uses its **compact layout**, made for touch and small screens. Everything in it is the
same NOVA (the same panels, settings and live state) arranged differently:

- **The image fills the screen.** The bars and controls float over it on see-through panels, and small boxes show
  the frame's exposure, filter, HFR and stars, the guiding graph (tap it for the guider), and buttons to zoom, show
  the live stack and plate solve.
- **Top bar:** your equipment profile (tap it for Equipment: profiles, devices and drivers), **Image** and
  **Targets**, a running sequence, **Setup** while there's something to do, full screen, night mode and ⏻.
  **Targets** is the full target planner in place of the image.
- **Icons** (down the left on a tablet, along the bottom on a phone): Mount, Camera, Focus, Filter, Flats (the
  flat panel, when the profile has one), Power (the power box, when there's one), Roof (the roof and weather station, when there's one) and Guide each open that panel, sliding out from behind the icons (from below on a phone); a dot shows whether it's connected.
  Plan (the sequence), Polar, Webcam, Mini PC (its health and files, and ⏻ on a phone) and Activity cover the image
  until closed with ✕.
- **The shutter** (down the right on a tablet, a floating pill on a phone): **Mode** (Preview, Live stack, or
  Autorun to open the plan), the exposure (tap for common times or type your own), gain and filter, the shutter
  itself with the exposure's progress around it, Loop and Save, and the last few frames.
- **Putting things away:** the arrow on the shutter folds it down to just the shutter, and a tap on the image hides
  everything but the top bar and the shutter (tap again to bring it all back). Double-tap the image to zoom in, and pinch or double-tap again to zoom out.

<p>
<img src="images/phone-image.webp" width="24%" alt="A phone: the image, the guiding graph and the shutter">
<img src="images/phone-targets.webp" width="24%" alt="A phone: the Targets page in its planning view">
<img src="images/phone-targets-altitude.webp" width="24%" alt="A phone: the altitude chart">
<img src="images/phone-targets-framing.webp" width="24%" alt="A phone: the Framing panel">
</p>
<p>
<img src="images/phone-mount.webp" width="24%" alt="A phone: the Mount panel">
<img src="images/phone-camera.webp" width="24%" alt="A phone: the Camera panel">
<img src="images/phone-guide.webp" width="24%" alt="A phone: the Guider panel">
</p>

On a tablet the panels slide out beside the icons, and Targets and Plan cover the image:

<p>
<img src="images/ipad-mount.webp" width="32%" alt="A tablet: the Mount panel">
<img src="images/ipad-camera.webp" width="32%" alt="A tablet: the Camera panel">
<img src="images/ipad-guide.webp" width="32%" alt="A tablet: the Guider panel">
</p>
<p>
<img src="images/ipad-flats.webp" width="32%" alt="A tablet: the Flat panel's controls">
<img src="images/ipad-targets.webp" width="32%" alt="A tablet: the Targets page in its planning view">
<img src="images/ipad-plan.webp" width="32%" alt="A tablet: the Plan page">
</p>

**Which layout:** ⏻ → *Layout on this browser*: **Automatic** (compact on phones and tablets, desktop otherwise),
**Desktop** or **Compact**. Each browser remembers its own choice, so an iPad can use either.

**12- or 24-hour times:** ⏻ → *Clock on every browser*: **Automatic** (each browser's language decides: 12-hour
in the US, 24-hour in most places), **12-hour** or **24-hour**. It's one setting on the mini PC, so every browser
shows times the same way.

**The panels follow the tab:** each equipment panel opens for the tabs it's used with and folds to one line for the
others (the Mount for Targets, Polar alignment and Plan; the camera, filter wheel and focuser for Image and Plan; the
Guider for Image and Plan, folding on the Guiding tab, which shows it all). Open or fold one by hand and that tab
remembers it. A folded panel's header still shows what matters: the mount parked or tracking, the filter in use, the
focuser's position, the rotator's angle, the camera's temperature while cooling. Whether a device is connected is the
dot beside it in the Equipment list. Help text is behind a small **ⓘ**: tap it to read it.

**Pop-outs:** the Webcam tab, the Image tab and the guiding graph (Guiding tab, or under the Guider panel's graph)
each have **Pop out**, which keeps a small window of it on screen whichever tab is showing. Drag one by its title,
resize it from its bottom-right corner; ⤢ opens its tab, ✕ or **Pop out** again closes it. Each browser remembers where
they are, and they stay inside the browser window when it's made smaller. The compact layout has no pop-outs: its
panels already float over the image.

![The 3D mount view and the guiding graph popped out over the image, with the panels hidden](images/desktop-popouts.webp)

![Night mode: the Image tab in red](images/desktop-night.webp)

## Equipment and drivers

**Equipment → Drivers…** lists the INDI drivers installed on the mini PC by their proper names, grouped by
kind (mounts, cameras, focusers…), with a search box. **All installed / Ticked / Running** narrows the list to
the ones you've ticked, or those with a device connected right now. Tick the ones for your equipment and press **Apply**.
NOVA saves the choice and starts and stops drivers straight away (stopping one disconnects its devices). A
ticked driver that isn't installed shows the package that provides it. **↻** restarts a ticked driver, so it
looks for its devices again: for a device switched on or plugged in after its driver started, as many drivers
only look when they start. Its devices disconnect and reconnect by themselves. A driver marked **crashed** kept
crashing until INDI stopped restarting it, so its devices are gone; the Activity log says so too. That's a fault in
the driver: **↻** starts it again, and if it keeps crashing, look for it in INDI's issues.

The devices the drivers find appear in the Equipment panel. Pick which camera, mount, focuser and so on to use
in their own panels (automatic picks the first one found), then press **Connect equipment**, which also
connects PHD2's camera and mount. ✎ gives a device a nickname; ⚙ opens all of its driver's settings
(for example a mount's serial port). New devices that appear while connected are connected too.

**Profiles** (under Connect equipment), like the site and optics presets, save a whole setup to load later: the
device for each role (what "automatic" picked is saved as that device, and a role with nothing in it as None, so
loading it connects nothing there), the INDI drivers, how the mount connects (USB or
Bluetooth, and which mount), and the guider (NOVA's or PHD2) with its guide camera. Each device picker also has
**None**, to leave a role empty instead of taking the first device found. Type a name and press **Save**; **Save current**
updates the profile shown with what's in use now. Picking a profile while equipment is disconnected loads it: the
drivers it needs start, the rest are stopped, and the devices are chosen, ready for **Connect equipment**. To go back
to the profile already in use (after starting other drivers, say), open it and press **Load again**. Removing a driver
in Drivers… sets the roles that used its devices to None. A device marked **(not found)** in the profile in use is
unplugged, or its driver isn't in the profile: if you don't use it, **Save current** takes it out.

A mount or other serial device that isn't on the port its driver expects (it was plugged in after INDI started,
say, or came up as `/dev/ttyACM0` rather than `/dev/ttyUSB0`) still connects: when connecting fails, NOVA rescans
the ports and tries each one, as the driver's *Scan Ports* button does by hand, and the activity log says which
port it was on. One plugged in after **Connect equipment** (or not plugged in at the time) connects by itself when
its USB serial port appears, so there's no need to press *Scan Ports* or Connect again.

**Simulators,** for trying NOVA without hardware: tick INDI's simulator drivers in Drivers… (the telescope,
CCD, focuser, filter wheel and other simulators) and Apply. To switch between the simulators and real equipment,
save a profile for each (Profiles, above): loading one starts its drivers, stops the others and chooses its
devices, so the real-equipment profile, without the simulator drivers, leaves them stopped.

## Mount and site

The Mount panel shows where the mount points (J2000; hover for the mount's own JNow), its pier side and time
past the meridian.

**3D view** (in the Mount panel): the mount and telescope drawn where they are now, on their tripod, with the polar
axis tilted to your site's latitude and both axes turned as the mount reports them (its hour angle, declination and
side of the pier), so you can see at a glance which side the telescope is on, how near the meridian it is, and watch
a slew or a meridian flip. A dashed brass line shows where it points (red below the horizon), a dotted one the polar
axis, and the ground is marked N, E, S, W. Drag to look round it; scroll or pinch to zoom. **Pop out** puts it in a
small window that stays over every tab (move it by its title, resize it from its corner). It's a likeness, not your
exact kit: a ZWO AM3-style mount with a small refractor, camera and guide scope. Before the mount is connected, or
with no site set, it's shown at home. It's drawn in red in night mode, and loads only when opened.
 **Unpark**, **Park** and **Stop**; the arrow pad moves it by hand at the chosen speed
(■ stops). Until you choose one, that's the fastest up to 720x (also in ZWO's Heavy Duty Mode), set as soon as
the mount connects; a speed you choose is remembered. The mount moves only while the button is held: if the
browser stops saying so for 2 s (a dropped Wi-Fi link, a closed tab), NOVA stops it. Every hand move ends with a full
stop, and NOVA checks the mount really has stopped (some carry on through a plain "stop moving"); if it hasn't, it
stops it again and says so. Type coordinates or take them from the Targets tab, then **Slew**, or **Slew & center**: slew,
then expose, plate solve and correct until the target is within 1′.

**Bluetooth (ZWO AM3, AM5 and AM7):** the mount can connect without its USB cable. Under the mount's name,
set **Connection** to **Bluetooth**: NOVA searches for a few seconds and lists the ZWO mounts in range, with their
signal. Pick yours (`AM3_68bc8d`, say); NOVA remembers it. From then on **Connect equipment** connects the mount
over Bluetooth, the same driver as over USB, and the Mount panel shows the link (looking for it, connected). If the
link drops, NOVA reconnects by itself; the mount doesn't answer until it's back. **Disconnect equipment** lets the
mount go, so ZWO's phone app can connect to it again; **USB cable** goes back to the cable.

**The first time, press the mount's BT button.** Each NOVA has its own code for the mount, and a mount that
doesn't know it yet waits for its **BT** button to be pressed (the Mount panel says so). It then remembers this
NOVA and connects without asking again. NOVA only ever connects to the mount you picked, never just any mount in
range, so at a site with several ZWO mounts it can't take over someone else's by mistake, and another NOVA can't
use yours without someone pressing its button. (ZWO's phone app uses one code for everyone, so a mount that has
been used with the app still accepts the app.)

A mount only shows in the search while nothing else is connected to it: close ZWO's app on your phone first. The
mini PC needs Bluetooth (most have it; a USB Bluetooth dongle works) and `nova setup` installs what NOVA needs for
it (BlueZ and Python's Bleak). `nova doctor` checks it.

**Settings** (at the bottom of the Mount panel, folded, with a one-line summary such as *Home, Sun 30°, settle 3 s*)
holds what's set once: Sun protection, settle after slews and the site. Everything for Stellarium is in its own folded
**Stellarium** section just above, showing whether Stellarium is linked. The summary shows
*Sun off* in red while Sun protection is off.

**Site** (in the Mount panel's Settings): add your observing sites by coordinates or on the offline
world map. The active site, and the mini PC's clock, are sent to the mount whenever it connects. Sites show by name
only (in the Site line, the setup guide and the activity log), so a screenshot doesn't give your location away; the
coordinates show only while the Site section is open.

**Horizon…** (beside a site's Delete button): the trees and houses round the site, so a target behind them doesn't
count as up. The Tonight list rates targets by the time they're clear of it, the altitude chart shades it ("Your
horizon"), the sky chart's ground comes up to it, and a sequence waits for a target to come out from behind it: at
the start, and when one goes behind a tree for a while during the night (guiding stops meanwhile; a target that
won't come out again before its stop time ends there). Slews and moving by hand aren't limited by it. Make it from
points all the way round, joined by straight lines (or curves, below):

- **Add where the scope points:** move the telescope to the top of a tree or roof (the red mark on the chart shows
  where it points) and add the point. It needs the mount connected and aligned (plate solved), so the direction is
  right. This is the most accurate way, because it's measured from where the telescope stands.
- **Import…** a horizon file from N.I.N.A. or Stellarium: an azimuth and an altitude (degrees) on each line.
- **Click the chart** to add a point there, or **type points** in the list; **drag** them on the chart to move
  them, and press Delete to remove the chosen one.
- **Curves:** a treeline is rarely a row of straight lines. Choose a point and two handles appear either side of it;
  drag one out and the line bends smoothly through the point (the other handle mirrors it, so there's no kink). Longer
  handles round it off more; tilt them to bend it up or down. Points start straight, a curved point shows
  **Straighten** in the list, and double-clicking it does the same. Tonight's list and sequences follow the curve
  too, exactly as drawn.
- **Labels:** names on the sky to find your way, such as *House*, *Big oak* or *Street light*. Press **Add label**,
  click the chart where it goes (anywhere: on the skyline, above it, or a landmark further off) and type the name;
  drag it to move it, and edit or delete it in the list. They show on the Targets sky chart where they're placed, and
  don't change the horizon.

**Keep … ° clear** adds a margin above it all round, for setting up a few feet from last time: a tree 20 m away
moves a degree or two when the tripod moves a metre, a fence 5 m away much more. Save keeps the horizon with the
site; Clear (then Save) goes back to a level horizon.

**Away from home, another time zone included:** choose (or add) the site you're at, and that's all the sky needs.
Targets' altitudes, twilight and what's up tonight come from the site and the mini PC's clock in UTC, never from a
time zone, and times on the page show in the time zone of the phone, tablet or computer you're looking at. The mini
PC's own time zone only decides when a night's folder of frames rolls over to the next date (noon, its time) and the
times in guide logs. What must be right is the mini PC's clock: see *The mini PC's clock* under the Mini PC tab.

**Settle after slews** (the Mount panel's Settings, 3 s by default): after every GoTo (Slew, each centring attempt, a sequence's
next target, a meridian flip) NOVA leaves the mount this long before it exposes, solves or moves on, so a mount
still ringing from the slew doesn't trail the stars in a solve frame. The time counts from when the mount has
actually stopped: drivers can report a slew finished a moment early, so NOVA first waits until the position it
reports holds still. 0 turns both off. Stars that still streak in centring frames: try a few seconds more. After a flip, the flip's own
settle time counts from the same moment, so the longer of the two applies.

**Sun protection** keeps the telescope at least 30° (adjustable) from the Sun while it's up, for slews and
for moving by hand. It can be switched off for testing indoors; the header then shows a red warning.

## Camera and optics

The Camera panel has the exposure at the top, and **Expose** takes a frame (saved as FITS when **Save FITS** is
ticked, to `~/Pictures/Nova`). Below it, **Cooling** (the sensor's temperature and cooler power, the target, the
cooler and dew heater switches) and **Settings** (frame type, binning, gain or ISO, offset, and the gain and offset
set on connect) are folded, each with a one-line summary.
**File ▾** in the Image tab opens a FITS
file *from this computer*, or *from the mini PC*: its image folders (and a mounted USB drive), night by night, for a
frame from an earlier run that hasn't been copied off yet. A colour file of three planes (a saved live stack, or a
stack from another program) opens in colour too. The Image tab shows it stretched, in colour for colour cameras, with the
star count, HFR, FWHM and statistics underneath; **Names** labels the stars once the frame is solved, and
**File ▾** also shows the *FITS header* and downloads the file. **Expose** at the start of the Image tab's toolbar takes a frame with the Camera
panel's settings (exposure, Save FITS, Loop) and becomes **Abort** while it exposes, handy with the panels folded
away. The seconds box beside it is the Camera panel's exposure: change it in either place.
While a frame is still on its way (slow over a weak Wi-Fi link: the history thumbnail arrives first), the viewer
says **Loading image…**, and says so if it couldn't load.
**Stretch ▾** sets how the picture is brought up for the screen, with a histogram of what's shown and how much of it is
fully black or white:

- **Black point:** how far below the sky background black starts, in units of the frame's noise (σ). Further right hides
  the faint noise, and faint detail with it.
- **Brightness:** how bright the sky background is shown. Higher brings out faint detail, and the noise.
- **White point:** the level shown as white. Lower brightens the bright parts, and clips them sooner.

The picture and histogram change as you drag, and the panel stays open while you zoom and move around. The sliders follow each frame's own sky and noise, so a setting you like suits the next frames too, the live stack and the
pop-out included. **Auto** goes back to the automatic stretch, and unticking *Stretch the picture* shows the data as it
is. Each browser remembers its own. Saved frames never change. **⚙** has the colour mode (debayering) and the preview's
resolution.

**Pop out** (the window with an arrow) opens the latest image in a small window that stays on screen whichever tab is showing, following each
new frame (drag it by its title, resize it from its bottom-right corner; ⤢ goes to the Image tab, ✕ or **Pop out**
again closes it).

**Default gain and offset:** camera drivers start with their own (the INDI ZWO driver's gain is 200). A ZWO imaging
camera gets **gain 100, offset 50** from NOVA each time it connects: at 100 the newer ZWO sensors (ASI2600, ASI533
and others) switch to their low-noise mode, at about unity gain. For other values, or another camera, set the gain
and offset you want, then **Make these the default** under them. Sequence rows with a gain or offset filled in still
use their own. The cooling target starts at -10 °C.

**Dew heater:** a camera with a heater around its window (ZWO's cooled Pro cameras) has a **Dew heater** switch
under the cooler. Turn it on when cooling on a damp night, so the window doesn't dew up or frost over. It's on or
off, with no power setting.

**Optics** (in the Camera panel): presets of focal length and aperture, e.g. one for the telescope and one
with a reducer. The presets are shared by every camera, so a second camera on the same telescope (or one
swapped in) just picks the same preset; each camera remembers its own choice. Changing a shared preset
changes it for every camera using it. The active preset is written into the FITS headers and tells the plate
solver and the Targets tab how big the field is.

**Other camera settings** (a read mode, USB traffic…): many cameras go back to their driver's own every time they're
switched on. Open the camera's driver settings (⚙ beside it in the Equipment list), set what you want, and tick
**Restore on connect** beside it: NOVA then sets it whenever that camera connects, before the gain and offset. Change a
ticked setting there and the new value is the one restored. The **Restored on connect** tab lists them, with **Remove**
for each. Settings without the tick box are commands, change with every frame, or are set by NOVA already.

**Setting up with the equipment away** (indoors, before a night out): the optics, the sensor, the gain and offset a
camera connects with, the filter names and the filter offsets can all be set with nothing connected. NOVA keeps them
and gives them to each device when it connects.

- **Optics** shows every camera NOVA knows, here or away. **+ Add a camera…** adds one it has never seen, by the name
  its driver gives it (e.g. *ZWO CCD ASI2600MC Pro*, as Equipment shows once it's plugged in). With the camera not
  connected, type in its **sensor** (width and height in pixels, pixel size in µm, from the maker's page) for
  framing and the image scale, and the **gain and offset** it should connect with. When it connects, the sensor it
  reports replaces what was typed in (the activity log says if they differed). **Forget** removes a camera that's
  away.
- **Filter names** (Filter wheel panel, **Rename filters…**): NOVA keeps them too, so the Plan tab and filter offsets
  can use them with the wheel away. A wheel that connects is given NOVA's names; with none saved yet, NOVA takes the
  driver's, and follows a rename made in the driver's own settings. With the wheel away, slots can be added or
  removed; connected, the wheel decides how many it has. Filter offsets follow a renamed filter.

**DSLR and mirrorless cameras** (Canon, Nikon, Sony, Fujifilm, through INDI's gphoto drivers such as
`indi_canon_ccd`):

- **The sensor:** their drivers don't know the sensor until the first frame, and won't take a frame until they do. So
  type the sensor into **Optics** (width and height in pixels, pixel size in µm, from the maker's page; a Canon EOS R8
  is 6000 × 4000 at 5.98 µm). NOVA gives it to the driver every time the camera connects (the driver can show a
  pixel size it saved without using it). The fields stay editable while such a camera is connected.
- **Sleeping:** the camera's own auto power off (30 s on a Canon EOS R8) would put it to sleep between frames, and a
  sleeping camera fails its next exposure. While one is connected and idle, NOVA sends it the ISO it already has
  every 15 seconds, which counts as using it and keeps it awake. On a Canon EOS it also turns the camera's auto power
  off off, and **Disconnect equipment** puts back what it had (unplugged without disconnecting, it stays off until
  the next time NOVA disconnects it).
- **ISO:** the Camera panel has an **ISO** list in place of gain, and the Plan tab's rows have an **ISO** column in
  place of gain and offset.
- **Restarting a driver by hand:** in **Equipment → Drivers**, each ticked driver has a **↻** button that restarts
  it, so it looks for its devices again. Useful for any driver that only finds devices when it starts. It waits
  if a camera on that driver is in the middle of a frame.
- **RAW, not JPEG:** NOVA sets a DSLR's capture format to RAW when it connects. Some cameras still send JPEGs
  (8-bit, processed by the camera) while they save to their own memory: a Canon EOS R8 always does. When a frame
  comes in as a JPEG, NOVA switches the camera to save to its memory card instead, which gives RAW (and keeps each
  frame on the card too). If they're still JPEGs, set the camera's image quality to RAW in its own menu.
- **ISO:** some cameras (a Canon EOS R8) accept the ISO NOVA sends but don't use it, so frames look the same at
  every ISO. Set ISO on the camera instead. The FITS header still records NOVA's ISO.
- **Mode dial on B (bulb):** on M, INDI's DSLR driver takes exposures under 1 s at the camera's own shutter speed,
  and with some cameras that fails (on a Canon EOS R8 the picture is taken but never found). On B the camera has no
  shutter speeds to set, so every exposure, short ones too, uses bulb, which works. NOVA mentions it in the activity
  log when a camera connects on another mode. For a camera whose mode NOVA can't read, the exposure box also takes
  its shutter speeds under 1 s (type 1/50, or pick one from its suggestions). Automatic flats with a DSLR stay at 1 s or longer, as bulb
  timing is only good to a few hundredths of a second.
- **Plugging in:** their drivers only look for cameras when they start, so a camera plugged in or switched on later
  isn't found, and one unplugged and plugged back in is left with a dead link. NOVA notices one of these cameras
  arriving or leaving on USB and restarts its driver (the activity log says so), then connects it like any device
  that comes back.
- **Raw files:** set the camera's own image quality to **RAW**. With it on JPEG, frames come through as 8-bit JPEGs.

**Storage** (Mini PC tab): where frames are saved, on the **Mini PC** (`~/Pictures/Nova`) or a **USB
drive** plugged into it (in a `Nova` folder on the drive). Each night gets a folder either way
(`2026-10-10/M 31/...`).

- A chosen drive is mounted as soon as it's plugged in, and used again whenever it's back.
- Starting a sequence warns if its frames won't fit on the drive.
- If the drive is missing, full, can't be written or is pulled out mid-night, frames go to the mini PC instead
  (none are lost), the activity log says why, and your phone is told if notifications are on.
- **Eject** finishes the frame being saved and unmounts the drive: unplug it after that. Until it's plugged in
  again, frames go to the mini PC.
- **Copy a night from the mini PC** copies a night saved on the mini PC to the drive, skipping files already
  there, for when you'd rather save locally and take a copy home in the morning. Each file is written all the way
  to the drive before it counts as copied (so it takes as long as the drive needs), and a file only counts as
  already there if it's a finished copy: one left half-written by a drive pulled out early is copied again.
  **Eject** before unplugging, all the same.

Drive formats:

| Format | Works? | Notes |
|---|---|---|
| **exFAT** | Yes (best) | The usual format for USB sticks and cards over 32 GB; reads and writes on Windows, macOS and Linux. |
| **FAT32** | Yes | FITS files (about 50 MB each) are well under its 4 GB file limit. Windows only formats it up to 32 GB. |
| **NTFS** | Yes | Drives formatted on Windows. Macs read it but can't write to it without extra software. |
| **ext4, Btrfs, XFS** | Only once made writable | Linux formats keep file ownership: a freshly formatted drive belongs to `root`, so NOVA saves on the mini PC and says it couldn't write. Once mounted, `sudo chown <you> /run/media/<you>/<label>` (Arch) or `/media/<you>/<label>` (Ubuntu) fixes it for good. Windows can't read them. |
| **APFS, HFS+** (Mac) | No | Reformat as exFAT. |

To format a drive as exFAT: on Windows, right-click it in File Explorer → **Format** → *exFAT*; on a Mac, Disk
Utility → **Erase** → *ExFAT*. Formatting erases the drive.

## Plate solving

![The Image tab: a solved frame of M 31 with named stars, the image history and the Mount panel](images/desktop-image.webp)

NOVA plate solves with [ASTAP](https://www.hnsky.org/astap.htm) and its star database in /opt/astap.
**Solve** in the Image tab solves the frame on screen, using the mount's position as a hint, then offers
**Sync mount**, **Slew here** and **Center here**. Solving needs the right optics preset and a star database
that suits the field of view (d05 for wide fields, d50 for long focal lengths).

Settings in `/etc/nova/nova.env`: `Nova__SolveExposureSeconds`, `Nova__CenterToleranceArcmin`,
`Nova__CenterMaxAttempts`, `Nova__SolveSearchRadius`, `Nova__AstapPath`, `Nova__AstapDatabase` (e.g. `d20`).

**Asterion instead of ASTAP:** [Asterion](https://github.com/asterion-solver/asterion) is a newer plate solver
that answers ASTAP's command line, and is much faster when it has to search the whole sky (a fraction of a second
rather than 10–20 s). `nova setup --solver asterion` installs it in /opt/asterion with a star catalog and points
NOVA at it; `nova setup --solver astap` goes back. NOVA's log then says "with Asterion", and `nova doctor` checks
it and its catalog. It's new, so ASTAP stays the suggested choice.

## Focusing

![The Focuser panel after an autofocus run, with its V-curve (in the simulator)](images/desktop-autofocus.webp)

The Focuser panel moves the focuser in and out, goes to a position and saves named positions (presets).
**Autofocus** runs a V-curve: it steps through focus, measures the stars' HFR at each point, fits the curve
and finishes at the sharpest point. Its settings (under **Autofocus settings**): the step size, the number of steps each side of focus,
the exposure, and the focuser's backlash. Sequences refocus by themselves (see below).

**Backlash** (in the autofocus settings, for every focuser move): a focuser's gears have some slack, so the same
position can give a slightly different focus depending on which way the focuser came. With *Backlash (all moves)*
set, every move arrives from the same direction, the *Final approach* (inward, the usual; outward if a heavy camera
or the scope pointing high pushes the focuser in): a move that would arrive the other way goes that many steps past
the target and comes back, as NINA's overshoot method does. It applies to autofocus, filter offsets, In/Out, Go to
and saved positions alike, so a filter change lands where the offsets say. Start with a little more than the slack
(a few tens of steps for most focusers; the ZWO EAF rarely needs any); 0 turns it off.

**Filter offsets** (Focuser panel, with a filter wheel): filters focus at slightly different positions. With
offsets on, every filter change, by hand or in a sequence, moves the focuser by the difference between the two
filters, so a sequence needn't refocus after each filter change (untick *Refocus when the filter changes*).
**Measure…** autofocuses with the reference filter (your first, unless you choose another), then with each other
filter and the reference again, a few times over (3 passes by default), and averages; the result lists every
filter's individual measurements, so you can see how consistent they are. Measure on a steady night, high up,
with autofocus exposures long enough to average out the seeing: a single autofocus can scatter by tens of
steps, as much as the offsets themselves. **Edit** types them in instead, also with the focuser and wheel away.

## Polar alignment

![The Polar alignment tab part way through adjusting (in the simulator)](images/desktop-polar.webp)

The **Polar alignment** tab has two methods. Both show the remaining error live, in degrees, minutes and
seconds with which way to turn each knob, on a target chart that zooms in as the error shrinks (rings at 30″, 1′
and 5′), while you turn the mount's altitude and azimuth knobs. Press **Done** when it's small enough.

- **Three-point** (as N.I.N.A.'s TPPA plugin): NOVA solves a frame, turns RA, solves, turns RA again and solves
  a third time, then works out where the mount's axis points. With *Slew to the start first* (the default) it
  starts from the home position, slewing to just above the pole (2° above and 1° east of it, adjustable) and
  turning RA 10° east between points, so the field stays low in the north and never climbs towards the zenith.
  It works almost anywhere above about 15°, including right next to the pole; avoid straight overhead and due
  east or west, where the knob readings blur.
- **On the pole** (as SharpCap): the camera looks at the pole with Polaris in view. NOVA solves, turns RA 90°,
  solves again, and from the way the stars turned finds the exact pixel the mount turns about: its axis. The
  live frame then shows the axis with rings at 5′, 1′ and 30″, the pole and Polaris: turn the knobs until the
  pole sits in the rings. Markers off the frame get an arrow at its edge. Needs a field of at least about a
  degree, and a mount whose RA axis NOVA can drive (or turn it by hand). Started from the mount's home position
  (or anywhere within 2° of the pole), NOVA first nudges Dec just off the pole (to 89.7°, no RA swing: right at the
  pole a mount's RA can't measure a turn), takes the first frame there, then turns RA once, by 90°; from elsewhere
  it first goes to the pole. The turn is watched closely: it stops on the angle by the speed the mount is really
  moving (its position readings lag), and stops the mount at once if its readings stall, jump or go backwards.
  **Starting it again** (after Done, Stop, or a failure) first turns RA back to where the last run started, then
  makes its turn from there: a run leaves RA turned, and a second turn on top of the first would swing the
  telescope down towards the tripod. If the mount is just off the pole and NOVA can't tell how far RA is already
  turned (NOVA was restarted, or the mount was moved since), it doesn't turn RA at all and asks you to send the
  mount to its home position first.

For mounts without GoTo, tick *Turn RA by hand*: you turn RA yourself, and NOVA carries on once it has turned far
enough (or press **Continue**). The settings also choose which way RA turns, the exposure, and whether to aim at
the refracted pole.

## Guiding

The Guider panel's switch at the top picks the guider: **NOVA**, NOVA's own guider (the default on a new install,
see [below](#novas-own-guider)), or **PHD2**. An install from before NOVA had its own guider stays on PHD2 until you
switch. Guide, Stop, Dither, the RMS and the graph work the same with either, and so do
sequences: they guide, dither and wait for settling with whichever is chosen. **Pop out** (under the Guider panel's
graph, or beside the Guiding tab's) opens the graph and RMS in a small window that stays on screen whichever tab is
showing; move it by its title, resize it from its corner.

### PHD2

![PHD2's window in NOVA's PHD2 tab](images/phd2-tab-v2.webp)

NOVA guides through [PHD2](https://openphdguiding.org/), which runs on the mini PC on a virtual screen; see
it in the **PHD2** tab. The first time, PHD2 opens its *New Profile Wizard* there: create a profile (your guide
camera as *INDI Camera*, the mount as *INDI Mount*), then tick **Tools → Enable Server**. PHD2's windows have title
bars to drag them by, and the taskbar along the bottom of its screen lists them all: click one to bring it to
the front. A dialog PHD2 is waiting on always stays in front.

**Guide scope** (in the Guider panel): the guide camera's focal length and aperture, sent to its driver whenever it
connects (PHD2 connects it). PHD2 doesn't need them, but the driver warns *Telescope focal length is missing*
without them, and they go into the guide frames' FITS headers. Then the Guider panel picks the profile, connects PHD2's
equipment, starts and stops guiding and dithers, with the guide graph and RMS. Sequences guide, dither and
wait for settling by themselves.

**Slewing while guiding:** with guiding on, a **Slew** or **Centre** from the page (or a GoTo from Stellarium) stops
guiding first and starts it again once the mount is there, on a star in the new field; the activity log says so.
It isn't started again when the slew fails or is stopped. A guider that's only looping, not guiding, is left as it
was: press **Guide** to start it.

NOVA also watches the Dec corrections. If after 5 minutes of guiding nearly all of them push the same way, the
star is drifting, which is what polar error does: the Guiding tab and the activity log say how fast, and the
least polar error that would cause it ("polar alignment at least 1.5° off"). Polar align again; no guide setting
makes up for a large error.

Calibrate near the celestial equator and the meridian (with either guider): **Layers → Calibration area** on the
Targets chart shades that patch of sky (within 1.5 hours of the meridian and 20° of Dec 0).

### NOVA's own guider

![The Guiding tab: the guide star, graph and calibration](images/desktop-guiding.webp)

NOVA can guide by itself, with no PHD2, no virtual screen and nothing to set up beyond the Guider panel. It's the
default on a new install; PHD2 is still there (setup installs it) if you'd rather use it, and you can switch at any
time.

- **Camera and profile** (folded at the top, showing the guide camera) has the profile, camera, output and gain.
  **Profiles**: save the guide settings under a name (**Save as…**: camera, output, exposure,
  gain, binning, darks and the algorithms), and switch between them, e.g. one per guide scope or for windy nights.
  Built in: *NOVA defaults*, *ZWO AM mount* (1.5 s, gain 60) and *Poor seeing* (3 s, gentler corrections); these set
  the exposure, gain and algorithms and keep the equipment. The list shows *Custom* once the settings were changed.
  With a ZWO AM mount (AM3, AM5) NOVA sets *ZWO AM mount* the first time it sees one, unless the settings were already
  changed, and its dithers default to 2.5 guide pixels with settling within 0.7 px for 8 s (the Guiding tab and new
  sequences), as an AM's guide pixel is several imaging pixels.
- **Camera**: the guide camera (*Automatic* takes the first camera that isn't the imaging camera). **Pulses to**: the
  mount (pulse guiding, as with the ZWO AM3/AM5), or a guide camera's ST4 port. **Exposure** (2 s is a good start)
  binning and gain are under **Guide camera settings**, whose line shows them while it's folded. **Gain**: set on the guide camera before every frame (its range shows beside it); empty leaves it as
  the driver has it. Darks are taken at this gain too. **Auto** chooses the exposure itself, between a shortest and a
  longest (1–4 s to start with), to keep the guide star near a target SNR (20): a step longer when the star fades
  below it (thin cloud) or is lost, a step shorter when it's well above, at most every three frames so it doesn't hunt.
  The exposure it's using shows beside it while the guide camera runs. Take darks across the range, so each frame has
  one close to its exposure.
- **Loop** exposes the guide camera and picks a guide star: the brightest one that isn't saturated, crowded or near
  the edge, plus up to 8 more whose average cancels some of the seeing. The small view shows the star (yellow ring)
  and where it should be (green cross).
- **Calibrate** measures how guide pulses move the star, then carries straight on into guiding (press **Stop** to
  slew to your target unguided; a Slew or Centre with guiding on stops it and starts it again by itself). It measures: north until Dec backlash is taken up, west until the star has
  moved 25 pixels and back east, then north and back south. The summary shows each axis's direction and speed and how
  far from square they are, folded under **Calibration** (which shows when it was made); over 10° is a warning to
  calibrate again, shown outside the fold. **Graph** (and the Guiding tab) draws it as PHD2
  does: where the star went after each West/East step (blue) and North/South step (red). Two straight lines crossing
  square is a good calibration; a bent or short Dec line usually means Dec backlash. **Guide** calibrates first when there's no
  calibration yet. A calibration is kept (in `guider.json`) for that camera, output and binning, adjusted for where
  the scope points (RA moves less sky towards the pole) and for meridian flips; **Clear** forgets it.
- **Guide** locks on the star where it is and corrects every frame. RA uses PHD2's *Hysteresis* (70%
  aggressiveness, 10% hysteresis, min move 0.15 px), Dec its *Resist Switch* (100%, 0.2 px), which corrects one way and
  is slow to reverse, as Dec mostly drifts one way. Max pulse 2.5 s. **Dither** moves the lock position up to the
  given pixels and waits for the star to settle there. Lost the star (clouds)? It keeps looking where the star should
  be and carries on when it's back.
- **Dark library**: hot pixels, and especially warm clusters of them, look like faint stars that never move; a guider
  locked on one can't calibrate or guide. Take darks once per guide camera: put the cap on the guide scope, pick the
  exposures (highlighted; all of them for a first library, then the ones it has) and how many each (5), stop the
  guide camera, and press **Take darks**.
  NOVA combines each set into a master dark (the median, so stray cosmic rays go) and subtracts the matching one from
  every guide frame, or the nearest exposure's, scaled. They're kept per camera and binning (in `guide-darks` in the
  settings folder) with the gain they were taken at: change the gain and they're not used until you take them again.
  **Use** turns them off; **Clear** deletes them. Taking them again after a few months does no harm, as sensors gain
  hot pixels with age.
- **Guiding settings** has those numbers, Dec corrections both ways, one way or off, the calibration step (0 works it
  out from the Guide scope optics and the mount's guide rate) and *Reverse Dec after flip*, for mounts whose Dec
  pulses change sense after a flip. ZWO's AM mounts need it, so it's turned on for them; if Dec runs away after a
  flip on another mount, turn it on there too.

**The Guiding tab** (it takes the PHD2 tab's place while NOVA is the guider) shows it all full size: the whole guide
frame with the guide star (green square, the cross where it should be) and the stars averaged with it (yellow rings,
dashed when the last frame missed them), the guide star close up, the calibration, and a large graph, with the
RMS and peaks beside it, of the last 300 steps (10 minutes of 2 s frames; a dashed line marks each dither, and the steps while
guiding settles after it are shaded and left out of the RMS, so a dither doesn't look like bad guiding). It has the Loop, Calibrate, Guide, Stop and Dither buttons,
the exposure, and how bright to show the frame: **Low** (black background, just the stars), **Med** (the default)
or **High** (the full auto stretch, for finding faint stars, noise and all); each browser remembers it. **Click a star** in the frame to guide on it instead; while guiding, guiding carries on from that star.

**A guide camera that drops out** (off USB, say, or a frame more than 15 s late): NOVA says so in the activity log,
waits for it to come back, reconnects it and carries on guiding with the same calibration and lock position. After
5 minutes without it, guiding stops. A guide camera that keeps dropping out is usually its USB link: give it its own
cable rather than the main camera's hub.

**Predictive PEC** (Guiding settings, RA *Algorithm*): mounts have a periodic error in RA, and a strain-wave mount like
the AM3 a large, fast one. Hysteresis only corrects it after it shows; Predictive PEC learns it while guiding (the RA
error plus every correction sent, so the mount's own motion), finds its period, and corrects each frame's predicted
wander ahead of time, with a gentler reactive part (*Reactive*, 50%) for the rest. It needs two cycles of the
period before it predicts (often 10–20 minutes), guiding as Hysteresis until then; the Guiding tab shows *learning*
or *predicting* with the period, how much of the motion it explains and its size. *PE period* 0 finds it; the
guiding assistant reports it from a long enough run if you want to set it. A period you enter is a hint, not the
answer: it's used as given until two cycles have been seen, then the real one is looked for within 10% of it (the
Guiding tab shows the one in use), so a rough figure is fine and keeps it from settling on something unrelated. A
second period elsewhere is still picked up, and a hint with nothing near it is dropped for what the data shows. It starts learning again when guiding
starts (after a slew), after a meridian flip and after a minute without frames; dithers don't disturb it. The
built-in profile *ZWO AM mount + PEC* turns it on with the AM settings.

**Dec backlash compensation** (Guiding settings, Dec *Backlash comp*, on by default): Dec gears have some slack, so
when a correction reverses (north after south), the first part of the pulse only takes up the slack and the star
doesn't move, and guiding lags behind after every reversal. Calibration measures it (the South steps come back short
of the North ones by the backlash) and the Guiding tab shows it ("Dec backlash 9.6″ (750 ms)"). Guiding then adds
that much pulse whenever Dec reverses, and adjusts it as it goes: if the star still needs pushing the same way the
frame after, the next reversal gets a little more; if it overshot, less. Under half a pixel measured counts as no
backlash. It matters most when Dec reverses often (polar alignment close to perfect, or Dec corrections both ways);
with Dec drifting steadily one way, Resist Switch rarely reverses anyway. Calibrate again after changing the
mount's Dec balance or gear mesh, as both change the backlash.

**Lowpass2** (Guiding settings, Dec *Algorithm*): instead of Resist Switch, Dec can fit a straight line through its
last 40 errors and correct to the line, so the seeing's jitter averages out while a steady drift is still followed,
and it reverses as soon as the line does. It suits a well polar-aligned mount in poor seeing; Resist Switch stays the
better choice when Dec backlash is large. It uses the same aggressiveness and min move (Fast switch is Resist
Switch's own).

**Brightness jumps** (Guiding settings, Guide star): a guide frame whose star is suddenly much brighter or fainter
than over the last ten frames (by more than 50% to start with) usually has something wrong with it: a satellite or
plane crossing, a hot pixel, a cloud edge, another star drifting into the box. Its position can't be trusted, so it
isn't corrected (the guide log has it as a dropped frame, *Star mass changed*). If the change lasts five frames,
it's taken as the star's brightness now (cloud thickening, say) and guiding carries on. 0 turns the check off.

**Off-axis guider** (Guiding settings, Calibration): with an OAG the guide camera turns with the main camera, so a
calibration made before turning it points the wrong way after. Tick *Off-axis guider* and NOVA turns the calibration
by as much as the main camera has turned since it was made: as the rotator says when there's one connected,
otherwise as plate solves of the main camera's frames say (solve after turning the camera by hand, as matching the
planned framing does anyway). The calibration summary shows how far it has turned, and the guide log notes each turn.
If guiding runs away after turning the camera, the guide image turns the other way round from the main one: tick
*Reversed*. A meridian flip isn't a turn: that's allowed for already. With a guide scope leave it off.

**Comets** (Guiding settings, Comet): guiding on a comet or asteroid, rather than a star, needs the lock position to
move with it, so it stays still in the frames while the stars trail. Tick *Follow* and enter its rates from an
ephemeris (JPL Horizons, say) in arcseconds an hour: RA as motion on the sky, east positive (Horizons' *dRA×cosD*),
and Dec, north positive. Each guide frame moves the lock by as far as it has gone since the last; it needs the guide
camera's image scale (Guide scope optics) and a calibration. Set the rates again every hour or so for a fast-moving
object, and untick *Follow* for ordinary targets.

**Seeing or settings?** Under the graph (and under the Guider panel's graph, with PHD2 too) NOVA says what limits the
guiding, once there are 30 steady steps: *seeing-limited* (errors the size of the seeing: nothing to gain),
*within the min move* (the guider is leaving small errors alone on purpose), *see-saws* (corrections overshoot or chase
the seeing: lower the aggressiveness or raise the min move), or *lags* (slow wander the corrections don't catch:
raise the aggressiveness). It also says how much guiding adds to star size (FWHM ≈ 2.35 × the total RMS) next to the
latest frame's FWHM, to show whether it matters.

The **Assistant** button (Guiding tab) is PHD2's Guiding Assistant: for 1–5 minutes it follows the star with
corrections off and measures the seeing (the frame-to-frame jitter no guider can follow), the drift (Dec drift gives
the least polar error) and RA's slower wander (periodic error). It suggests min moves just above the seeing jitter, and
longer exposures when the seeing is poor; **Apply** takes them. Run it after calibrating, so it measures along RA and
Dec, and with the scope near where you'll image.

**Guide logs**: NOVA's guider writes a log of every calibration (each step and the result) and every guide frame
(offsets, the error on each axis, the pulses sent, the star's brightness and SNR), with dithers, settling, lost stars
and settings changed mid-run. It's in PHD2's guide-log format, so the tools made for PHD2's logs can open it. One file
per night, `NOVA_GuideLog_<night>.txt` in the night's image folder (on the USB drive when frames go there), so it's
copied along with the night's frames. The Guiding tab lists the latest to download (under **Guide logs**, beside the
frame); **Guide log** in Guiding settings
turns it off.

Set the **Guide scope** optics, so the RMS and the calibration are in arcseconds. The Dec drift warning works the
same as with PHD2.

## Targets and framing

![The Targets tab: the camera's frame on M 31, with the altitude chart](images/desktop-targets-now.webp)

![The planning view: the Time menu open and the sky shown at another time](images/desktop-targets-time-menu.webp)

![The whole sky with tonight's list of targets](images/desktop-targets-sky.webp)

The **Targets** tab finds and frames what to image:

- **The sky chart fills the tab.** The target list, the framing controls and the altitude chart float over
  it. Hide each one with its ✕, and bring it back with the **Targets**, **Framing** and **Altitude** buttons
  in the chart's toolbar. Picking a target from the list hides the list and shows the framing controls.
  Move a panel by its heading (the altitude chart from anywhere on it), resize it from its bottom-right corner;
  double-click its heading to put it back, or **Layers → Put panels back** for all three. Each browser remembers them.
- **Search** the offline deep-sky catalogue by any name: `M 31`, `NGC 7000`, `C 20`, `Sh2-129`, `Heart`,
  `north america`. The planets and the Moon are found by name too.
- **Tonight** rates every object for the coming night at the active site: hours of darkness above an
  altitude, highest point, Moon distance. Filter by type, size and magnitude; sort by best, size, brightness
  or transit.
- **Sky chart**, Stellarium-style: drag to look anywhere, scroll to zoom from the whole sky to arcminutes.
  Horizon view (level horizon, compass points) or equatorial (north up); stars, constellation figures,
  deep-sky outlines, the Sun, Moon and planets, and survey imagery when zoomed in. The Moon shows its phase, lit on
  the Sun's side; Venus and Mercury show theirs too once zoomed in far enough to see their discs. Click any object, or any
  point of sky, to target it. The mount's position is shown live with its camera frame, and *Follow*
  keeps it centred while it slews. **Layers** turns the target, mount and solve boxes on and off, and can shade
  the best patch of sky for calibrating guiding.
- **Time** (in the chart's toolbar) shows the sky at another moment, to plan the night before it's dark or a night
  to come: type a date and time, drag along the night, or jump to sunset, dark, the middle of the night or dawn. The
  chart, the Sun, Moon and planets, the target's altitude, the Tonight list and the altitude chart (which marks the
  time shown) all follow it, and the chart stays on the target as the sky turns. While it isn't now, the page says so: a **Planning view** bar across the top with the
  time and how far off it is, a dashed border round the chart, and the Time button lit. The mount isn't drawn, and
  **Slew**, **Centre** and **Match rotation** are off, so a target that's up in the plan can't be slewed to as
  though it were up now; **Add to sequence** still works. **Back to now** returns to the present. The time isn't
  remembered: the page always opens on now.
- **Framing:** the camera's field (sensor size and active optics preset) on the chart, dragged into place,
  rotated (position angle of the frame's top, north through east) and optionally split into a mosaic. Its
  label shows the rotation (*Target 35.0°*); drag the small right angle just outside its bottom-right corner to
  turn it there on the chart, to the nearest half degree, or type the angle under Framing. The rotation starts at 0° each time the
  page opens. The last plate solve shows in green, with how far to turn
  the camera to match the plan.
- **Slew**, **Centre** (slew, solve and correct) or **Add to sequence** (one target per mosaic panel, with
  the framing's rotation). The altitude chart shows the night and twilight (shaded), with a key along its top:
  the target's altitude (solid), the minimum altitude from the list's **Above** filter (dashed yellow), the site's
  own horizon in the target's direction if it has one (shaded grey: below it, the target is behind the trees), the
  Moon (dashed grey) and now.
- **Match framing** (Image tab): frames exactly what the image on screen shows, for example a FITS file from
  an earlier night. NOVA plate solves it first if needed, then switches to Targets with the frame set to the
  image's centre and rotation. If the image came from a different camera or telescope, NOVA says so.
- **Match rotation**, for a camera turned by hand: NOVA takes a frame, solves it and says which way to turn
  the camera ("Turn the camera 12° clockwise, as seen from behind it"), with a dial. Press *Turned it: check
  again* until it's within 1°, then it re-centres. A frame turned 180° covers the same sky, so it never asks
  for more than 90°. If a turn moves the angle the opposite way, NOVA swaps clockwise and anticlockwise for
  your setup and remembers that. **With a rotator,** NOVA turns it instead, measuring after each move, and
  learns which way it turns the sky.

**Sky imagery,** chosen in the chart's toolbar:

- **DSS (stored, fast),** the default: the DSS colour survey as HiPS tiles (CDS), drawn by the page itself so
  panning and zooming are instant. The mini PC keeps every tile it shows in `~/.config/nova/sky/DSSColor/`.
  **⤓ Offline sky** downloads whole levels in advance for the field: level 5 (about 13″ per pixel, 16 380
  tiles, roughly 1 GB) suits framing at a few hundred mm. A stopped download carries on where it left off.
- **High-res DSS** (colour or red) and **wide-field Mellinger:** rendered for each view by CDS's
  [hips2fits](https://alasky.cds.unistra.fr/hips-image-services/hips2fits) service. Slower and online only,
  but as sharp as the survey goes. Cached in `~/.config/nova/survey-cache/`.

Without imagery the chart draws catalogue stars.

## Sequences

![The Plan tab: M 31 then M 33](images/desktop-plan.webp)

The **Plan** tab runs a night's imaging unattended, for one target or several in turn. Each target is a card in its
own colour, saying when it runs, its frames and how long they take; **Change** opens one to edit. *Start*, *Between
frames* and *At the end* are for the whole night, and say what they're set to until you open them:

1. **Start:** cool the camera. With a roof, open it (once the weather is safe) and unpark the mount, see
   [Roof and weather](#roof-and-weather). Then for each target: wait for its *start after* time and until it's above
   its *minimum altitude* (or the horizon) and clear of the site's own [horizon](#mount-and-site), slew and centre (plate solving), optionally match the camera's
   rotation, autofocus with its first filter, start guiding.
2. **Frames:** rows of filter × exposure × count (optionally gain, offset, binning, frame type), taken row by
   row or cycled (L, R, G, B, L…, so clouds later still leave a full set). Saved to `<night>/<target>/` in the
   image folder.
3. **Between frames:** dither every N frames (waits for PHD2 to settle); refocus when the filter changes, the
   temperature moves (2 °C by default), HFR gets worse or every N frames; restart guiding if it stopped. If
   guiding can't start at all (with NOVA's guider: no guide camera), the log says why and that frames are
   unguided, and guiding starts again before the next frame as soon as it can.
4. **Meridian flip** (German equatorial mounts): once the target is N minutes past the meridian, stop
   guiding, GoTo the target again so the mount changes sides, re-centre, optionally refocus, and guide again.
   A frame that would run past the latest time isn't started; the sequence waits for the flip. Flips happen between
   frames, so one due while a frame runs comes when that frame ends: the Plan tab shows when it will actually be
   ("flip ≈ 22:31, after this frame (latest 22:41)"), and the log warns about 5 minutes ahead. If the mount
   stays on the same side (some track past the meridian until their own limit), it retries every few minutes
   and stops after three tries.
5. **End:** stop guiding, optionally take flats, warm the camera gradually, park, close the roof.

**Live stack** on a target's *Frames* line stacks its light frames as they come, to watch it build up in the Image
tab, and saves the stack in its `Stacked` folder when the target ends (see [Live stacking](#live-stacking)).

**Imaging presets:** **Preset ▾** beside a target's frames keeps sets of frames you use often. Set the frames up once and
choose *Save these frames as a preset…*; then pick it on any other target to fill in its frames, and **Use for all
targets** if the whole plan should have them (**Undo** puts the old ones back). Only the frames and their order change.
Saving under a name you've already used replaces that preset. Editing a target's frames afterwards doesn't change the
preset.

**The night ends** at astronomical dawn unless you choose otherwise (At the end → *Stop the night at*: nautical
dawn, sunrise, a set time, or never). From then no frame is started that wouldn't finish in time, targets still to
come are skipped, and the end steps run. The Plan tab shows when that will be. A sequence started after
dawn (testing in morning twilight, say) runs until the next one. Dawn needs your site, set in the Mount panel;
where the Sun never gets 18° down (short summer nights far north) it uses nautical dawn or sunrise.

**Pause** (after the current frame), **Resume**, **Skip row** and **Abort** work while it runs. A target ends
when its frames are done, at its *stop at* time (no frame is started that would run past it), or when it
sinks below its minimum altitude or goes behind the site's horizon for good (behind a tree for a while, it waits).
One whose window has passed, or that won't rise in time, is skipped.
Frame counts, *Refocus when* and *At the end* (including when the night ends) can be changed while it runs; the
rest is fixed once it starts. While it runs, the progress box shows the current exposure (or, between frames,
what's happening: autofocus, a slew, a dither), the whole sequence's progress, and when it should finish. Sequences are saved by name (**File ▾** → *Save*) in `~/.config/nova/sequences/`;
the trash can deletes the one that's open. A plan can be saved unfinished, say without its targets' coordinates, but
needs everything filled in to start.

**Plan on another computer:** **File ▾** → *Download this plan* saves what's on screen as a file (ending in
`.nova-plan.json`), and *Upload a plan…* opens one, say from a computer at home running NOVA's simulator. An uploaded
plan is checked, saved with your other plans and shown for you to look over: it isn't started until you press
**Start sequence**. NOVA says if it uses filters that aren't in your wheel, and if you already have a saved plan of that
name it gets a new one, so nothing is overwritten.

## Flats

**Flats…** in the Plan tab, for a panel switched on by hand (or a T-shirt or tablet): NOVA asks you to
put the panel on, then finds the exposure for the brightness you want (50% of full scale by default) from a
few test frames, and remembers it for next time. It takes the flats, checking each one and retaking any that
are off. Then it asks you to switch the panel off and cover the scope, and takes as many dark flats at the
same exposure. If even the shortest exposure is too bright, it asks you to dim the panel. They're saved in
the night's folder under `Flats/<name>/`, as `Flat` and `Dark` frames.

**With a flat panel NOVA can control** (an INDI light box or flip-flat), nobody needs to be at the scope: NOVA
closes the cover, switches the light on and sets its brightness, dimming or brightening it as needed. For
dark flats it switches the light off, then opens the cover again if it was open. Untick **Use the panel** in
the Flats… dialog to do it by hand instead. The **Flat panel** box in the left column (**Flats** among the
icons in the compact layout) switches the light, sets its brightness and opens or closes the cover; its **Flats wizard…** button opens the same Flats dialog. In a sequence, a closed cover is opened before each
target, and closed when the sequence parks at the end.

In a sequence, **Flats (before turning the camera, and at the end)** takes flats before the rotation helper
turns the camera to a different angle for the next target. Targets at the same angle share one set, named
for all of them, e.g. `Flats/M 31 + M 33 (35°)`. It also takes flats at the end of the night, after parking.
Between targets it carries on without flats if nobody puts the panel on within 20 minutes; at the end it
waits for you.

## Roof and weather

NOVA works with an observatory's **roof** and **weather station** through INDI: a roll-off roof (INDI's RollOff
Simulator, rolloffino, the Universal RoR and others, which open by unparking and close by parking), or a dome's
shutter (NOVA doesn't turn a dome to follow the telescope). For the weather, any INDI weather station or safety
monitor: a rain or cloud sensor, OpenWeatherMap, Weather Watcher, the weather safety proxy. Start their drivers in
**Drivers…** like any other. Some mounts' drivers (OnStep's, for one) offer weather too, with or without sensors, so
**Automatic** never picks a mount: if yours has weather sensors, choose it yourself.

The **Observatory** box in the left column (**Roof** among the icons in the compact layout) shows both:

- **Roof:** open, closed or moving, with **Open**, **Close** and **Stop**. It only closes with the mount
  parked, so it can't come down on the telescope: Close is greyed out until then, and says why. The mount can't be
  unparked while the roof is closed either.
- **Weather:** safe, a warning (close to a limit) or unsafe, from the weather station, with its readings, each with
  a dot in its colour. Every change goes in the activity log.

**In a sequence** (the Plan's settings, shown when there's a roof or a weather station):

- **Open the roof and unpark** (Start): before the first target, once the weather is safe. Off, a closed roof stops
  the sequence instead.
- **Close up for unsafe weather, open after N min safe** (Start): as soon as the weather station says unsafe, the
  frame running is abandoned (rain doesn't wait for a 5-minute frame to end), guiding stops, the mount parks and
  the roof closes. Once it has been safe for N minutes (15 by default), the roof opens, the mount unparks and the
  target is centred again, focused and guided, and the sequence carries on. If the night (or the target's stop time)
  ends first, it stays closed. A warning alone doesn't close up. Your phone hears about both if
  [notifications](#notifications) are on (as "needs you").
- **Close the roof** (At the end): parks the mount (even with *Park the mount* off), then closes the roof.
- **A sequence that fails** (something it can't carry on from) parks the mount and closes the roof too. **Abort**
  leaves both as they are: you're there.

Outside a sequence, NOVA logs unsafe weather and tells your phone if the roof is open, but leaves the roof to you.

## Power box

With a power box connected, the **Power box** panel (**Power** among the icons on a tablet or phone) shows its voltage,
current and power, as far as it measures them, and:

- **12 V outputs:** a switch for each, with what it's drawing if the box measures that. Switching one off asks first,
  as whatever is plugged into it loses power straight away.
- **Lock** marks an output **Always on**: it can't be switched off here until you press **Always on** again. Use it for
  the mount and for the mini PC itself, if they're powered from the box. The driver's own settings (⚙) don't know
  about it, so they can still switch it off.
- **Dew heaters:** a switch and the heat for each. **Auto**, on boxes that have it, leaves the heat to the box.

While a plan runs, the outputs are locked; the dew heaters aren't. The names are the ones in the driver's settings (⚙
beside the power box in the Equipment list), which is also where its USB ports and adjustable voltage are.

**Disconnect equipment** leaves the power box connected: some boxes switch everything plugged into them off for a moment
when they connect. When NOVA does connect the box, it gives the rest a few seconds to start up before connecting it. To
disconnect the box itself, use its driver's settings (⚙).

This needs a driver that uses INDI's standard power controls, in INDI 2.1.7 or newer. Other power boxes are still
listed, with their controls in the driver's settings.

## Image history

![Two frames side by side, with what changed between them](images/desktop-image-side.webp)

The Image tab keeps the last few images (5 by default, 3–20) down its right-hand side, as thumbnails with
time, exposure, HFR and stars. Autofocus and polar alignment frames aren't kept. Click one to look at it:
solve it, show its stars or names, read its header, download it, or match framing to it. While you look at
an older image, new frames don't take over: the newest shows **new**; click it to follow the latest again.
📌 pins an image so newer ones don't push it out.

**Side** shows two images side by side, zoomed and moved together. **Blink** switches between them in the
same place: the quickest way to see focus, tracking or cloud. Both show a table of what changed: stars, HFR,
FWHM, background and noise, and, when both are solved, how far the pointing and rotation moved. The pin tucks
the history away to a strip at the right, so the image gets the room; point at the strip (or tap it) to slide it in.

**File ▾** opens a FITS file *from this computer* (the one you're browsing from) or *from the mini PC* (its image
folders, or a mounted USB drive), to solve it, look at its stars or match framing to it.

## Live stacking

Optional: frames stacked as they come, so a faint target builds up on screen through the night instead of each
frame showing only its own noise. It's a look at how the target is coming along (and something to share on the
night), not a replacement for stacking properly afterwards: every frame is still saved as usual.

- **In the Image tab:** with the **Live stack** switch on, **Expose** (the shutter, in the compact layout) takes
  frame after frame and stacks them, until **Abort**: there's no need for **Loop**, which shows as on. **Frame** |
  **Stack** picks which the viewer shows (and **Pop out** shows the same).
- **In a sequence:** tick **Live stack** on a target (on its *Frames* line). Its light frames are stacked while it
  runs, and when the target ends the stack is saved and started afresh for the next one.

How it works:

- Each frame is lined up on the first frame's stars (so dithers, drift, a little field rotation and a meridian
  flip don't matter), its background matched, and averaged in. After five frames, anything far brighter or darker
  than a pixel's usual (a satellite or plane trail, a cosmic ray) is left out. Hot pixels are removed.
- One stack per target, filter and exposure: an LRGB sequence builds one stack for each filter.
- A frame is left out of the stack (but still saved) when too few of its stars line up (clouds, or a different
  field), or its stars are much fatter than the stack's usual (wind, focus). **Left out** counts them, and the
  line under it says why the last one was.
- Only light frames. Autofocus, plate solving, polar alignment and flats frames never are.
- Stacked at half the camera's resolution (a colour camera's four pixels make one colour pixel, a mono camera's
  frames are binned 2×2), which keeps it quick and is plenty for watching it build up.
- It works in the background, one frame at a time, so the next exposure is never held up.

**Save** writes the stack as it is now, as a 32-bit FITS file (with the number of frames and total exposure in its
header) and a stretched PNG, in the night's `Stacked` folder (`<night>/<target>/Stacked/` for a sequence target).
**Reset** starts it again from the next frame. A sequence target's stack is saved by itself when the target ends.

## Stellarium

Three ways to use [Stellarium](https://stellarium.org/) on the computer you browse from:

- **From Stellarium** (the Mount panel's *Stellarium* section) takes the object selected in Stellarium: it fills the target boxes and frames
  it in the Targets tab (the yellow frame), ready to slew, centre or add to a sequence. Needs
  Stellarium's *Remote Control* plugin (port 8090), plus either *Enable CORS* there with NOVA's address as
  the origin, or Stellarium allowed through that computer's firewall.
  Test it with `http://localhost:8090/api/main/status` on that computer: it should show a page of text. If it
  doesn't on Windows, look in `%APPDATA%\Stellarium\log.txt` for *Cannot bind on port 8090: The address is
  protected*: Windows has set that port aside (Hyper-V, WSL and Docker reserve blocks of ports; `netsh interface
  ipv4 show excludedportrange protocol=tcp` lists them). Pick a port outside those ranges in the plugin's
  settings, and the same port in the Mount panel's *Stellarium* section.
- **NOVA as a telescope:** in Stellarium's *Telescope Control* plugin add a telescope → *External software or
  a remote computer*, host = the mini PC, port **10001**, coordinate system J2000. Stellarium's reticle
  follows the mount, and Ctrl+1 slews there and plate solves until centred. Settings in `/etc/nova/nova.env`:
  `Nova__StellariumPort` (0 = off), `Nova__StellariumGoto` (`Center` or `Slew`), `Nova__StellariumEquinox`
  (`J2000` or `JNow`, matching Stellarium).
- **Camera angle in Oculars:** after a plate solve, *→ Stellarium* (or automatically, ticked in the Mount panel's
  *Stellarium* section) turns Stellarium's Oculars sensor frame to the camera's solved angle. Check once
  against a real image and adjust *Angle offset* / *Reverse* if needed.

## Webcam

![The Webcam tab: the telescope in the back yard at night](images/webcam-tab-v2.webp)

A USB webcam on the mini PC, pointed at the rig, lets you watch it from indoors: the mount turning, a cable snagging,
the dew shield, the flat panel. Plug it in and open the **Webcam** tab: the live view, with the webcam, size and frame
rate (640×480 at 5 fps is plenty), and **Snapshot** to save a picture. **Pop out** opens it in a small window that stays
on screen whichever tab is showing (drag it by its title, resize it from its bottom-right corner; ⤢ goes to the tab, ✕ or **Pop out** again closes it); each browser remembers it.
Night mode turns it red like the rest. **Controls** opens the webcam's own settings beside the picture, as the webcam
offers them: brightness, contrast, gain, exposure (turn *Auto exposure* to manual to set the time, useful at night),
white balance, focus, power line frequency (match your mains, 50 or 60 Hz, to stop flicker under lights). They change
straight away, are kept for that webcam and set again whenever it starts; **Reset to defaults** goes back.

**Night boost** (beside the frame rate) sees in the dark without an infrared light: it averages the last 2, 5 or 10
seconds of frames, which keeps the faint light and smooths the noise away, then brightens the result. It's worked
out in your browser, so the mini PC does no more than usual, and each browser keeps its own choice. Anything moving
blurs over those seconds (a slewing mount becomes a smear), so it's for checking the rig rather than watching it move.
**Snapshot** saves the boosted picture while it's on. The webcam's own manual exposure and gain, turned up, add to it.

It costs next to nothing: the webcam runs only while the tab or the popped-out window is open (it stops 10 s after
nobody watches), and its frames are passed on as the webcam compresses them, without converting. A few things help:
- **Plug it into a different USB port from the cameras.** A webcam on the same USB 2 hub as a USB 2 guide camera (the
  ASI120MM Mini) can take bandwidth it needs, and guide frames come late or not at all.
- For seeing anything in the dark: Night boost, a webcam with infrared night vision or a "starlight" sensor, or a
  dim red lamp.
- It needs `ffmpeg`, and `v4l-utils` for the controls (setup installs both; `nova doctor` checks them and lists the
  webcams it sees).

## Notifications

NOVA can tell your phone when a sequence needs you, through [ntfy](https://ntfy.sh), a free app for Android and
iPhone. In NOVA: ⏻ → **Notifications…**, tick *Send notifications*, and keep the random topic it suggests (anyone
who knows a topic can read its messages, so it should be hard to guess). In the ntfy app, add a subscription to
that topic, then press **Send a test**. It tells you when:

- a sequence finishes, with each target's frames and whether the mount parked;
- a sequence stops with an error;
- a target is skipped because something went wrong (centring, say);
- NOVA is waiting for you: putting the flat panel on, or turning the camera for the next target;
- guiding has lost its star for a few minutes during a sequence (and when it's back);
- a meridian flip is about 5 minutes away;
- the mini PC has started and NOVA is ready, with the address to open (after a boot, once the network's up; not
  when NOVA alone restarts after an update, nor on its hotspot, which has no internet to send it through);
- frames can't go to the chosen USB drive (it's missing, full or was pulled out), so they're going to the mini PC.

Each can be turned off. The mini PC needs internet for messages to arrive; without it they're only noted in
the activity log. Your own ntfy server works too: set its address, and an access token if it needs one.

## The mini PC

- **⏻ in the header** restarts or shuts down the mini PC, optionally parking the mount and turning the
  camera's cooler off first. It's also where you set, change or remove NOVA's password, and sign this browser
  out (see [Network, ports and security](INSTALL.md#network-ports-and-security)).
- **Back up and restore** (⏻ → **Back up settings** / **Restore settings…**): all of NOVA's settings in one zip, to
  keep or to move to another mini PC: sites, optics, equipment profiles, sequences, the guider with its calibration
  and darks, autofocus, notifications, the password, the INDI driver list and the hotspot. Caches that fill
  themselves again (sky tiles, image history) are left out. It holds your password, notification token, hotspot
  password and sites, so keep it private. Restoring replaces every setting with the backup's (not a mixture), then
  NOVA restarts to finish and the page reloads.
- **The header** shows its network (wired, Wi-Fi with signal, or its own hotspot) and address. Click it for the
  **Network** dialog and the Wi-Fi hotspot.
- **Terminal** (the Mini PC box at the top of the Mini PC tab): a shell on the mini PC in the browser, for `nova
  doctor`, `journalctl`, `sudo apt …` and the like, without an SSH client. It runs as NOVA's user (`sudo` asks for
  that user's Linux password, not your NOVA password, as the line at the top says), with colours, resizing and full-screen programs such as `htop` or `nano`. Drag its bottom edge to
  resize it; ⤢ makes it taller. Because it's a shell, it's only offered **once a NOVA password is set** (⏻ → Set a
  password…), and only to a browser signed in with it. It needs `ttyd` (setup installs it), which runs only while a
  terminal is open, listening on a file only NOVA's user can open, never on the network. `nova update` works from it:
  the install stops NOVA (and so the terminal), so it carries on in the background, and the page comes back a minute
  later when NOVA restarts.
- **New releases:** once a day the mini PC asks GitHub whether a newer NOVA release is out. When one is, an
  **Update** button appears in the top bar (desktop layout) and the Mini PC box says so beside NOVA's version; either
  opens that release's notes with an **Update** button: it downloads and installs the release (as `nova update`
  would), NOVA restarts, and the page reloads by itself a minute or two later. It's refused while a sequence,
  exposure, autofocus, polar alignment or flats are running. If it fails, the dialog shows why. NOVA never updates
  without you pressing it. (A mini PC set up before 0.4.5 needs one `nova update` in the terminal first; the
  button works from then on.) **Not now** puts that release away on this browser until the next one. The Mini PC
  box's **Updates** line has **Check for updates** (asks straight away) and **check daily** (turns the daily check
  off). With no internet the check is skipped quietly. A NOVA built from source shows the latest release but isn't
  told to update.
- **Diagnostics** (beside Terminal) downloads one zip for looking into a problem, or to attach to a bug report:
  NOVA's activity log and its own log, the INDI drivers' log and the kernel's USB messages (the last 36 hours), `nova
  doctor`, the system (OS, disks, memory, USB devices) and NOVA's settings. Passwords, tokens, the Bluetooth code and
  your sites' coordinates are blanked, and the password file is left out.
- **The mini PC's clock:** the sky NOVA works out, and the time it gives the mount, come from the mini PC's clock.
  With internet it's kept right by itself; at a site with none (on the hotspot, say) nothing corrects it, and a clock
  that's out puts targets and GoTos out with it. So the page compares it with the clock of the device it's open on
  (when it opens, and every 10 minutes), and when they're more than a minute apart it says by how much and offers
  **Set it from this device**: the mini PC's clock is set to that device's, and a connected mount is sent the new
  time. A phone's clock comes from the mobile network, so it's a good one to set from; check a laptop's first. While
  the mini PC's clock is being set from the internet it's trusted and nothing is offered (then it's the device that's
  out), and it isn't changed while a sequence runs. *Not now* hides it until the page is next opened.
- **Failing USB devices:** NOVA watches the kernel's messages, and when a device drops off USB or fails to answer 3
  or more times in a minute (a guide camera with a bad cable, say), the activity log names it and suggests checking
  its cable and hub, at most every 10 minutes per device. The kernel's *reset* messages alone aren't counted: ZWO's
  cameras are reset at the start of every exposure, so a camera looping or guiding has one per frame and is fine.

### Wi-Fi hotspot (no Wi-Fi at the site)

When the mini PC finds no Wi-Fi to join, it can start its own Wi-Fi network so a phone or laptop can still reach
NOVA. Set it up at home, before you go:

1. Click the network name in the header, give the hotspot a **name** and a **password** (8 to 63 characters), and
   **Save**. *Start it when no Wi-Fi is found* is on.
2. Try it: **Start hotspot now**. This browser loses its connection; join the new network on your phone, then open
   **http://10.42.0.1:5000** (or http://*name*.local:5000). If nobody joins within 3 minutes, it goes back to your
   Wi-Fi by itself, so a test can't leave the mini PC out of reach. **Back to Wi-Fi** ends it.

In the field the mini PC starts it about 90 seconds after finding no Wi-Fi (or a cable with internet). The hotspot
gives out addresses but no internet, so a phone keeps using its mobile data for that. While nobody is on it, it
tries your Wi-Fi again every 5 minutes (turn that off if you'd rather it stayed up), so back home it rejoins by
itself. A plugged-in cable counts as connected, and a cable to a laptop is another way in.

It works with Ubuntu Server's own Wi-Fi setup (netplan: systemd-networkd and wpa_supplicant, with `hostapd`, which
setup installs), NetworkManager and iwd. `nova doctor` checks it; the mini PC's Wi-Fi adapter must be able to run a
hotspot (most can).
- **Updating, checks and logs** are done on the mini PC with the `nova` command; see
  [Installing NOVA](INSTALL.md#updating-and-the-nova-command).
