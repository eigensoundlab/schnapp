"""Create missing Unity .meta files for the package (existing ones keep their GUIDs).

Usage: python tools/make_metas.py [package_dir]
"""
import os
import sys
import uuid

PKG = sys.argv[1] if len(sys.argv) > 1 else "unity/com.eigensoundlab.schnapp"
TAIL = "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"


def body(path, guid):
    head = f"fileFormatVersion: 2\nguid: {guid}\n"
    if os.path.isdir(path):
        return head + "folderAsset: yes\nDefaultImporter:\n" + TAIL
    name = os.path.basename(path)
    if name.endswith(".cs"):
        return head + ("MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n"
                       "  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
    if name.endswith(".asmdef"):
        return head + "AssemblyDefinitionImporter:\n" + TAIL
    if name == "package.json":
        return head + "PackageManifestImporter:\n" + TAIL
    return head + "TextScriptImporter:\n" + TAIL


created = 0
for root, dirs, files in os.walk(PKG):
    dirs[:] = [d for d in dirs if not d.startswith(".")]
    for entry in dirs + files:
        if entry.endswith(".meta") or entry.startswith("."):
            continue
        path = os.path.join(root, entry)
        if not os.path.exists(path + ".meta"):
            with open(path + ".meta", "w", newline="\n") as f:
                f.write(body(path, uuid.uuid4().hex))
            created += 1
print(f"created {created} meta files")
