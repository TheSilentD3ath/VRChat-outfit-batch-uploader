#!/usr/bin/env python3
"""Compile the plugin against the real Unity and VRChat SDK assemblies, without opening Unity.

    python3 tools/compile-check.py --unity <Editor/Data> --project <UnityProject>
    python3 tools/compile-check.py --unity <Editor/Data> --packages <dir> [<dir> ...]

--unity     The "Data" folder of the Unity 2022.3 editor, for example
            C:/Program Files/Unity/Hub/Editor/2022.3.22f1/Editor/Data
--project   A Unity project that has the VRChat SDK. Its Packages/ and
            Library/PackageCache/ folders are read. Nothing in the project is written.
--packages  Folders that hold unpacked packages instead (each package has a package.json).
--dotnet    The dotnet host that runs the compiler. Default: the one Unity ships, then PATH.
--out       Where compiled assemblies are cached. Default: a folder in the system temp folder.

What it does: it follows Unity's own rules (assembly definitions, version defines, plugin import
settings) to compile the SDK packages from source, then compiles Editor/ of this repository against
them with the C# compiler Unity ships and the same language version. Errors and warnings are printed
as Unity would print them. Exit code 0 means no errors.

What it does not do: it starts no editor, runs none of the code, imports no assets and contacts no
network. Passing it says "Unity will compile this", not "this works".
"""
import argparse
import concurrent.futures as futures
import hashlib
import json
import os
import re
import shutil
import struct
import subprocess
import sys
import tempfile

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
NOWARN = "0169,0649,0282,1701,1702"

# Reference assemblies Unity hands to editor assemblies with the default ".NET Framework" profile.
SYSTEM_REFS = [
    "mscorlib", "System", "System.Core", "System.Runtime.Serialization", "System.Xml", "System.Xml.Linq",
    "System.Numerics", "System.Numerics.Vectors", "System.Net.Http", "System.IO.Compression",
    "System.IO.Compression.FileSystem", "Microsoft.CSharp", "System.Data", "System.Data.DataSetExtensions",
    "System.Drawing", "System.Transactions", "System.Configuration", "System.Web", "System.ComponentModel.Composition",
]


def version_tuple(text):
    m = re.match(r"\s*(\d+)(?:\.(\d+))?(?:\.(\d+))?", text or "")
    return tuple(int(x or 0) for x in m.groups()) if m else (0, 0, 0)


def in_range(version, expression):
    """Unity's version define ranges: "", "1.2.3" (>=), "[1.2,2.0)", "(,1.0]" ..."""
    expression = (expression or "").strip()
    if not expression:
        return True
    v = version_tuple(version)
    if expression[0] not in "[(":
        return v >= version_tuple(expression)
    low, _, high = expression[1:-1].partition(",")
    if not _:
        return v == version_tuple(low)
    if low.strip():
        lo = version_tuple(low)
        if v < lo or (expression[0] == "(" and v == lo):
            return False
    if high.strip():
        hi = version_tuple(high)
        if v > hi or (expression[-1] == ")" and v == hi):
            return False
    return True


def load_json(path):
    with open(path, encoding="utf-8-sig") as handle:
        text = handle.read()
    # Assembly definitions in the wild carry trailing commas now and then.
    return json.loads(re.sub(r",(\s*[}\]])", r"\1", text))


def is_managed(path):
    """True when a .dll carries a CLR header, that is, when it can be referenced from C#."""
    try:
        with open(path, "rb") as handle:
            data = handle.read(1024)
        if data[:2] != b"MZ":
            return False
        pe = struct.unpack_from("<I", data, 0x3C)[0]
        magic = struct.unpack_from("<H", data, pe + 24)[0]
        directories = pe + 24 + (112 if magic == 0x20B else 96)
        return struct.unpack_from("<I", data, directories + 14 * 8)[0] != 0
    except (OSError, struct.error):
        return False


