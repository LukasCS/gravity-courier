"""Checks that Gravity Courier works, printing one line per check. Exit code 0 means every check passed.

    python tools/see_it_run.py

Needs the .NET 8 SDK, Node.js and Python 3 with Pillow. Does not need Unity: the Unity WebGL build
is reported as "not run yet" unless site/play/index.html exists.
"""
import functools
import http.server
import json
import os
import pathlib
import re
import struct
import subprocess
import sys
import tempfile
import threading
import urllib.request

# Windows: npm and npx are .cmd files that subprocess finds only by full path, and program
# output is UTF-8 while Python reads it as the Windows code page by default.
if sys.platform == "win32":
    import shutil as _shutil
    _subprocess_run = subprocess.run
    _subprocess_popen = subprocess.Popen

    def _win_args(cmd, kw):
        if isinstance(cmd, (list, tuple)) and cmd and not kw.get("shell"):
            found = _shutil.which(str(cmd[0]))
            if found:
                cmd = [found, *cmd[1:]]
        if kw.get("text") or kw.get("universal_newlines"):
            kw.setdefault("encoding", "utf-8")
            kw.setdefault("errors", "replace")
        return cmd, kw

    def _run(cmd, *args, **kw):
        cmd, kw = _win_args(cmd, kw)
        return _subprocess_run(cmd, *args, **kw)

    class _Popen(_subprocess_popen):
        def __init__(self, cmd, *args, **kw):
            cmd, kw = _win_args(cmd, kw)
            super().__init__(cmd, *args, **kw)

    subprocess.run = _run
    subprocess.Popen = _Popen


ROOT = pathlib.Path(__file__).resolve().parent.parent
ENV = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
results = []


def check(name):
    def wrap(fn):
        def run():
            try:
                detail = fn()
                results.append(True)
                print(f"PASS  {name}: {detail}")
            except Exception as e:  # noqa: BLE001 - every failure is reported the same way
                results.append(False)
                print(f"FAIL  {name}: {e}")
        return run
    return wrap


def sh(*cmd, timeout=900):
    p = subprocess.run(cmd, cwd=ROOT, env=ENV, capture_output=True, text=True, timeout=timeout)
    if p.returncode != 0:
        raise RuntimeError(f"{' '.join(cmd)} exited {p.returncode}\n{p.stdout[-1500:]}\n{p.stderr[-800:]}")
    return p.stdout


@check("rule tests (the Unity EditMode test files, run under .NET with NUnit)")
def tests():
    out = sh("dotnet", "test", "dotnet/Tests", "-c", "Release")
    m = re.search(r"Failed:\s+(\d+), Passed:\s+(\d+), Skipped:\s+(\d+), Total:\s+(\d+)", out)
    if not m or m.group(1) != "0":
        raise RuntimeError(out[-1500:])
    return f"{m.group(2)} passed, {m.group(1)} failed"


@check("route finder finishes all 6 levels and finds the same routes that are shipped")
def solver():
    with tempfile.TemporaryDirectory() as tmp:
        out = sh("dotnet", "run", "-c", "Release", "--project", "dotnet/Solver", "--", "unity/Assets/Resources/Levels", tmp)
        lines = [l for l in out.splitlines() if l.startswith("level")]
        if len(lines) != 6 or not all("finished True" in l and "deaths 0" in l for l in lines):
            raise RuntimeError(out)
        for f in sorted(pathlib.Path(tmp).glob("level*.txt")):
            shipped = (ROOT / "unity/Assets/Resources/Routes" / f.name).read_text()
            if f.read_text() != shipped:
                raise RuntimeError(f"{f.name} differs from the shipped route")
    return "; ".join(l.split(",")[0] for l in lines)


@check("recording on the web page matches a fresh run of the current rule code")
def recording():
    shipped = json.loads((ROOT / "site/data/recording.json").read_text())
    with tempfile.TemporaryDirectory() as tmp:
        fresh_path = pathlib.Path(tmp) / "rec.json"
        sh("dotnet", "run", "-c", "Release", "--project", "dotnet/Recorder", "--", "--out", str(fresh_path))
        fresh = json.loads(fresh_path.read_text())
    if fresh["core_source_sha256"] != shipped["core_source_sha256"]:
        raise RuntimeError("rule code changed since the recording was made; run dotnet/Recorder again")
    for a, b in zip(fresh["levels"], shipped["levels"]):
        if a["frames"] != b["frames"] or a["result"] != b["result"]:
            raise RuntimeError(f"{a['file']} frames differ")
    steps = sum(len(l["frames"]) for l in shipped["levels"])
    return f"{steps} saved steps identical, recorded {shipped['recorded_at']}"


