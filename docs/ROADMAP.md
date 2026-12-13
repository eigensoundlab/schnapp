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

- [ ] Capture record schema, presets, export profiles (draft in `spec/`)
- [ ] Unity: Game view, camera (RenderTexture, supersampling) and Device Simulator app-area capture
- [ ] Unity: clean rules (layer / `ExcludeFromSchnapp` component), pause-and-capture
- [ ] Unity: sidecar capture records, SHA-256, git commit detection
- [ ] Unity: preview window (thumbnails, retake, delete, open folder, multi-ratio guides, safe-area overlay)
- [ ] Unity: Shortcut Manager hotkey, runtime `Schnapp.Capture("id")` with custom state

## 0.2 — Video and batch

- [ ] Batch capture across a preset group
- [ ] OBS: obs-websocket "Match OBS" (canvas size, crop, start/stop record, clip records)
- [ ] OBS: Spout (Windows) / Syphon (macOS) output of the capture camera
- [ ] Embedded XMP in PNG/JPG
- [ ] OpenUPM release, Zenodo DOI for the release

## 0.3 — Godot adapter

- [ ] `addons/schnapp` editor plugin (GDScript), same presets and records
- [ ] Godot Asset Library release

## 0.4 — Blender add-on

- [ ] Viewport and render capture from Blender (Python add-on)
- [ ] Record active camera, view layer, render engine, frame, scene properties
- [ ] Useful for asset previews, technical illustration and research figures

## Later — Schnapp Desk

- [ ] Standalone companion app that watches capture folders and receives captures from adapters
- [ ] Gallery with metadata search, tags, captions and alt-text editing
- [ ] Export profiles (store / devlog / archive), store-size validation, contact sheets
- [ ] One OBS bridge for every adapter
- [ ] Export a figure set with a citation file and related identifiers for papers and datasets
- [ ] More adapters: Unreal, web/WebGL builds, Krita, external windows
