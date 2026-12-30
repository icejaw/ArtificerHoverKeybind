#!/usr/bin/env python3
"""Package the built plugin; never include game/dependency DLLs or publish remotely."""
import hashlib
import json
from pathlib import Path
import re
import struct
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "src/ArtificerHoverKeybind"
META = ROOT / "thunderstore"


def require(condition, message):
    if not condition:
        raise SystemExit(message)


manifest = json.loads((META / "manifest.json").read_text())
require(manifest["name"] == "ArtificerHoverKeybind", "Unexpected package name")
version = manifest["version_number"]
require(re.fullmatch(r"\d+\.\d+\.\d+", version), "Version must be major.minor.patch")
require(0 < len(manifest["description"]) <= 250, "Description must be 1–250 characters")
require(not manifest["website_url"] or manifest["website_url"].startswith("https://"), "Invalid project URL")
require(manifest["dependencies"] == [
    "bbepis-BepInExPack-5.4.2122", "RiskofThunder-HookGenPatcher-1.2.9", "Rune580-Risk_Of_Options-2.8.6"
], "Check the declared runtime dependency versions")
project_version = ET.parse(SOURCE / "ArtificerHoverKeybind.csproj").findtext("./PropertyGroup/Version")
plugin_version = re.search(r'PluginVersion = "([^"]+)"', (SOURCE / "Plugin.cs").read_text()).group(1)
require(version == project_version == plugin_version, "Manifest, plugin, and project versions must match")

dll = SOURCE / "bin/Release/netstandard2.1/ArtificerHoverKeybind.dll"
require(dll.is_file(), "Build the Release DLL first (see README)")
inputs = list(SOURCE.glob("*.cs")) + [SOURCE / "ArtificerHoverKeybind.csproj", SOURCE / "packages.lock.json"]
require(all(p.stat().st_mtime <= dll.stat().st_mtime for p in inputs), "Release DLL is stale; rebuild first")
png = (META / "icon.png").read_bytes()
require(png[:8] == b"\x89PNG\r\n\x1a\n" and png[12:16] == b"IHDR", "icon.png must be a PNG")
require(struct.unpack(">II", png[16:24]) == (256, 256), "icon.png must be 256 × 256")

files = {name: (META / name).read_bytes() for name in ["manifest.json", "README.md", "CHANGELOG.md", "icon.png"]}
files["LICENSE"] = (ROOT / "LICENSE").read_bytes()
files["BepInEx/plugins/ArtificerHoverKeybind/ArtificerHoverKeybind.dll"] = dll.read_bytes()
destination = ROOT / "dist" / f"ArtificerHoverKeybind-{version}.zip"
destination.parent.mkdir(exist_ok=True)
with zipfile.ZipFile(destination, "w", compression=zipfile.ZIP_DEFLATED) as archive:
    for name, content in sorted(files.items()):
        info = zipfile.ZipInfo(name, date_time=(2026, 1, 1, 0, 0, 0))
        info.compress_type = zipfile.ZIP_DEFLATED
        info.external_attr = 0o100644 << 16
        archive.writestr(info, content)

with zipfile.ZipFile(destination) as archive:
    require(archive.testzip() is None, "ZIP integrity check failed")
    require(set(archive.namelist()) == set(files), "Unexpected ZIP contents")
    require(all(archive.read(name) == content for name, content in files.items()), "ZIP content verification failed")

digest = hashlib.sha256(destination.read_bytes()).hexdigest()
destination.with_suffix(".zip.sha256").write_text(f"{digest}  {destination.name}\n")
print(f"Verified package: {destination}\nSHA-256: {digest}")
