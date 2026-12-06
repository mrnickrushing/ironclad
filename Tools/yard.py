#!/usr/bin/env python3
"""Ironclad's workbench: checks and pictures from the command line, against the running Unity Editor (the local-only
com.unity.pipeline tool, `unity`) or plain .NET.

    Tools/yard.py core [dotnet test args]        rules tests (Assets/Scripts/Core) without Unity, on a .NET 8+ SDK
    Tools/yard.py compile                        refresh assets, recompile in the open Editor, list compile errors
    Tools/yard.py tests [seconds]                EditMode tests in the open Editor (or in batch mode if none is open)
    Tools/yard.py look <out.png> [warm] [C#]     play, wait `warm` seconds, run the C# snippet, grab 1800x830
    Tools/yard.py storeshot <iphone|ipad> <out>  App Store-size picture of the game in Play mode
    Tools/yard.py ship [--local]                 export the iOS Xcode project and upload it as the GitHub release
                                                 `ios-latest` (with ios-export.json: commit and sha256) for the EAS
                                                 build, which refuses an export of any other commit

Exit status is 0 only when the step succeeded.
"""
import html
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
import uuid

ROOT = os.path.realpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
LOOK = (1800, 830)                                   # iPhone landscape shape, small enough for the Game view
STORE = {"iphone": (1434, 660), "ipad": (1376, 1032)}  # half of 2868x1320 (6.9") and 2752x2064 (13"); drawn at 2x
RESULTS = os.path.expanduser("~/.config/unity3d/Rushing Technologies/Ironclad/TestResults.xml")


def editor(*args, quiet=True):
    """One `unity command` against this project; returns its stdout."""
    run = subprocess.run(["unity", "command", "--project-path", ROOT, *args], capture_output=True, text=True)
    if run.returncode and not quiet:
        sys.stderr.write(run.stderr)
    return run.stdout


def cs(snippet):
    """Evaluates C# in the Editor and returns the value it gave (parsed from JSON when possible)."""
    out = editor("script", "eval", "--result-only", snippet).strip()
    try:
        value = json.JSONDecoder().raw_decode(out)[0]
        return value.get("result", value) if isinstance(value, dict) else value
    except ValueError:
        return out


def first_json(text):
    return json.JSONDecoder().raw_decode(text[text.index("{"):] if "{" in text else text)[0]


def wait(seconds):
    time.sleep(max(0.0, seconds))


def ready():
    subprocess.run(["unity", "status", "--until-ready", "--project-path", ROOT], capture_output=True)


# ---------------------------------------------------------------------------------------------- core


def dotnet8():
    def modern(exe):
        try:
            sdks = subprocess.run([exe, "--list-sdks"], capture_output=True, text=True).stdout
        except OSError:
            return False
        return any(int(line.split(".")[0]) >= 8 for line in sdks.splitlines() if line[:1].isdigit())

    for exe in (os.environ.get("DOTNET"), os.path.expanduser("~/.dotnet8/dotnet"), os.path.expanduser("~/.dotnet/dotnet"), shutil.which("dotnet")):
        if exe and os.access(exe, os.X_OK) and modern(exe):
            return exe
    return None


