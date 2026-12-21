# Releasing

1. Update the version in all three places (CI checks they match; between releases the package can carry a
   pre-release version such as `0.2.0-pre.1` while `CITATION.cff` keeps the last release):
   - `unity/com.eigensoundlab.schnapp/package.json` → `version`
   - `CITATION.cff` → `version` (and add `date-released: YYYY-MM-DD`)
   - `unity/com.eigensoundlab.schnapp/Editor/SchnappRecord.cs` → `PackageVersion`
2. Move the `[Unreleased]` entries in the package `CHANGELOG.md` under the new version.
3. If `spec/presets.json` changed, copy it to `unity/com.eigensoundlab.schnapp/Editor/presets.json`.
4. If you added files to the package, run `python tools/make_metas.py` (or let Unity create the `.meta` files) and commit them.
5. Check locally: `python tools/validate_spec.py`.
6. Commit, then tag and push:

   ```
   git tag v0.1.0
   git push origin v0.1.0
   ```

The `release` workflow then:

- builds `com.eigensoundlab.schnapp-X.Y.Z.tgz` (Package Manager → Add package from tarball),
  `Schnapp-X.Y.Z.unitypackage` (imports to `Assets/Schnapp`) and `schnapp-spec-X.Y.Z.zip`,
- updates the `upm` branch and tags `upm/vX.Y.Z` (the package at the repository root, so
  `https://github.com/eigensoundlab/schnapp.git#upm/vX.Y.Z` installs that version),
- creates the GitHub release with those files; versions with a suffix such as `-pre.1` are marked pre-release.

Versions with a suffix (`0.2.0-pre.1`) are a good way to test the workflow before a real release.

## Zenodo DOI

Enable the repository once in Zenodo (Account → GitHub → switch on `eigensoundlab/schnapp`) **before**
tagging. Every published GitHub release is then archived with a DOI, using `CITATION.cff` for authors.
Records can't be deleted, so try the flow on the Zenodo Sandbox first if unsure.

## OpenUPM (optional)

Submit the package once at <https://openupm.com/packages/add/>. OpenUPM builds new versions from the
repository's tags.