def plugin_settings(dll):
    """(usable in the editor, auto referenced) from the plugin's .meta file."""
    try:
        with open(dll + ".meta", encoding="utf-8", errors="replace") as handle:
            meta = handle.read()
    except OSError:
        return True, True
    auto = not re.search(r"isExplicitlyReferenced:\s*1", meta)
    any_block = re.search(r"Any:\s*\n\s*second:\s*\n\s*enabled:\s*(\d)", meta)
    editor_block = re.search(r"Editor:\s*Editor\s*\n\s*second:\s*\n\s*enabled:\s*(\d)", meta)
    excluded = re.search(r"Exclude Editor:\s*1", meta)
    if any_block and any_block.group(1) == "1":
        return not excluded, auto
    if editor_block:
        return editor_block.group(1) == "1", auto
    return any_block is None, auto


class Assembly:
    def __init__(self, path, data, package):
        self.path, self.dir, self.package = path, os.path.dirname(path), package
        self.name = data["name"]
        self.refs = data.get("references") or []
        self.include = data.get("includePlatforms") or []
        self.exclude = data.get("excludePlatforms") or []
        self.unsafe = bool(data.get("allowUnsafeCode"))
        self.override = bool(data.get("overrideReferences"))
        self.precompiled = data.get("precompiledReferences") or []
        self.auto = data.get("autoReferenced", True)
        self.constraints = data.get("defineConstraints") or []
        self.version_defines = data.get("versionDefines") or []
        self.no_engine = bool(data.get("noEngineReferences"))
        self.tests = "TestAssemblies" in (data.get("optionalUnityReferences") or [])
        self.sources, self.defines, self.deps, self.output, self.failed = [], [], [], None, False

    def for_editor(self):
        if self.include:
            return "Editor" in self.include
        return "Editor" not in self.exclude