def core(args):
    exe = dotnet8()
    if not exe:
        print("The rules tests need a .NET 8 SDK (net8.0). A per-user install, no sudo:\n"
              "  curl -fsSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh && "
              "bash /tmp/dotnet-install.sh --channel 8.0 --install-dir ~/.dotnet8")
        return 1
    env = dict(os.environ, DOTNET_ROOT=os.path.dirname(os.path.realpath(exe)), DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    print("dotnet:", exe)
    return subprocess.run([exe, "test", os.path.join(ROOT, "Tools", "RulesCheck"), *args], env=env).returncode


# ---------------------------------------------------------------------------------------------- compile


def compile_(_args):
    editor("editor.playmode", "stop")
    cs("UnityEditor.AssetDatabase.Refresh(); return 0;")
    out = subprocess.run(["unity", "recompile", "--project-path", ROOT, "--format", "json"], capture_output=True, text=True).stdout
    try:
        report = first_json(out)["data"]
    except (ValueError, KeyError):
        print("no answer from the Editor:", out[:400])
        return 1
    print("compile:", report["status"], report["summary"])
    for e in report["errors"]:
        print("  %s:%s  %s" % (e.get("file"), e.get("line"), e.get("message")))
    return 1 if report["errors"] else 0


# ---------------------------------------------------------------------------------------------- tests


def editor_has_project():
    out = subprocess.run(["unity", "status", "--json", "--project-path", ROOT], capture_output=True, text=True).stdout
    try:
        listed = first_json(out)["data"]["instances"]
    except (ValueError, KeyError, TypeError):
        listed = []
    return any(os.path.realpath(i.get("projectPath") or "") == ROOT for i in listed)


def editor_process_running():
    return subprocess.run(["pgrep", "-f", "-projectpath %s( |$)" % ROOT], capture_output=True).returncode == 0


def tally(report_path):
    text = open(report_path, encoding="utf-8").read()
    head = re.search(r"<test-run[^>]*>", text).group(0)
    field = lambda name: re.search(name + r'="([^"]*)"', head).group(1)
    print("tests: %s passed, %s failed, %s skipped, %s in all" % (field("passed"), field("failed"), field("skipped"), field("total")))
    for case in re.finditer(r'<test-case[^>]*fullname="([^"]*)"[^>]*result="Failed"[^>]*>(.*?)</test-case>', text, re.S):
        print("  FAILED", case.group(1))
        why = re.search(r"<message>\s*(?:<!\[CDATA\[)?(.*?)(?:\]\]>)?\s*</message>", case.group(2), re.S)
        if why:
            print("    " + html.unescape(why.group(1)).strip().splitlines()[0][:300])
    return 0 if field("result") == "Passed" and int(field("total")) > 0 else 1


def tests(args):
    limit = args[0] if args else "600"
    present = editor_has_project()
    # Just after a recompile the Editor drops off `unity status` for a while yet still holds the project lock.
    for _ in range(60):
        if present or not editor_process_running():
            break
        wait(2)
        present = editor_has_project()
    if not present:
        print("no Editor has the project open: batch mode")
        scratch = tempfile.mkdtemp()
        report = os.path.join(scratch, "editmode.xml")
        try:
            with open(os.path.join(scratch, "log.txt"), "w") as log:
                subprocess.run(["timeout", limit, "unity", "test", ROOT, "--mode", "EditMode", "--output", report, "--non-interactive"], stdout=log, stderr=log)
            if not (os.path.exists(report) and os.path.getsize(report)):
                print("the tests did not run; end of the log:")
                print("".join(open(os.path.join(scratch, "log.txt")).readlines()[-20:]))
                return 1
            return tally(report)
        finally:
            shutil.rmtree(scratch, ignore_errors=True)
    ready()
    cs("UnityEditor.EditorApplication.isPlaying = false; return 0;")
    busy = "return UnityEditor.EditorApplication.isPlaying || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isUpdating;"
    for _ in range(120):
        if cs(busy) is False:
            break
        wait(1)
    else:
        print("the Editor stayed busy (Play mode or compiling) for two minutes")
        return 1
    before = os.path.getmtime(RESULTS) if os.path.exists(RESULTS) else 0
    editor("test", "run", "editor", "--timeout", limit, "--result-only")
    if not os.path.exists(RESULTS) or os.path.getmtime(RESULTS) == before:
        print("the tests did not run (no fresh %s); see the Editor log" % RESULTS)
        return 1
    return tally(RESULTS)


# ---------------------------------------------------------------------------------------------- pictures


def game_size(w, h, label):
    cs('UnityEditor.PlayModeWindow.SetCustomRenderingResolution(%d, %d, "%s"); return 0;' % (w, h, label))


def look(args):
    if not args:
        print(__doc__)
        return 2
    out = os.path.abspath(args[0])
    warm = float(args[1]) if len(args) > 1 else 6
    snippet = args[2] if len(args) > 2 else ""
    ready()
    editor("editor", "set_auto_tick", "--enabled", "true")
    cs('UnityEditor.EditorPrefs.SetInt("ScriptCompilationDuringPlay", 2); return 0;')   # never reload scripts mid-play
    cs("UnityEditor.EditorSettings.asyncShaderCompilation = false; return 0;")          # no placeholder shading
    editor("console", "clear")
    editor("editor.playmode", "set_run_in_background")
    cs('var gv = UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView")); gv.maximized = true; return 0;')
    game_size(*LOOK, "look")
    if cs("return UnityEngine.Application.isPlaying;") is not True:
        editor("editor.playmode", "start")
    wait(warm)
    game_size(*LOOK, "look")                                                             # Play mode can reset it
    if snippet:
        if "error" in str(cs(snippet)).lower():
            print("note: the snippet reported an error")
        wait(2)
    os.makedirs(os.path.dirname(out), exist_ok=True)
    editor("capture", "game_view", "--width", str(LOOK[0]), "--height", str(LOOK[1]), "--output-path", out)
    try:
        log = first_json(editor("console", "get", "--result-only"))
        counts = log.get("groundTruth", {})
        print("console: %s errors, %s warnings" % (counts.get("consoleErrors"), counts.get("consoleWarnings")))
        for entry in log.get("entries", []):
            if entry.get("level") in ("error", "exception", "assert", "warn"):
                print("  %s %s" % (entry.get("level"), str(entry.get("message", ""))[:300]))
    except ValueError:
        pass
    print("saved", out)
    return 0 if os.path.exists(out) else 1


def storeshot(args):
    if len(args) != 2 or args[0] not in STORE:
        print("Tools/yard.py storeshot <iphone|ipad> <out.png>")
        return 2
    w, h = STORE[args[0]]
    out = os.path.abspath(args[1])
    game_size(w, h, "store")
    wait(1.5)                                     # let the HUD lay itself out at the new size
    if os.path.exists(out):
        os.remove(out)
    cs('UnityEngine.ScreenCapture.CaptureScreenshot("%s", 2); return 0;' % out)
    for _ in range(20):
        if os.path.exists(out) and os.path.getsize(out):
            break
        wait(0.5)
    else:
        print("no picture was written")
        return 1
    print("saved %s (%dx%d)" % (out, w * 2, h * 2))
    return 0


# ---------------------------------------------------------------------------------------------- ship


TEAM = "PH4AKDQ4Q7"
RELEASE = "ios-latest"


def editor_log():
    """The log of the Editor that has this project open (its stdout), else Unity's shared Editor.log."""
    out = subprocess.run(["unity", "status"], capture_output=True, text=True).stdout
    for row in out.splitlines():
        cols = row.split()
        if len(cols) >= 5 and os.path.realpath(cols[2]) == ROOT and os.access("/proc/%s/fd/1" % cols[4], os.R_OK):
            return "/proc/%s/fd/1" % cols[4]
    return os.path.expanduser("~/.config/unity3d/Editor.log")


def last_build_line(log, run=None):
    """The last "[Ironclad] iOS build" report in the log; with `run`, only this export's own report."""
    try:
        with open(log, errors="ignore") as f:
            lines = [l.strip() for l in f if "[Ironclad] iOS build" in l and (run is None or "(run %s)" % run in l)]
    except OSError:
        return ""
    return lines[-1] if lines else ""


def git(*a):
    return subprocess.run(["git", "-C", ROOT] + list(a), capture_output=True, text=True).stdout.strip()


def sha256(path):
    import hashlib
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def ship(args):
    # The export must be exactly a commit: nothing uncommitted in what Unity builds (the local-only Pipeline line in
    # Packages/manifest.json is an Editor tool and not part of the player).
    dirty = [l for l in git("status", "--porcelain", "--", "Assets", "ProjectSettings", "Packages").splitlines()
             if not l.endswith("Packages/manifest.json") and not l.endswith("Packages/packages-lock.json")]
    if dirty:
        print("UNCOMMITTED CHANGES: commit or stash them first, so the export is a known commit:\n" + "\n".join(dirty))
        return 1
    commit = git("rev-parse", "HEAD")
    print("exporting commit " + commit)
    log = editor_log()
    editor("editor.playmode", "stop")
    ready()
    # The Xcode finishing steps (entitlements, frameworks) compile only for iOS: switch first, then recompile.
    editor("script", "eval", "--timeout", "600", "--code",
           "if (UnityEditor.EditorUserBuildSettings.activeBuildTarget != UnityEditor.BuildTarget.iOS) "
           "UnityEditor.EditorUserBuildSettings.SwitchActiveBuildTarget(UnityEditor.BuildTargetGroup.iOS, UnityEditor.BuildTarget.iOS); return 0;")
    wait(5)
    ready()
    subprocess.run(["unity", "recompile", "--project-path", ROOT], capture_output=True)
    ready()
    out = os.path.join(ROOT, "ios")
    plist = os.path.join(out, "Info.plist")
    # A fresh folder and this export's own id: nothing from an earlier export (its files or its report) can pass for it.
    if os.path.exists(out):
        shutil.rmtree(out)
    run = uuid.uuid4().hex
    started = time.time()
    editor("script", "eval", "--timeout", "3000", "--code",
           'UnityEditor.PlayerSettings.iOS.appleDeveloperTeamID = "%s"; Ironclad.EditorTools.Shipyard.ExportXcode("%s"); return 0;' % (TEAM, run))
    for _ in range(360):                      # the build carries on after the eval returns: wait for its report
        if last_build_line(log, run):
            break
        wait(5)
    result = last_build_line(log, run)
    print(result or "NO REPORT for this export (run %s) in %s" % (run, log))
    if "Succeeded" not in result:
        return 1
    marker = os.path.join(out, "BUILD_RUN")
    if not os.path.exists(marker) or open(marker).read().strip() != run:
        print("EXPORT NOT FRESH: ios/BUILD_RUN is not this export's id")
        return 1
    if not os.path.exists(plist) or os.path.getmtime(plist) < started:
        print("EXPORT NOT FRESH: ios/Info.plist was not written by this export")
        return 1
    info = open(plist, errors="ignore").read()
    rights_path = os.path.join(ROOT, "ios", "Ironclad.entitlements")
    rights = open(rights_path, errors="ignore").read() if os.path.exists(rights_path) else ""
    if "GADApplicationIdentifier" not in info:
        print("EXPORT INCOMPLETE: Info.plist has no AdMob app id")
        return 1
    if "ubiquity-kvstore-identifier" not in rights or "applesignin" not in rights:
        print("EXPORT INCOMPLETE: the entitlements lack iCloud or Sign in with Apple")
        return 1
    # The build rewrites these settings; the project's own copies are the ones to keep.
    subprocess.run(["git", "-C", ROOT, "checkout", "-q", "Assets/Settings", "ProjectSettings/ProjectSettings.asset", "ProjectSettings/TimeManager.asset"], capture_output=True)
    for leftover in os.listdir(os.path.join(ROOT, "Assets", "Resources")):
        if leftover.startswith("PerformanceTestRun"):
            path = os.path.join(ROOT, "Assets", "Resources", leftover)
            shutil.rmtree(path) if os.path.isdir(path) else os.remove(path)
    if git("rev-parse", "HEAD") != commit:
        print("THE COMMIT CHANGED during the export (now %s): export again" % git("rev-parse", "HEAD"))
        return 1
    version = re.search(r"<key>CFBundleShortVersionString</key>\s*<string>([^<]*)</string>", info)
    stamp = {"commit": commit, "run": run, "version": version.group(1) if version else "", "exported": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())}
    with open(os.path.join(ROOT, "ios", "EXPORT.json"), "w") as f:
        json.dump(stamp, f, indent=1)
    if "--local" in args:
        return 0
    folder = os.path.join(os.environ.get("TMPDIR", "/tmp"), "ironclad-export")
    os.makedirs(folder, exist_ok=True)
    bundle = os.path.join(folder, "ios-xcode.zip")      # Codemagic downloads it by this name
    if os.path.exists(bundle):
        os.remove(bundle)
    subprocess.run(["zip", "-qry", bundle, "ios", "-x", "ios/*_DoNotShip/*"], cwd=ROOT, check=True)
    print("zip: %.0f MB" % (os.path.getsize(bundle) / 1e6))
    # The EAS build checks the zip against this, and the commit against the one it was started from.
    stamp["sha256"] = sha256(bundle)
    card = os.path.join(folder, "ios-export.json")
    with open(card, "w") as f:
        json.dump(stamp, f, indent=1)
    if subprocess.run(["gh", "release", "view", RELEASE], cwd=ROOT, capture_output=True).returncode:
        subprocess.run(["gh", "release", "create", RELEASE, "--prerelease", "--title", "iOS Xcode export",
                        "--notes", "The exported Xcode project Codemagic builds (Tools/yard.py ship)."], cwd=ROOT, check=True)
    subprocess.run(["gh", "release", "upload", RELEASE, bundle, card, "--clobber"], cwd=ROOT, check=True)
    print("uploaded commit %s (version %s, sha256 %s)" % (commit, stamp["version"], stamp["sha256"]))
    print("build it from this same commit: eas build -p ios --profile production (the build refuses any other)")
    return 0


JOBS = {"ship": ship, "core": core, "compile": compile_, "tests": tests, "look": look, "storeshot": storeshot}

if __name__ == "__main__":
    if len(sys.argv) < 2 or sys.argv[1] not in JOBS:
        print(__doc__)
        sys.exit(2)
    sys.exit(JOBS[sys.argv[1]](sys.argv[2:]))
