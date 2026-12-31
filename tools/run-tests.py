#!/usr/bin/env python3
"""Run the tests that need no Unity editor.

    python3 tools/run-tests.py --unity <Editor/Data> [name]

Compiles Editor/Core and Tests~/ with the C# compiler Unity ships and runs them with the .NET
runtime Unity ships. (Unity skips folders that end with "~", so the tests never get into a project.) A name runs only the tests that contain it. Exit code 0 means all passed.
"""
import argparse
import glob
import json
import os
import shutil
import subprocess
import sys
import tempfile

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def find_dotnet(unity, given):
    exe = "dotnet.exe" if os.name == "nt" else "dotnet"
    for candidate in (given, os.path.join(unity, "NetCoreRuntime", exe), shutil.which("dotnet")):
        if candidate and os.path.isfile(candidate):
            return os.path.realpath(candidate)
    sys.exit("No dotnet host found. Pass --dotnet <path>.")


def compile_program(unity, dotnet, sources, output, defines=()):
    """Compiles C# sources to a program for the given dotnet host. Returns the compiler's messages."""
    frameworks = sorted(glob.glob(os.path.join(os.path.dirname(dotnet), "shared", "Microsoft.NETCore.App", "*")))
    if not frameworks:
        sys.exit("The dotnet host has no Microsoft.NETCore.App runtime.")
    runtime = frameworks[-1]
    references = [f for f in glob.glob(os.path.join(runtime, "*.dll"))
                  if os.path.basename(f).startswith(("System.", "Microsoft.", "netstandard", "mscorlib"))
                  and ".Native" not in f and "Microsoft.DiaSymReader" not in f]
    os.makedirs(os.path.dirname(output), exist_ok=True)
    response = output + ".rsp"
    with open(response, "w", encoding="utf-8") as handle:
        handle.write("\n".join(
            ["-nologo", "-nostdlib+", "-nowarn:0649", "-target:exe", "-langversion:9.0", "-deterministic", "-debug-", "-utf8output",
             f'-out:"{output}"', f'-define:{";".join(("OUTFIT_TESTS",) + tuple(defines))}']
            + [f'-r:"{r}"' for r in references] + [f'"{s}"' for s in sources]))
    csc = os.path.join(unity, "DotNetSdkRoslyn", "csc.dll")
    result = subprocess.run([dotnet, csc, "-noconfig", f"@{response}"], capture_output=True, text=True,
                            encoding="utf-8", errors="replace", env=dict(os.environ, DOTNET_ROLL_FORWARD="Major"))
    version = os.path.basename(runtime)
    with open(os.path.splitext(output)[0] + ".runtimeconfig.json", "w", encoding="utf-8") as handle:
        json.dump({"runtimeOptions": {"tfm": "net" + ".".join(version.split(".")[:2]),
                                      "framework": {"name": "Microsoft.NETCore.App", "version": version},
                                      "configProperties": {"System.Globalization.Invariant": False}}}, handle)
    return result.returncode == 0, (result.stdout + result.stderr).replace(REPO + os.sep, "")


def main():
    sys.stdout.reconfigure(errors="replace")   # a Windows console does not know every character
    parser = argparse.ArgumentParser(description="Run the tests that need no Unity editor.")
    parser.add_argument("--unity", required=True)
    parser.add_argument("--dotnet")
    parser.add_argument("name", nargs="?")
    args = parser.parse_args()

    dotnet = find_dotnet(args.unity, args.dotnet)
    sources = sorted(glob.glob(os.path.join(REPO, "Editor", "Core", "*.cs"))) + sorted(glob.glob(os.path.join(REPO, "Tests~", "*.cs")))
    output = os.path.join(tempfile.mkdtemp(prefix="outfit-tests-"), "tests.dll")
    try:
        ok, text = compile_program(args.unity, dotnet, sources, output)
        if text.strip():
            print(text.strip())
        if not ok:
            sys.exit("The tests do not compile.")
        sys.exit(subprocess.run([dotnet, output] + ([args.name] if args.name else [])).returncode)
    finally:
        shutil.rmtree(os.path.dirname(output), ignore_errors=True)


if __name__ == "__main__":
    main()
