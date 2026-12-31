#!/usr/bin/env python3
"""Check the new view (Editor/Studio) without Unity.

    python3 tools/view-check.py --unity <Editor/Data> [style] [flows] [contrast]
    python3 tools/view-check.py --unity <Editor/Data> --shots <folder>

style      Studio.uss goes through the parser and the validator that Unity's importer uses.
flows      Whole workflows with mouse and keyboard on sample outfits. Uploads are simulated.
contrast   The contrast of every text, sign, border and focus ring that is drawn, in both skins.
--shots    Writes pictures of the view in its many states.

Without a name all three checks run. flows, contrast and --shots need Node.js with the "playwright"
package and its Chromium (npm install --global playwright, then npx playwright install chromium).

How it works: the real code of Editor/Core and Editor/Studio is compiled with a small stand-in for
the UI Toolkit classes it uses (Tests~/View). A browser does the layout and the drawing.

What it does not do: this is not Unity. Text comes out a little different, and nothing here says
that the window works in the editor. That still has to be looked at in Unity.
"""
import argparse
import glob
import importlib.util
import os
import re
import shutil
import subprocess
import sys
import tempfile

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
VIEW = os.path.join(REPO, "Tests~", "View")
SHEET = os.path.join(REPO, "Editor", "Studio", "Studio.uss")
CHECKS = ("style", "flows", "contrast")

SCALE_MODES = {"scale-and-crop": "cover", "scale-to-fit": "contain", "stretch-to-fill": "100% 100%"}
ACROSS = {"left": "left", "center": "center", "right": "right"}
DOWN = {"upper": "start", "middle": "center", "lower": "end"}


def load(name):
    sys.dont_write_bytecode = True
    spec = importlib.util.spec_from_file_location(name.replace("-", "_"), os.path.join(REPO, "tools", name + ".py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def css_declaration(name, value):
    """One line of a Unity style sheet as CSS. None if it means nothing to a browser or gets in the way."""
    if name == "-unity-font-style":
        return "font-weight: " + ("600" if "bold" in value else "400")   # the editor draws bold with Inter SemiBold
    if name == "-unity-text-align":
        down, across = value.split("-")
        return f"text-align: {ACROSS[across]}; --valign: {DOWN[down]}"
    if name == "-unity-background-scale-mode":
        return f"background-size: {SCALE_MODES[value]}; background-position: center; background-repeat: no-repeat"
    if name == "white-space":
        return "white-space: " + ("pre" if value == "nowrap" else "pre-wrap")
    if name.startswith(("-unity", "transition")):   # pictures and measurements show the end of every movement
        return None
    return f"{name}: {value}"


def css_selector(selector):
    selector = re.sub(r":(disabled|focus)", r"._\1", selector).replace(":enabled", ":not(._disabled)")
    return re.sub(r"(^|[\s>])([A-Z][A-Za-z]+)", r'\1[data-type="\2"]', selector.strip())   # element types


def css(uss):
    rules = []
    for selectors, body in re.findall(r"([^{}]+)\{([^{}]*)\}", re.sub(r"/\*.*?\*/", "", uss, flags=re.S)):
        lines = [css_declaration(*(part.strip() for part in line.split(":", 1))) for line in body.split(";") if ":" in line]
        rules.append("%s { %s }" % (", ".join(css_selector(s) for s in selectors.split(",")), "; ".join(l for l in lines if l)))
    return "\n".join(rules)


def read(path):
    with open(path, encoding="utf-8") as handle:
        return handle.read()


def main():
    sys.stdout.reconfigure(errors="replace")   # a Windows console does not know every character
    parser = argparse.ArgumentParser(description="Check the new view without Unity.")
    parser.add_argument("--unity", required=True)
    parser.add_argument("--dotnet")
    parser.add_argument("--shots", metavar="FOLDER")
    parser.add_argument("--only", help="flows and --shots: only those whose name contains this")
    parser.add_argument("checks", nargs="*", metavar="style | flows | contrast")
    args = parser.parse_args()
    unknown = set(args.checks) - set(CHECKS)
    if unknown:
        parser.error("There is no check named " + ", ".join(sorted(unknown)))
    checks = args.checks or ([] if args.shots else list(CHECKS))

    runner = load("run-tests")
    dotnet = runner.find_dotnet(args.unity, args.dotnet)
    out = tempfile.mkdtemp(prefix="outfit-view-")
    try:
        program = os.path.join(out, "view.dll")
        sources = [f for folder in (("Editor", "Core"), ("Editor", "Studio"), ("Tests~", "View"))
                   for f in sorted(glob.glob(os.path.join(REPO, *folder, "*.cs")))]
        ok, text = runner.compile_program(args.unity, dotnet, sources, program)
        if text.strip():
            print(text.strip())
        if not ok:
            sys.exit("The view does not compile.")
        with open(os.path.join(out, "view.html"), "w", encoding="utf-8") as handle:
            handle.write("<!doctype html><meta charset=utf-8><style>%s\n@layer studio {\n%s\n}</style><div id=window></div>"
                         % (read(os.path.join(VIEW, "unity.css")), css(read(SHEET))))

        # Playwright is found next to Node.js too, not only in a project folder.
        environment = dict(os.environ, OUTFIT_VIEW=out, OUTFIT_DOTNET=dotnet)
        node = shutil.which("node")
        if node and shutil.which("npm"):
            root = subprocess.run([shutil.which("npm"), "root", "--global"], capture_output=True, text=True).stdout.strip()
            environment["NODE_PATH"] = os.pathsep.join(p for p in (environment.get("NODE_PATH"), root) if p)
        elif set(checks) - {"style"} or args.shots:
            sys.exit("Node.js was not found.")

        def script(name, *more):
            return [node, os.path.join(VIEW, name + ".js"), *more]

        only = [args.only] if args.only else []
        commands = {"style": [dotnet, program, "--style", os.path.join(args.unity, "Managed"), SHEET],
                    "flows": node and script("flows", *only), "contrast": node and script("contrast")}
        running = [(name, subprocess.Popen(commands[name], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                                           encoding="utf-8", env=environment)) for name in checks]
        if args.shots:
            running.append(("shots", subprocess.Popen(script("shots", os.path.abspath(args.shots), *only), stdout=subprocess.PIPE,
                                                      stderr=subprocess.STDOUT, text=True, encoding="utf-8", env=environment)))
        failed = []
        for name, process in running:
            print(f"---- {name}\n{process.communicate()[0].rstrip()}")
            if process.returncode:
                failed.append(name)
        if failed:
            sys.exit("Failed: " + ", ".join(failed))
    finally:
        shutil.rmtree(out, ignore_errors=True)


if __name__ == "__main__":
    main()
