# Schnapp for Unity

Clean, context-rich captures of the app area in Unity 6+: exact store and devlog sizes, debug UI hidden
for the capture frame, and a capture record (`<image>.schnapp.json`) next to every image.
Part of [Schnapp](https://github.com/eigensoundlab/schnapp).

## Install

Use any of these from the **+** menu in **Window > Package Manager**:

| Method | What to enter |
|---|---|
| Git URL, latest | `https://github.com/eigensoundlab/schnapp.git?path=/unity/com.eigensoundlab.schnapp` |
| Git URL, a release | `https://github.com/eigensoundlab/schnapp.git#upm/v0.1.0` |
| Tarball | Download `com.eigensoundlab.schnapp-X.Y.Z.tgz` from [Releases](https://github.com/eigensoundlab/schnapp/releases), then **Add package from tarball** |
| Classic | Download `Schnapp-X.Y.Z.unitypackage`, then **Assets > Import Package > Custom Package** (installs to `Assets/Schnapp`) |

Git URL installs need git on your PATH.

## Use

1. Open **Window > Schnapp** (or **Tools > Schnapp**).
2. Pick a **Mode**:
   - **Game View**: what the Game view shows, including Screen Space Overlay UI. Play mode, not paused.
     Output is the Game view resolution x supersampling, so set the Game view to the size you need.
     With the Device Simulator open, it captures only the app area at the simulated resolution and records
     the simulated device model, orientation and dpi.
   - **Camera**: one camera rendered at the exact preset size, with optional 2x/4x supersampling.
     Works in Edit mode, in Play mode and while paused. Screen Space Overlay UI is not included.
   - **Editor Window**: the Scene view, Inspector, Hierarchy, Console or any tool window as shown on screen,
     without its tab, at its size on screen. Pick a window, or leave *Last focused window* and click the window
     before capturing. Editor windows can show project names and paths, so check before sharing.
3. Pick a **Size** (Game view, custom, or a store preset) and press **Schnapp!** or **Ctrl/Cmd+Shift+K**.
   The shortcut also works while the Game view has focus in Play mode, as long as the Game view's
   **Unity Shortcuts** toggle is on. Rebind it in **Edit > Shortcuts > Main Menu > Tools > Schnapp > Capture**.

Captures go to `Schnapp Captures/` in the project folder (outside `Assets/`). Add it to `.gitignore` if
you don't want captures in version control.

### Recent captures and preview

**Click** a thumbnail to open **Schnapp Preview**: the image with its capture record, section by section
(values can be selected and copied). **Double-click** opens the image in your default app.
Under each thumbnail: **Folder** shows the file in Explorer/Finder, **Meta** opens the `.schnapp.json`
record, **Delete** removes the image, its framed copy and its record.

### Frames

**Frame > Add frame** (*Simulator only* or *Always*) writes an extra `<name>.framed.png` for devlogs,
web pages and promo images. The original stays at the exact store size; the record lists the framed copy
under `media.variants`.

- **Window** style: a generic app window with a title bar, for editor windows and tools.
- **Generic** style: rounded body and screen corners with adjustable bezel, color and 3D shading.
  It has no notch or buttons, so it imitates no real device.
- **Custom PNG** style: your own frame image with a transparent screen opening. The opening is detected
  automatically (or entered by hand), the frame is rotated to match the capture's orientation, and the
  capture is scaled to fill the opening under the frame. Use frames whose license allows your use.
- **Promo styling** for both: margin, soft drop shadow, and a transparent, solid or gradient background.
  The framed copy is always a PNG; with a transparent background it keeps alpha around the device,
  shadow included, so it sits cleanly on any web page or slide.

### OBS (video)

Schnapp works with a running OBS Studio 28 or newer through OBS's built-in WebSocket server.

1. In OBS, once: **Tools > WebSocket Server Settings**, check **Enable WebSocket server**, press **Apply**,
   and copy the password from **Show Connect Info**. Keep host `127.0.0.1` when OBS runs on the same computer.
2. In **Window > Schnapp > OBS**: turn on **Use OBS** and paste the password. It's kept in this computer's
   EditorPrefs, not in the project.

With **Connect automatically** on, Schnapp keeps trying quietly every few seconds, so it connects whenever
OBS is open and reconnects if OBS restarts. After a wrong password it stops retrying until you change it.

- **Match canvas** sets OBS's canvas and output resolution to the current Schnapp size.
- **Record / Stop** controls OBS recording. When a recording ends, Schnapp writes `<video>.schnapp.json`
  next to the video (kind `video`, duration, markers, plus the usual scene, project and annotation data).
  With **Records for OBS recordings** on, recordings started in OBS itself get a record too.
- **Mark** adds a labelled marker to the clip record, and an OBS chapter where the recording format
  supports chapters (Hybrid MP4).
- From code: `Schnapp.StartClip("boss_fight")`, `Schnapp.Mark("phase 2")`, `Schnapp.StopClip()`.
- Menu: **Tools > Schnapp > OBS** (Start Recording, Stop Recording, Add Marker, Match OBS Canvas).

**Fit to app area** makes OBS show exactly the game's render area:

1. In OBS, add a **Window Capture** of the Unity editor (or a **Display Capture**) to the current scene.
2. Keep the Game view or Simulator visible and press **Fit to app area**.

The Game view flashes magenta, then green, for about a second; Schnapp takes OBS screenshots of the source,
finds the rectangle that changed, and sets the source's crop and scaling so it fills the canvas (it also
matches the canvas to the current size when not recording). This works with window or display capture,
any display scaling or monitor layout, every render pipeline, in Edit and Play mode, and in the Device
Simulator. With a **Display Capture**, Schnapp also finds the right monitor: if the Game view isn't on the
captured one, it switches the source to each other monitor until it finds it. Fit again after moving or
resizing the Game view, or turn on **Fit before recording**.
**Capture source** picks the OBS source by name when the scene has several captures.

### Context pack

**Schnapp with context pack** (or **Tools > Schnapp > Capture with Context Pack**) also writes
`<name>.context.md` next to the capture and copies it to the clipboard: Unity version, render pipeline,
build target, play state, git branch and commit, game state, the selected objects with their component values,
an outline of the scene, recent console warnings and errors, and the package list. Paths inside the project
and the home folder are shortened. Paste it into a bug report or an AI assistant together with the image.

### Promo composer

**Promo** in Schnapp Preview (or **Tools > Schnapp > Promo Composer (Latest Capture)**) writes
`<name>.promo.html` next to the capture, with the image and its capture record embedded, and opens it in your
browser. Pick a template (game, editor tool, library, web app), edit the label, title, tagline, feature labels,
footer, side card and colours, choose a frame (device, window, browser, none), and export PNGs:

| Size | For |
|---|---|
| 1280 x 640 | GitHub social preview, OpenUPM |
| 1920 x 1080 | Devlogs, store pages |
| 630 x 500 | itch.io cover |

The page works offline and uploads nothing. For editor tools, capture the tool's window with **Editor Window**
mode first; the editor tool template puts it in a window frame with an install card.

### Clean captures

- Add **Exclude From Schnapp** to debug HUDs, FPS counters and dev buttons: their Renderers, Canvases and
  UI Toolkit documents are hidden for the capture frame only.
- Or pick **Hide layers**: those layers are removed from every camera for the capture frame.

### From code

```csharp
using Eigensoundlab.Schnapp;

Schnapp.SetState("level", 3);           // -> scene.state
Schnapp.SetParameter("seed", 42);       // -> research.parameters
Schnapp.Capture("boss_intro");          // -> capture.label, {label} in file names
```

In player builds `Schnapp.Capture` does nothing and returns false.

### Capture records and profiles

| Profile | Writes |
|---|---|
| Archive | Image + full record: engine, build target, render pipeline, app version, build number, application id, simulated device, git branch/commit/dirty, scene, camera pose, state, annotation, research |
| Devlog | Image + record without commit, dirty flag and research data |
| Store | Image only, no alpha by default |

Records follow [`spec/capture-record.schema.json`](https://github.com/eigensoundlab/schnapp/blob/main/spec/capture-record.schema.json).
They never contain host names, user names or absolute paths. Settings are per user, in `UserSettings/Schnapp.asset`.

## About

**Tools > Schnapp > About Schnapp** and the footer of **Window > Schnapp** show the installed version.

## Notes

- Supersampling is lowered automatically when a render would exceed 8192 pixels on a side or 36 megapixels,
  so a single capture can't keep the GPU busy long enough for Windows to reset the graphics driver.

- Requires Unity 6.0 or newer; developed against Unity 6.6.
- Camera mode renders through the render pipeline's standard render request (URP, HDRP), or `Camera.Render` in the Built-in pipeline.
- Camera mode resets the camera's aspect ratio to automatic after the capture.

Cite: [doi.org/10.5281/zenodo.25169098](https://doi.org/10.5281/zenodo.25169098) (all versions).

Author: Daniel Sandner ([ORCID 0000-0002-1041-814X](https://orcid.org/0000-0002-1041-814X)), [Eigensound](https://eigensound.com).
License: Apache-2.0.
