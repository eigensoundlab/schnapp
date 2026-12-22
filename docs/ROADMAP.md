# Roadmap

Schnapp grows in layers: a shared spec, thin adapters per tool, and later a companion app that collects
captures from all of them.

```
            ┌──────────────── Schnapp Desk (companion app, later) ────────────────┐
            │ gallery · search by metadata · export profiles · OBS bridge · cite   │
            └───────────────▲───────────────▲───────────────▲─────────────────────┘
                            │ local protocol (files + optional localhost API)
        ┌───────────────────┼───────────────┼───────────────┼───────────────────┐
        │ Unity adapter     │ Godot adapter │ Blender add-on│ Web / other       │
        └───────────────────┴───────────────┴───────────────┴───────────────────┘
                              spec/: capture record · presets · profiles
```

## 0.1 — Spec and Unity core

- [x] Capture record schema, presets, export profiles (draft in `spec/`)
- [x] Unity: Game view, camera (RenderTexture, supersampling) and Device Simulator app-area capture
- [x] Unity: clean rules (layer / `ExcludeFromSchnapp` component), pause-and-capture
- [x] Unity: sidecar capture records, SHA-256, git commit detection
- [x] Unity: window with recent captures (show, open record, delete)
- [ ] Unity: multi-ratio framing guides and safe-area overlay on the Game view (moved to 0.3)
- [x] Unity: Device Simulator app-area capture, simulated device in records
- [x] Unity: preview window with capture record, optional generic device frame
- [x] Unity: Shortcut Manager hotkey, runtime `Schnapp.Capture("id")` with custom state

## 0.2 — Video, editor windows, context packs, promo images (released 2026-12-22)

- [ ] Batch capture across a preset group (0.3)
- [x] OBS: obs-websocket bridge (auto-connect, canvas size, start/stop record, markers, clip records)
- [x] OBS: automatic crop of the capture source to the app area (Fit to app area)
- [x] Editor window capture, Window frame style
- [x] Context pack (`<name>.context.md`)
- [x] Promo composer (browser page with templates and PNG export)
- [ ] OBS: Spout (Windows) / Syphon (macOS) output of the capture camera (later)
- [ ] Embedded XMP in PNG/JPG (0.3)
- [x] Release workflow: UPM tarball, .unitypackage, spec zip, `upm` branch
- [x] OpenUPM listing, Zenodo DOI

## 0.3 — Godot adapter

- [ ] `addons/schnapp` editor plugin (GDScript), same presets and records
- [ ] Godot Asset Library release, addon zip in GitHub releases

## 0.4 — Blender add-on

- [ ] Viewport and render capture from Blender (Python add-on)
- [ ] Record active camera, view layer, render engine, frame, scene properties
- [ ] Useful for asset previews, technical illustration and research figures
- [ ] Add-on zip in GitHub releases

## Later — Schnapp Desk

- [ ] Standalone companion app that watches capture folders and receives captures from adapters
- [ ] Gallery with metadata search, tags, captions and alt-text editing
- [ ] Export profiles (store / devlog / archive), store-size validation, contact sheets
- [ ] One OBS bridge for every adapter
- [ ] Export a figure set with a citation file and related identifiers for papers and datasets
- [ ] More adapters: Unreal, web/WebGL builds, Krita, external windows

## Snapshot ideas (candidates)

- **Context pack (for issues and LLMs):** capture + record + console errors/warnings since Play, selected
  object's components and values, scene hierarchy outline, package list, frame stats; exported as one
  Markdown file (plus images) to paste into an issue or an AI assistant.
- **Shot bookmarks:** save a camera pose + scene + state as a named shot and re-capture it on demand, for
  repeatable progress shots, before/after comparisons and reproducible research figures.
- **Before/after and visual diff:** capture a bookmark on two builds or settings, output side by side and a
  difference image; a baseline set can act as visual regression tests in CI.
- **Matrix capture:** one moment across a preset group, locales, themes or quality levels, with a contact sheet.
- **Editor window snaps:** Scene view, Inspector or any editor window, for documentation and tutorials.
- **Data passes:** depth, normals, object-id / segmentation masks next to the color image, for research and
  synthetic datasets.
- **Accessibility variants:** colour-vision deficiency simulations and grayscale versions of a capture.
- **Promo composer:** cover and social images built from a capture: title, tagline, feature chips, the
  framed capture and a capture-record card, at sizes for GitHub, OpenUPM, itch.io and stores (prototype:
  `tools/make_cover.py`, which renders `docs/images/schnapp-cover.png`).
- **Clips:** short GIF/MP4 clips with the same records (devlog), building on the OBS bridge.
