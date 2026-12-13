"""Build a classic .unitypackage from the UPM package folder, without Unity.

A .unitypackage is a gzipped tar with one folder per asset, named by the asset's GUID, holding
`pathname` (destination path), `asset.meta` and, for files, `asset`. GUIDs come from the .meta files,
so updates import over earlier versions instead of duplicating them.

Usage: python tools/build_unitypackage.py <package_dir> <output.unitypackage> [--root Assets/Schnapp]
"""
import argparse
import io
import os
import re
import tarfile

SKIP = {"package.json"}  # UPM manifest has no meaning inside Assets/


def guid_of(meta_path):
    with open(meta_path, encoding="utf-8") as f:
        match = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", f.read(), re.M)
    if not match:
        raise SystemExit(f"no GUID in {meta_path}")
    return match.group(1)


def add_bytes(tar, name, data):
    info = tarfile.TarInfo(name)
    info.size = len(data)
    info.mode = 0o644
    tar.addfile(info, io.BytesIO(data))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("package_dir")
    parser.add_argument("output")
    parser.add_argument("--root", default="Assets/Schnapp")
    args = parser.parse_args()

    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    count = 0
    with tarfile.open(args.output, "w:gz") as tar:
        for root, dirs, files in os.walk(args.package_dir):
            dirs[:] = sorted(d for d in dirs if not d.startswith("."))
            for entry in dirs + sorted(files):
                if entry.endswith(".meta") or entry.startswith(".") or entry in SKIP:
                    continue
                path = os.path.join(root, entry)
                meta = path + ".meta"
                if not os.path.exists(meta):
                    raise SystemExit(f"missing meta file: {meta}")
                guid = guid_of(meta)
                rel = os.path.relpath(path, args.package_dir).replace(os.sep, "/")
                add_bytes(tar, f"{guid}/pathname", f"{args.root}/{rel}".encode("utf-8"))
                with open(meta, "rb") as f:
                    add_bytes(tar, f"{guid}/asset.meta", f.read())
                if os.path.isfile(path):
                    with open(path, "rb") as f:
                        add_bytes(tar, f"{guid}/asset", f.read())
                count += 1
    print(f"wrote {args.output} ({count} assets under {args.root})")


if __name__ == "__main__":
    main()
