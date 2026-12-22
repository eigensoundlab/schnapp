# Changelog

All notable changes to this package are documented here, following [Keep a Changelog](https://keepachangelog.com/)
and [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.2.0] - 2026-12-22

### Added
- OBS bridge (OBS Studio 28+, built-in WebSocket server): connects automatically whenever OBS is open,
  Match canvas, Record / Stop, Mark (with OBS chapters where supported), and a capture record next to each
  recorded clip (`media.kind` video, duration, `capture.markers`). Password kept in EditorPrefs.
- OBS **Fit to app area**: finds the Game view's render area in the OBS capture source (a one-second
  magenta/green calibration seen through OBS screenshots) and crops and scales the source to fill the canvas.
  Works with window or display capture, any display scaling, all render pipelines, Edit and Play mode, and
  the Device Simulator. Optional **Fit before recording**; **Capture source** to pick the OBS source by name.
- Runtime API: `Schnapp.StartClip(label)`, `Schnapp.StopClip()`, `Schnapp.Mark(label)`.
- Tools > Schnapp > OBS menu (Start Recording, Stop Recording, Add Marker, Match OBS Canvas, Fit to App Area).
- Spec: `capture.markers`; example clip record.
- **Editor window capture** (mode *Editor Window*): the Scene view, Inspector, Hierarchy, Console or any tool
  window as shown on screen, without its tab; picks the last focused window or one by title.
- **Window** frame style: a generic app window (rounded corners, title bar with three dots) for editor tools.
- **Context pack**: *Schnapp with context pack* writes `<name>.context.md` next to the capture (environment,
  git state, selection with component values, scene outline, recent console warnings and errors, packages),
  with project and home paths shortened, and copies it to the clipboard for an issue or an AI assistant.
- **Promo composer**: *Promo* in Schnapp Preview (or Tools > Schnapp > Promo Composer) writes
  `<name>.promo.html` with the capture and its record embedded and opens it in the browser: game, editor tool,
  library and web app templates; editable texts, feature labels, card and colours; PNG export at 1280x640
  (GitHub, OpenUPM), 1920x1080 (devlog, store) and 630x500 (itch.io). Offline; nothing is uploaded.
- Spec: capture mode `editorWindow`, `capture.window`.
- OBS **Fit to app area** with a display capture finds the monitor: when the Game view isn't on the captured
  monitor, Schnapp switches the source to each other monitor until it finds it (Windows, macOS, Linux display
  capture), and puts the original monitor back if it's on none.

### Changed
- Captures keep the GPU work short: supersampling is lowered automatically when a render would exceed
  8192 pixels on a side or 36 megapixels (for example the iPad 13" preset at 4x becomes 2x). One very large
  render could make Windows reset the graphics driver, which ends the Editor.
- OBS connection errors name the cause (refused, timeout, address problem) with a matching hint; the host
  field accepts pasted forms like `ws://host:port/`, `host:port` and IPv6 addresses.

## [0.1.0] - 2026-12-14

First release.

### Added
- Game View capture (Play mode) and Camera capture (exact size, 1x/2x/4x supersampling, Edit mode and paused Play mode).
- Store and desktop presets (copy of `spec/presets.json`), Game view size and custom sizes.
- Clean captures: `ExcludeFromSchnapp` component and hidden layers, for the capture frame only.
- Capture records (`<image>.schnapp.json`, spec 0.1) with SHA-256, git info, camera pose, state, annotation and research data.
- Export profiles: Archive, Devlog, Store. Alpha removed by default.
- Window > Schnapp with settings, capture button and recent captures (show, open record, delete).
- Shortcut Ctrl/Cmd+Shift+K on Tools > Schnapp > Capture (rebindable), working in Edit mode, in the Device Simulator and with the Game view focused in Play mode.
- Tools > Schnapp menu: Capture, Open Window, Open Captures Folder, About Schnapp.
- Runtime API: `Schnapp.Capture(label)`, `Schnapp.SetState`, `Schnapp.SetParameter`.
- Schnapp Preview window: click a thumbnail to see the image with its capture record.
- Optional device frame, written as `<name>.framed.png` (always PNG with alpha) and listed in `media.variants`:
  generic frame with 3D shading, or a custom PNG frame with automatic screen detection and rotation.
- Promo styling for frames: margin, soft drop shadow, transparent, solid or gradient background.
- Version shown in the Schnapp window footer and in Tools > Schnapp > About Schnapp.
- Records include build number, application id, and simulated device, orientation and dpi from the Device Simulator.

### Fixed
- "EndLayoutGroup: BeginLayoutGroup must be called first" after capturing from the window button.
- Capture shortcut did nothing while the Game view had focus in Play mode (it is now a main menu shortcut).