class Checker:
    def __init__(self, args):
        self.unity = os.path.abspath(args.unity)
        self.out = os.path.abspath(args.out or os.path.join(tempfile.gettempdir(), "outfit-compile-check"))
        self.csc = os.path.join(self.unity, "DotNetSdkRoslyn", "csc.dll")
        if not os.path.isfile(self.csc):
            sys.exit(f"No C# compiler at {self.csc} — is --unity the editor's Data folder?")
        self.dotnet = self.find_dotnet(args.dotnet)
        self.packages, self.assemblies, self.guids, self.dlls = {}, {}, {}, []
        os.makedirs(self.out, exist_ok=True)

    def find_dotnet(self, given):
        exe = "dotnet.exe" if os.name == "nt" else "dotnet"
        for candidate in (given, os.path.join(self.unity, "NetCoreRuntime", exe), shutil.which("dotnet")):
            if candidate and os.path.isfile(candidate):
                return candidate
        sys.exit("No dotnet host found. Pass --dotnet <path>.")

    # ---- packages ----------------------------------------------------------------------------
    def add_package(self, root):
        manifest = os.path.join(root, "package.json")
        if not os.path.isfile(manifest):
            return
        info = load_json(manifest)
        name = info.get("name")
        if not name or name in self.packages:
            return
        self.packages[name] = info.get("version", "0.0.0")
        for folder, dirs, names in os.walk(root):
            dirs[:] = [d for d in dirs if not d.endswith("~") and not d.startswith(".")]
            for item in names:
                path = os.path.join(folder, item)
                if item.endswith(".asmdef"):
                    data = load_json(path)
                    assembly = Assembly(path, data, name)
                    self.assemblies.setdefault(assembly.name, assembly)
                    self.remember_guid(path, assembly.name)
                elif item.endswith(".dll") and is_managed(path):
                    usable, auto = plugin_settings(path)
                    # The SDK keeps a few NUnit tests in its editor assembly and relies on Unity
                    # handing NUnit to editor code although the plugin is marked "explicit".
                    if usable:
                        self.dlls.append((item, path, auto or item == "nunit.framework.dll"))

    def remember_guid(self, path, name):
        try:
            with open(path + ".meta", encoding="utf-8", errors="replace") as handle:
                match = re.search(r"^guid:\s*([0-9a-f]{32})", handle.read(), re.M)
            if match:
                self.guids[match.group(1)] = name
        except OSError:
            pass

    def collect(self, args):
        roots = []
        if args.project:
            for base in ("Packages", os.path.join("Library", "PackageCache")):
                folder = os.path.join(args.project, base)
                if os.path.isdir(folder):
                    roots += [os.path.join(folder, d) for d in sorted(os.listdir(folder))]
        for folder in args.packages or []:
            if os.path.isfile(os.path.join(folder, "package.json")):
                roots.append(folder)
            else:
                roots += [os.path.join(folder, d) for d in sorted(os.listdir(folder))]
        builtin = os.path.join(self.unity, "Resources", "PackageManager", "BuiltInPackages")
        roots.append(os.path.join(builtin, "com.unity.ugui"))
        for root in roots:
            if os.path.isdir(root):
                self.add_package(root)
        if "com.vrchat.avatars" not in self.packages or "com.vrchat.base" not in self.packages:
            sys.exit("The VRChat SDK packages (com.vrchat.base, com.vrchat.avatars) were not found.")

    def assign_sources(self):
        by_dir = {a.dir: a for a in self.assemblies.values()}
        seen = set()
        for assembly in self.assemblies.values():
            for folder, dirs, names in os.walk(assembly.dir):
                dirs[:] = [d for d in dirs if not d.endswith("~") and not d.startswith(".")]
                if folder != assembly.dir and folder in by_dir:
                    dirs[:] = []          # belongs to the nested assembly definition
                    continue
                for item in names:
                    path = os.path.join(folder, item)
                    if item.endswith(".cs") and path not in seen:
                        seen.add(path)
                        assembly.sources.append(path)

    # ---- defines -----------------------------------------------------------------------------
    def base_defines(self):
        out = ["UNITY_2022_3_22", "UNITY_2022_3", "UNITY_2022"]
        out += [f"UNITY_5_{m}_OR_NEWER" for m in range(3, 7)]
        for year, last in ((2017, 4), (2018, 4), (2019, 4), (2020, 3), (2021, 3), (2022, 3)):
            out += [f"UNITY_{year}_{m}_OR_NEWER" for m in range(1, last + 1)]
        out += ["UNITY_EDITOR", "UNITY_EDITOR_64", "UNITY_EDITOR_WIN", "UNITY_64", "UNITY_STANDALONE",
                "UNITY_STANDALONE_WIN", "PLATFORM_STANDALONE", "PLATFORM_STANDALONE_WIN", "ENABLE_MONO",
                "ENABLE_AUDIO", "ENABLE_PHYSICS", "ENABLE_TERRAIN", "ENABLE_UNITYWEBREQUEST", "ENABLE_VR",
                "ENABLE_LEGACY_INPUT_MANAGER", "TEXTCORE_1_0_OR_NEWER", "NET_4_6", "NET_UNITY_4_8",
                "CSHARP_7_OR_LATER", "CSHARP_7_3_OR_NEWER", "TRACE", "DEBUG", "UNITY_ASSERTIONS",
                "VRC_SDK_VRCSDK3"]
        return out

    def resolve(self):
        base = self.base_defines()
        for assembly in self.assemblies.values():
            assembly.defines = list(base)
            for entry in assembly.version_defines:
                package = entry.get("name", "")
                version = "2022.3.22" if package == "Unity" else self.packages.get(package)
                if version and in_range(version, entry.get("expression")):
                    assembly.defines.append(entry.get("define", ""))
            known = set(assembly.defines)
            assembly.active = assembly.for_editor() and not assembly.tests and bool(assembly.sources) and all(
                any((c[1:] not in known) if c.startswith("!") else (c in known)
                    for c in (part.strip() for part in constraint.split("||")))
                for constraint in assembly.constraints)
        for assembly in self.assemblies.values():
            for ref in assembly.refs:
                name = self.guids.get(ref[5:]) if ref.startswith("GUID:") else ref
                target = self.assemblies.get(name)
                if target is not None and target.active and target not in assembly.deps:
                    assembly.deps.append(target)
            # Unity hands its UI package to every other assembly without being asked.
            if assembly.package != "com.unity.ugui" and not assembly.no_engine:
                for name in ("UnityEngine.UI", "UnityEditor.UI"):
                    target = self.assemblies.get(name)
                    if target is not None and target.active and target not in assembly.deps:
                        assembly.deps.append(target)

    # ---- compiling ---------------------------------------------------------------------------
    def engine_refs(self):
        folder = os.path.join(self.unity, "Managed", "UnityEngine")
        refs = [os.path.join(folder, n) for n in sorted(os.listdir(folder))
                if n.endswith(".dll") and n.startswith(("UnityEngine", "UnityEditor"))]
        refs.append(os.path.join(self.unity, "Managed", "UnityEditor.Graphs.dll"))
        return refs

    def system_refs(self):
        folder = os.path.join(self.unity, "UnityReferenceAssemblies", "unity-4.8-api")
        refs = [os.path.join(folder, n + ".dll") for n in SYSTEM_REFS]
        facades = os.path.join(folder, "Facades")
        refs += [os.path.join(facades, n) for n in sorted(os.listdir(facades)) if n.endswith(".dll")]
        return [r for r in refs if os.path.isfile(r)]

    def dll_refs(self, assembly):
        chosen, names = [], set()
        for name, path, auto in self.dlls:
            wanted = (name in assembly.precompiled) if assembly and assembly.override else auto
            if wanted and name not in names:
                names.add(name)
                chosen.append(path)
        return chosen

    def run_csc(self, name, sources, refs, defines, unsafe, show):
        lines = ["-nologo", "-nostdlib+", "-target:library", "-langversion:9.0", "-deterministic",
                 "-debug-", "-optimize-", "-utf8output", f"-nowarn:{NOWARN}", f'-define:{";".join(d for d in defines if d)}']
        if unsafe:
            lines.append("-unsafe+")
        lines += [f'-r:"{r}"' for r in refs]
        lines += [f'"{s}"' for s in sources]
        digest = hashlib.sha256("\n".join(lines).encode("utf-8"))
        for path in list(sources) + [r for r in refs if r.startswith(self.out)]:
            with open(path, "rb") as handle:
                digest.update(hashlib.sha256(handle.read()).digest())
        output = os.path.join(self.out, digest.hexdigest()[:16], name + ".dll")
        log = output + ".log"
        if not os.path.isfile(output) or not os.path.isfile(log):
            os.makedirs(os.path.dirname(output), exist_ok=True)
            response = output + ".rsp"
            with open(response, "w", encoding="utf-8") as handle:
                handle.write("\n".join(lines + [f'-out:"{output}"']))
            result = subprocess.run([self.dotnet, self.csc, "-noconfig", f"@{response}"], capture_output=True, text=True,
                                    encoding="utf-8", errors="replace", env=dict(os.environ, DOTNET_ROLL_FORWARD="Major"))
            text = (result.stdout or "") + (result.stderr or "")
            if result.returncode != 0:
                if os.path.isfile(output):
                    os.remove(output)
                return None, text
            with open(log, "w", encoding="utf-8") as handle:
                handle.write(text)
        with open(log, encoding="utf-8") as handle:
            return output, handle.read()

    def compile_packages(self, needed):
        order, state = [], {}

        def visit(assembly):
            if state.get(assembly.name):
                return
            state[assembly.name] = True
            for dep in assembly.deps:
                visit(dep)
            order.append(assembly)

        for assembly in needed:
            visit(assembly)
        engine, system = self.engine_refs(), self.system_refs()
        pending, failures = list(order), []
        with futures.ThreadPoolExecutor(max_workers=max(1, min(4, os.cpu_count() or 1))) as pool:
            running = {}
            while pending or running:
                for assembly in [a for a in pending if all(d.output or d.failed for d in a.deps)]:
                    pending.remove(assembly)
                    if any(d.failed for d in assembly.deps):
                        assembly.failed = True      # only the first cause is worth reporting
                        continue
                    refs = [d.output for d in self.closure(assembly) if d.output]
                    refs += self.dll_refs(assembly) + ([] if assembly.no_engine else engine) + system
                    running[pool.submit(self.run_csc, assembly.name, sorted(assembly.sources), refs,
                                        assembly.defines, assembly.unsafe, False)] = assembly
                if not running:
                    continue
                done, _ = futures.wait(running, return_when=futures.FIRST_COMPLETED)
                for job in done:
                    assembly = running.pop(job)
                    assembly.output, text = job.result()
                    if assembly.output is None:
                        assembly.failed = True
                        failures.append((assembly, text))
        return order, failures

    def closure(self, assembly):
        """Unity passes only the direct references; the compiler wants the indirect ones as well."""
        found, stack = [], list(assembly.deps)
        while stack:
            dep = stack.pop(0)
            if dep not in found:
                found.append(dep)
                stack += dep.deps
        return found


