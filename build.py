#!/usr/bin/env python3
"""Build and test Custom Start Presets against an installed KSP 1.12.x."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parent
ASSEMBLIES = (
    "Assembly-CSharp", "Assembly-CSharp-firstpass", "UnityEngine", "UnityEngine.CoreModule",
    "UnityEngine.UI", "UnityEngine.UIModule", "UnityEngine.TextRenderingModule",
    "UnityEngine.InputLegacyModule", "UnityEngine.AnimationModule", "UnityEngine.IMGUIModule",
)


def build(game, install=False):
    candidates = (game / "KSP_x64_Data/Managed", game / "KSP_Data/Managed",
                  game / "KSP.app/Contents/Resources/Data/Managed")
    managed = next((candidate for candidate in candidates if (candidate / "Assembly-CSharp.dll").is_file()), None)
    if managed is None:
        raise SystemExit("KSP Assembly-CSharp.dll not found.")
    compiler, mono = shutil.which("mcs"), shutil.which("mono")
    if not compiler or not mono:
        raise SystemExit("Install Mono (mcs, mono and the .NET Framework 4.8 reference assemblies).")
    flags = [compiler, "-sdk:4.8", "-langversion:7.2", "-warnaserror", "-optimize+"]
    refs = [f"-r:{managed / (name + '.dll')}" for name in ASSEMBLIES]
    xml_refs = ["-r:System.Xml"]
    with tempfile.TemporaryDirectory(prefix="custom-start-presets-") as scratch:
        scratch = Path(scratch)
        core = [ROOT / "src/ParameterTree.cs", ROOT / "src/PresetStore.cs"]
        core_tests = scratch / "StoreTests.exe"
        subprocess.run([*flags, *xml_refs, f"-out:{core_tests}", *core, ROOT / "tests/StoreTests.cs"], check=True)
        subprocess.run([mono, core_tests], check=True)

        plugin = scratch / "CustomStartPresets.dll"
        subprocess.run([*flags, *refs, *xml_refs, "-target:library", f"-out:{plugin}",
                        *sorted((ROOT / "src").glob("*.cs"))], check=True)

        # Expose only game API dependencies, never Unity's runtime-specific mscorlib.
        for name in ASSEMBLIES:
            if name != "Assembly-CSharp":
                (scratch / (name + ".dll")).symlink_to(managed / (name + ".dll"))
        shutil.copy2(managed / "Mono.Cecil.dll", scratch / "Mono.Cecil.dll")
        prepare = scratch / "PrepareKsp.exe"
        subprocess.run([*flags, f"-r:{scratch / 'Mono.Cecil.dll'}", f"-out:{prepare}", ROOT / "tests/PrepareKsp.cs"], check=True)
        env = dict(os.environ, MONO_PATH=str(scratch))
        subprocess.run([mono, prepare, managed / "Assembly-CSharp.dll", scratch / "Assembly-CSharp.dll"], check=True, env=env)
        dependency_tests = scratch / "DependencyTests.exe"
        subprocess.run([*flags, f"-r:{scratch / 'Mono.Cecil.dll'}", f"-out:{dependency_tests}",
                        ROOT / "tests/DependencyTests.cs"], check=True)
        subprocess.run([mono, dependency_tests, plugin, managed], check=True, env=env)
        api_tests = scratch / "ApiTests.exe"
        subprocess.run([*flags, *refs, *xml_refs, f"-out:{api_tests}", *core, ROOT / "src/ParameterCodec.cs",
                        ROOT / "tests/ApiTests.cs"], check=True)
        subprocess.run([mono, api_tests], check=True, env=env)

        output = ROOT / "dist/GameData/CustomStartPresets"
        plugins = output / "Plugins"; plugins.mkdir(parents=True, exist_ok=True)
        shutil.copy2(plugin, plugins / plugin.name)
        shutil.copy2(ROOT / "GameData/CustomStartPresets/CustomStartPresets.version", output)
        shutil.copy2(ROOT / "README.md", output / "README.md")
        shutil.copy2(ROOT / "LICENSE", output / "LICENSE")
        metadata = json.loads((output / "CustomStartPresets.version").read_text())
        version = ".".join(str(metadata["VERSION"][part]) for part in ("MAJOR", "MINOR", "PATCH"))
        subprocess.run([sys.executable, ROOT / "scripts/package.py"], check=True)
        if install:
            destination = game / "GameData/CustomStartPresets"
            # Only copy package files; never replace PluginData or user presets.
            shutil.copytree(output, destination, dirs_exist_ok=True)
            print(f"Installed: {destination}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--ksp-root", type=Path, required=True)
    parser.add_argument("--install", action="store_true")
    args = parser.parse_args()
    build(args.ksp_root.resolve(), args.install)
