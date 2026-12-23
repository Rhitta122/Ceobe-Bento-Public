"""Rebuild a Windows player from this source tree. Never reads saves or downloads artwork."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import stat
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parent
PROJECT = ROOT / "Desktop"


def require(value, message):
    if not value:
        raise ValueError(message)


def file_at(base, key):
    require(key and all(p and p == p.strip() and not p.endswith(".") and
                        not re.search(r'[\\:*?"<>|\x00-\x1f]', p)
                        for p in key.split("/")), "Invalid file name")
    file = base / key
    require(file.is_file() and file.resolve() == file and file.is_relative_to(base), key)
    require(not getattr(file.lstat(), "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT, key)
    return file


def checksum(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def verify_assets(base, data, retained):
    expected = data["files"]
    require(data["delivery"] == "bundled" and len(expected) == data["count"] > 0, "Asset catalog")
    required = {key: row["sha256"] for key, row in expected.items() if key.endswith(".png")}
    require(required and retained == required, "The release must include the complete catalog of images")
    actual = {p.relative_to(base).as_posix() for folder in ("data", "vision")
              for p in (base / folder).rglob("*") if p.is_file()
              and p.suffix.lower() not in (".cs", ".py")}
    require(actual == set(expected), "Missing or additional asset: " + str(sorted(actual ^ set(expected))[:2]))
    for name, rec in expected.items():
        require(checksum(file_at(base, name)) == rec["sha256"], name)


def copy_pinned(base, out, files):
    for key, wanted in files.items():
        source = file_at(base, key)
        dest = out / key
        dest.parent.mkdir(exist_ok=True, parents=True)
        require(dest.resolve() == dest and dest.is_relative_to(out), key)
        with source.open("rb") as r, dest.open("xb") as w:
            shutil.copyfileobj(r, w)
        require(checksum(dest) == wanted, key)


def build(out, packages, runtime):
    require(os.name == "nt", "Windows x64 required")
    require(not out.exists() and out.parent.is_dir() and not out.is_relative_to(PROJECT), "Choose a new output folder")
    require(packages.is_dir(), "Supply a local NuGet package directory")
    assets = json.loads((ROOT/"Bento.Resources.json").read_text("utf8"))
    shipping = json.loads((ROOT/"BuildInputs.json").read_text("utf8"))
    retained = shipping.get("firstRunIncluded", {})
    verify_assets(PROJECT, assets, retained)
    for item in ("AssetStartup.cs", "AssetWindow.cs", "AssetUpgrade.cs", "FirstAssets.cs", "FirstAssetOrigins.cs", "FirstAssetSource.cs"):
        file_at(PROJECT, item)
    pin = checksum(ROOT / "Bento.Resources.json")
    require(pin in file_at(PROJECT, "FirstAssetSource.cs").read_text("utf-8-sig"), "Wrong image plan")
    require("Tide.FirstAssets.v1.json" in file_at(PROJECT, "Tide.csproj").read_text("utf-8-sig"), "Upgrade plan not embedded")
    require(checksum(PROJECT/"tide.ico") == assets["embeddedIcon"]["sha256"], "tide.ico")
    require(all(n.startswith(("runtime/", "dotnet/")) for n in shipping["runtime"]), "Runtime paths")
    require(all("/" not in n for n in shipping["ship"]), "Extra files")
    if runtime:
        require(runtime.is_dir() and not out.is_relative_to(runtime), "Choose a separate output folder")
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1",
               DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1", NUGET_PACKAGES=str(packages))
    with tempfile.TemporaryDirectory(prefix="b", dir=out.parent) as temp:
        # Leave room for the longest WindowsDesktop locale assembly on legacy MAX_PATH systems.
        target = Path(temp).resolve() / "p"
        cmd = ["dotnet", "build", "Tide.csproj", "-c", "Release", "--nologo", "-warnaserror",
               "-v:q", "-p:UseSharedCompilation=false",
               "-p:RestoreSources="+str(packages), "-o", str(target)]
        subprocess.run(cmd, cwd=PROJECT, env=env, check=True, timeout=360)
        verify_assets(target, assets, retained)
        for name in ("Tide.exe", "Tide.dll", "Tide.Tab.exe", "小刻的肉鸽便当.exe"):
            file_at(target, name)
        for name, wanted in shipping["visionScripts"].items():
            require(checksum(file_at(target, name)) == wanted, name)
        copy_pinned(ROOT, target, shipping["ship"])
        if runtime:
            copy_pinned(runtime, target, shipping["runtime"])
        files = {p.relative_to(target).as_posix(): checksum(p) for p in target.rglob("*") if p.is_file()}
        require("SHA256SUMS.txt" not in files, "Unexpected existing digest table")
        table = "".join(h+"  "+name+"\n" for name, h in sorted(files.items()))
        (target/"SHA256SUMS.txt").write_bytes(table.encode("utf8"))
        target.rename(out)
    print("Built", out, "|", len(assets["files"]), "shipped resources | bundled images |",
          "portable" if runtime else "application build only (runtime not supplied)")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--packages", type=Path, default=Path.home()/".nuget"/"packages")
    parser.add_argument("--runtime-from", type=Path)
    options = parser.parse_args()
    build(options.out.resolve(), options.packages.resolve(),
          options.runtime_from.resolve() if options.runtime_from else None)
