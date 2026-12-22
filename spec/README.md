# Schnapp spec (v0.1, draft)

The spec is the engine-neutral core of Schnapp. Every adapter (Unity, Godot, Blender, …) reads the same
presets and writes the same capture records, so captures from different tools can be browsed, searched,
exported and cited together.

## Files

| File | Purpose |
|---|---|
| [`capture-record.schema.json`](capture-record.schema.json) | JSON Schema (2020-12) of a capture record |
| [`presets.json`](presets.json) | Capture presets grouped by aspect ratio |
| [`examples/`](examples/) | Example records |

## Capture record

A capture record describes one capture (image or video clip). It is written next to the media file as
`<file>.schnapp.json`, e.g. `level1-boss.png` → `level1-boss.png.schnapp.json`. Adapters may also embed
it as XMP in PNG/JPG; the sidecar stays the source of truth.

Sections, all optional except `schnapp` and `media`:

| Section | What it holds |
|---|---|
| `schnapp` | Spec version, UUID, timestamp, tool, export profile applied |
| `media` | File, kind, format, size, alpha, color space, SHA-256, variants (e.g. framed copy) |
| `capture` | Mode, label, window title (editor windows), preset, aspect, supersampling, device, simulated, orientation, dpi, safe area (top-left origin), clean rules, frame/time, markers (video) |
| `environment` | Engine and version, render pipeline, graphics API, build target, quality level |
| `project` | Name, version, build number, application id, repository, branch, commit, dirty flag |
| `scene` | Scene path, camera pose and projection (with coordinate system), free-form game state |
| `annotation` | Title, caption, alt text, tags, creators (with ORCID), image license (SPDX), language |
| `research` | Experiment, condition, trial, seed, parameters, related identifiers (DataCite relations) |
| `links` | Issues, devlog posts, store pages |
| `extensions` | Reverse-domain keyed vendor data |

## Export profiles

| Profile | Media metadata | Sidecar |
|---|---|---|
| `store` | All embedded metadata removed | Not exported |
| `devlog` | Caption, alt, tags, creators, license | Exported without project internals (commit, dirty, research) |
| `archive` | Full | Full |

## Privacy rules for adapters

- Never record host names, user names, e-mail addresses or absolute file paths.
- Paths are project-relative.
- `project.commit` and `research` are dropped by the `devlog` profile unless the user keeps them.

## Versioning

`specVersion` follows `MAJOR.MINOR`. Minor versions only add optional fields; readers ignore unknown
sections inside `extensions` and must reject records with an unknown major version.