def print_diagnostics(text, root):
    errors = warnings = 0
    for line in dict.fromkeys(text.splitlines()):
        if ": error " in line or line.startswith("error "):
            errors += 1
        elif ": warning " in line or line.startswith("warning "):
            warnings += 1
        else:
            continue
        print("  " + line.replace(root + os.sep, ""))
    return errors, warnings


def main():
    sys.stdout.reconfigure(errors="replace")   # a Windows console does not know every character
    parser = argparse.ArgumentParser(description="Compile the plugin against Unity and the VRChat SDK.")
    parser.add_argument("--unity", required=True)
    parser.add_argument("--project")
    parser.add_argument("--packages", nargs="*")
    parser.add_argument("--dotnet")
    parser.add_argument("--out")
    parser.add_argument("--source", default=os.path.join(REPO, "Editor"))
    args = parser.parse_args()
    if not args.project and not args.packages:
        parser.error("give --project or --packages")

    checker = Checker(args)
    checker.collect(args)
    checker.assign_sources()
    checker.resolve()

    own = [os.path.join(f, n) for f, _, names in os.walk(args.source) for n in sorted(names) if n.endswith(".cs")]
    definition = next((os.path.join(args.source, n) for n in os.listdir(args.source) if n.endswith(".asmdef")), None)
    if definition:
        plugin = Assembly(definition, load_json(definition), "plugin")
        plugin.defines = checker.base_defines()
        for entry in plugin.version_defines:
            version = checker.packages.get(entry.get("name", ""))
            if version and in_range(version, entry.get("expression")):
                plugin.defines.append(entry.get("define", ""))
        plugin.deps = [checker.assemblies[r] for r in plugin.refs
                       if r in checker.assemblies and checker.assemblies[r].active]
        name, defines, needed = plugin.name, plugin.defines, plugin.deps
    else:
        plugin = None
        name, defines = "Assembly-CSharp-Editor", checker.base_defines()
        needed = [a for a in checker.assemblies.values() if a.active and a.auto
                  and a.package in ("com.vrchat.base", "com.vrchat.avatars")
                  and not a.name.startswith(("UniTask.", "DOTween", "VRC.ExampleCentral"))]

    print(f"VRChat SDK {checker.packages['com.vrchat.avatars']}, compiling "
          f"{len(needed)} SDK assemblies and what they need ...", flush=True)
    order, failures = checker.compile_packages(needed)
    for assembly, text in failures:
        print(f"SDK assembly {assembly.name} did not compile here:")
        print_diagnostics(text, assembly.dir)
    if failures:
        sys.exit("The SDK packages have to compile before the plugin can be checked.")

    refs = [a.output for a in (order if plugin is None else checker.closure(plugin))]
    refs += checker.dll_refs(plugin) + checker.engine_refs() + checker.system_refs()
    output, text = checker.run_csc(name, sorted(own), refs, defines, False, True)
    errors, warnings = print_diagnostics(text, REPO)
    print(f"{name}: {len(own)} files, {errors} error(s), {warnings} warning(s)")
    print("Result: " + ("compiles" if output else "DOES NOT COMPILE"))
    sys.exit(0 if output else 1)


if __name__ == "__main__":
    main()
