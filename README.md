# Schnapp

![Schnapp: clean, context-rich snapshots for game and app development](docs/images/schnapp-cover.png)

[![DOI](https://zenodo.org/badge/DOI/10.5281/zenodo.25169098.svg)](https://doi.org/10.5281/zenodo.25169098)

**Clean, context-rich snapshots for game and app development, devlogs and research.**

Schnapp (from German *Schnappschuss*, "snapshot") captures just the app area of your running game or app,
at exact store and devlog sizes, without editor chrome or debug overlays, and stores *the context of the
moment* next to every image: engine, build, commit, scene, camera, game state, caption, alt text, license
and research parameters.

> Status: v0.2. The Unity package captures stills (Game view, camera, Simulator, editor windows) with capture
> records, records clips through OBS, writes context packs and composes promo images. The spec in
> [`spec/`](spec/) is a draft. See the [roadmap](docs/ROADMAP.md).

## Why

- **Store-ready stills.** Presets for itch.io, Steam, Apple App Store, Google Play and custom sizes,
  grouped by aspect ratio, with multi-ratio framing guides and no alpha where stores forbid it.
- **Clean captures.** Exclude debug HUDs, FPS counters and dev UI for the capture frame only.
- **Video too.** Records through OBS Studio: connects automatically, fits the OBS source to the app area,
  and writes a capture record with markers for every clip.
- **Editor windows, context packs, promo images.** Capture any editor window; write a Markdown context pack
  for bug reports and AI assistants; compose cover and social images from a capture in the browser.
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

## Install (Unity 6+)

From the **+** menu in **Window > Package Manager**:

| Method | What to enter |
|---|---|
| Git URL, latest `main` | `https://github.com/eigensoundlab/schnapp.git?path=/unity/com.eigensoundlab.schnapp` |
| Git URL, a release | `https://github.com/eigensoundlab/schnapp.git#upm/v0.1.0` |
| Tarball | `com.eigensoundlab.schnapp-X.Y.Z.tgz` from [Releases](https://github.com/eigensoundlab/schnapp/releases) → **Add package from tarball** |
| Classic | `Schnapp-X.Y.Z.unitypackage` from Releases → **Assets > Import Package > Custom Package** |

Usage: see the [Unity package README](unity/com.eigensoundlab.schnapp/README.md).
Each release also ships the spec as a zip. How releases are made: [docs/RELEASING.md](docs/RELEASING.md).

## Author

Daniel Sandner ([ORCID 0000-0002-1041-814X](https://orcid.org/0000-0002-1041-814X)),
[Eigensound](https://eigensound.com)

## License

[Apache License 2.0](LICENSE). See [NOTICE](NOTICE).
"Schnapp" and the Eigensound name are not licensed for use by derivative works (Apache-2.0, section 6).

## Citing

If Schnapp helps your research, please cite it. GitHub's **Cite this repository** button reads
[`CITATION.cff`](CITATION.cff).

- All versions (concept DOI): [10.5281/zenodo.25169098](https://doi.org/10.5281/zenodo.25169098). It always resolves to the latest release.
- A specific version: each release has its own DOI, listed on the Zenodo record.

> Sandner, D. *Schnapp: clean, context-rich snapshots for game and app development.* Eigensound.
> https://doi.org/10.5281/zenodo.25169098