@check("replay page script draws every saved step without errors")
def replay_js():
    return sh("node", "tools/check_replay.js").strip()


@check("web page loads from a plain static file server")
def http_check():
    class Quiet(http.server.SimpleHTTPRequestHandler):
        def log_message(self, *a):
            pass
    handler = functools.partial(Quiet, directory=str(ROOT / "site"))
    srv = http.server.ThreadingHTTPServer(("127.0.0.1", 0), handler)
    threading.Thread(target=srv.serve_forever, daemon=True).start()
    try:
        sizes = []
        for path in ("index.html", "replay.js", "style.css", "data/recording.json"):
            with urllib.request.urlopen(f"http://127.0.0.1:{srv.server_port}/{path}") as r:
                body = r.read()
            if len(body) != (ROOT / "site" / path).stat().st_size:
                raise RuntimeError(f"{path} size mismatch")
            sizes.append(f"{path} {len(body)} B")
        html = (ROOT / "site/index.html").read_text()
        if "recording of a real run" not in html:
            raise RuntimeError("page does not say it is a recording")
        return ", ".join(sizes)
    finally:
        srv.shutdown()


@check("Unity project files are complete and well formed")
def unity_files():
    u = ROOT / "unity"
    asmdefs = {p.name: json.loads(p.read_text()) for p in u.rglob("*.asmdef")}
    need = {"GravityCourier.Core.asmdef", "GravityCourier.Game.asmdef", "GravityCourier.Editor.asmdef",
            "GravityCourier.Tests.EditMode.asmdef", "GravityCourier.Tests.PlayMode.asmdef"}
    if set(asmdefs) != need:
        raise RuntimeError(f"assembly definitions: {sorted(asmdefs)}")
    if not asmdefs["GravityCourier.Core.asmdef"]["noEngineReferences"]:
        raise RuntimeError("Core must not reference UnityEngine")
    for cs in (u / "Assets/Scripts/Core").glob("*.cs"):
        if "UnityEngine" in cs.read_text():
            raise RuntimeError(f"{cs.name} uses UnityEngine")
    manifest = json.loads((u / "Packages/manifest.json").read_text())
    if "com.unity.test-framework" not in manifest["dependencies"]:
        raise RuntimeError("manifest lacks the test framework")
    for f in ("Assets/Editor/BuildWebGL.cs", "Assets/Scripts/Game/GameMain.cs", "Assets/Tests/PlayMode/PlayRouteTests.cs",
              "ProjectSettings/ProjectVersion.txt"):
        if not (u / f).exists():
            raise RuntimeError(f"missing {f}")
    levels = len(list((u / "Assets/Resources/Levels").glob("*.txt")))
    routes = len(list((u / "Assets/Resources/Routes").glob("*.txt")))
    version = (u / "ProjectSettings/ProjectVersion.txt").read_text().split(":")[1].strip()
    return f"5 assembly definitions, {levels} levels, {routes} routes, Unity {version} project"


@check("Unity WebGL build")
def unity_build():
    if (ROOT / "site/play/index.html").exists():
        return "site/play/index.html present"
    return "not run yet: needs a signed-in Unity editor (not a failure)"


@check("screenshots are 3 to 5 PNG files of 1280x800")
def shots():
    files = sorted((ROOT / "shots").glob("*.png"))
    if not 3 <= len(files) <= 5:
        raise RuntimeError(f"{len(files)} files")
    for f in files:
        head = f.read_bytes()[:24]
        w, h = struct.unpack(">II", head[16:24])
        if head[:8] != b"\x89PNG\r\n\x1a\n" or (w, h) != (1280, 800):
            raise RuntimeError(f"{f.name} is {w}x{h}")
    return f"{len(files)} files"


@check("commit authors and attribution")
def history():
    authors = set(sh("git", "log", "--format=%an <%ae>").split("\n")) - {""}
    if authors != {"LukasCS <212008074+LukasCS@users.noreply.github.com>"}:
        raise RuntimeError(f"authors: {authors}")
    bodies = sh("git", "log", "--format=%B").lower()
    for word in ("co-authored-by", "generated with", "anthropic"):
        if word in bodies:
            raise RuntimeError(f"commit message contains {word}")
    count = len(sh("git", "log", "--format=%h").split())
    return f"{count} commits, one author"


if __name__ == "__main__":
    for fn in (tests, solver, recording, replay_js, http_check, unity_files, unity_build, shots, history):
        fn()
    print(f"{sum(results)} of {len(results)} checks passed")
    sys.exit(0 if all(results) else 1)
