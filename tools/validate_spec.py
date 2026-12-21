"""Checks run in CI and before releases.

- capture record schema is valid and every example in spec/examples validates
- presets have unique ids and positive sizes; the Unity package copy matches spec/presets.json
- versions agree: package.json, CITATION.cff, SchnappRecord.PackageVersion
- every file and folder in the Unity package has a .meta file, no orphan metas, unique GUIDs

Usage: python tools/validate_spec.py   (needs: pip install "jsonschema[format]>=4.18")
"""
import glob
import json
import os
import re
import sys

from jsonschema import Draft202012Validator, FormatChecker

PKG = "unity/com.eigensoundlab.schnapp"
errors = []


def check(condition, message):
    if not condition:
        errors.append(message)


# Schema and examples
schema = json.load(open("spec/capture-record.schema.json", encoding="utf-8"))
Draft202012Validator.check_schema(schema)
validator = Draft202012Validator(schema, format_checker=FormatChecker())
examples = sorted(glob.glob("spec/examples/*.schnapp.json"))
check(examples, "no examples in spec/examples")
for path in examples:
    for error in validator.iter_errors(json.load(open(path, encoding="utf-8"))):
        errors.append(f"{path}: {'/'.join(map(str, error.path))}: {error.message}")

# Presets
presets = json.load(open("spec/presets.json", encoding="utf-8"))
ids = [p["id"] for g in presets["groups"] for p in g["presets"]]
check(len(ids) == len(set(ids)), "duplicate preset ids in spec/presets.json")
check(not {"gameview", "custom"} & set(ids), "preset ids 'gameview' and 'custom' are reserved")
for g in presets["groups"]:
    for p in g["presets"]:
        check(p["width"] > 0 and p["height"] > 0, f"preset {p['id']} has a non-positive size")
with open("spec/presets.json", "rb") as a, open(f"{PKG}/Editor/presets.json", "rb") as b:
    check(a.read() == b.read(), f"{PKG}/Editor/presets.json differs from spec/presets.json (copy it over)")

# Versions
package_version = json.load(open(f"{PKG}/package.json", encoding="utf-8"))["version"]
citation = open("CITATION.cff", encoding="utf-8").read()
match = re.search(r"^version:\s*['\"]?([^'\"\s]+)", citation, re.M)
# CITATION.cff describes the last release; a pre-release package version (0.2.0-pre.1) doesn't need to match it.
if "-" not in package_version:
    check(match and match.group(1) == package_version, f"CITATION.cff version != package.json version {package_version}")
record_cs = open(f"{PKG}/Editor/SchnappRecord.cs", encoding="utf-8").read()
match = re.search(r'PackageVersion = "([^"]+)"', record_cs)
check(match and match.group(1) == package_version, f"SchnappRecord.PackageVersion != package.json version {package_version}")

# Unity meta files
guids = {}
for root, dirs, files in os.walk(PKG):
    dirs[:] = [d for d in dirs if not d.startswith(".")]
    names = set(dirs) | set(files)
    for entry in names:
        path = os.path.join(root, entry)
        if entry.startswith("."):
            continue
        if entry.endswith(".meta"):
            check(entry[:-5] in names, f"orphan meta file: {path}")
            text = open(path, encoding="utf-8").read()
            m = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", text, re.M)
            check(m is not None, f"no GUID in {path}")
            if m:
                check(m.group(1) not in guids, f"duplicate GUID in {path} and {guids.get(m.group(1))}")
                guids[m.group(1)] = path
        else:
            check(entry + ".meta" in names, f"missing meta file for {path} (run tools/make_metas.py)")

if errors:
    print("\n".join("ERROR: " + e for e in errors))
    sys.exit(1)
print(f"ok: schema, {len(examples)} example(s), {len(ids)} presets, version {package_version}, {len(guids)} meta files")
