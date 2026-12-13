# Schnapp

**Clean, context-rich snapshots for game and app development, devlogs and research.**

Schnapp (from German *Schnappschuss*, "snapshot") captures just the app area of your running game or app,
at exact store and devlog sizes, without editor chrome or debug overlays, and stores *the context of the
moment* next to every image: engine, build, commit, scene, camera, game state, caption, alt text, license
and research parameters.

> Status: early design (v0.1). The capture record spec in [`spec/`](spec/) is being drafted first;
> engine adapters follow. See the [roadmap](docs/ROADMAP.md).

## Why

- **Store-ready stills.** Presets for itch.io, Steam, Apple App Store, Google Play and custom sizes,
  grouped by aspect ratio, with multi-ratio framing guides and no alpha where stores forbid it.
- **Clean captures.** Exclude debug HUDs, FPS counters and dev UI for the capture frame only.
- **Video too.** Hand the exact app area to OBS Studio (Spout/Syphon/NDI, or obs-websocket canvas + crop).
- **Context that survives.** Every capture can carry a *capture record*: a small, engine-neutral JSON
  sidecar (and optional embedded XMP) that says what, where, when, from which build, and under what
  conditions. Useful for devlogs, bug reports, documentation and reproducible research figures.
- **Privacy-aware export.** Profiles strip metadata for stores, keep captions for devlogs, keep everything
  for archives.

## Repository layout

| Path | Contents |
|---|---|
| [`spec/`](spec/) | Engine-neutral spec: capture record JSON Schema, presets, examples |
| [`unity/com.eigensoundlab.schnapp/`](unity/com.eigensoundlab.schnapp/) | Unity 6+ editor package (UPM) |
| [`godot/addons/schnapp/`](godot/addons/schnapp/) | Godot editor plugin (planned) |
| [`docs/`](docs/) | Roadmap and design notes |

## Install (Unity, once the first release is out)

Package Manager → **Add package from git URL**:

```
https://github.com/eigensoundlab/schnapp.git?path=/unity/com.eigensoundlab.schnapp
```

## Author

Daniel Sandner ([ORCID 0000-0002-1041-814X](https://orcid.org/0000-0002-1041-814X)),
[Eigensound](https://eigensound.com)

## License

[Apache License 2.0](LICENSE). See [NOTICE](NOTICE).
"Schnapp" and the Eigensound name are not licensed for use by derivative works (Apache-2.0, section 6).

## Citing

If Schnapp helps your research, please cite it. GitHub's **Cite this repository** button reads
[`CITATION.cff`](CITATION.cff); archived releases get a DOI via Zenodo.
