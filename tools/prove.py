"""Re-measures every number in README.md and writes them to tools/prove_out.json.

    python tools/prove.py
"""
import json
import os
import pathlib
import platform
import re
import subprocess
import tempfile
import time
import sys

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


def sh(*cmd):
    return subprocess.run(cmd, cwd=ROOT, env=ENV, capture_output=True, text=True, check=True).stdout


def main():
    out = {"measured_at": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())}
    out["versions"] = {
        "dotnet_sdk": sh("dotnet", "--version").strip(),
        "node": sh("node", "--version").strip(),
        "python": platform.python_version(),
    }

    sh("dotnet", "build", "dotnet/Tests", "-c", "Release")
    t0 = time.time()
    test_out = sh("dotnet", "test", "dotnet/Tests", "-c", "Release", "--no-build")
    m = re.search(r"Failed:\s+(\d+), Passed:\s+(\d+), Skipped:\s+(\d+), Total:\s+(\d+), Duration: ([^-]+?) -", test_out)
    out["tests"] = {"passed": int(m.group(2)), "failed": int(m.group(1)), "total": int(m.group(4)),
                    "nunit_duration": m.group(5).strip(), "wall_seconds_with_startup": round(time.time() - t0, 1)}

    sh("dotnet", "build", "dotnet/Solver", "-c", "Release")
    with tempfile.TemporaryDirectory() as tmp:
        solver_out = sh("dotnet", "run", "-c", "Release", "--no-build", "--project", "dotnet/Solver", "--",
                        "unity/Assets/Resources/Levels", tmp)
    levels = []
    pat = re.compile(r"(level\d+): ([\d.]+) s \(par (\d+)\), (\d+) flips, deaths (\d+), finished (\w+), (\d+) states, (\d+) ms")
    for line in solver_out.splitlines():
        mm = pat.match(line)
        if mm:
            levels.append({"level": mm.group(1), "route_seconds": float(mm.group(2)), "par": int(mm.group(3)),
                           "flips": int(mm.group(4)), "deaths": int(mm.group(5)), "finished": mm.group(6) == "True",
                           "states_searched": int(mm.group(7)), "search_ms": int(mm.group(8))})
    rec = json.loads((ROOT / "site/data/recording.json").read_text())
    for lv, r in zip(levels, rec["levels"]):
        lv["name"] = r["name"]
        lv["score"] = r["result"]["score"]
        lv["stars"] = r["result"]["stars"]
    out["solver"] = levels
    out["solver_totals"] = {"levels_finished": sum(l["finished"] for l in levels), "levels": len(levels),
                            "states_searched": sum(l["states_searched"] for l in levels),
                            "search_ms": sum(l["search_ms"] for l in levels)}
    out["recording"] = {"bytes": (ROOT / "site/data/recording.json").stat().st_size,
                        "steps": sum(len(l["frames"]) for l in rec["levels"]), "recorded_at": rec["recorded_at"]}
    out["replay_check"] = sh("node", "tools/check_replay.js").strip()
    out["source_lines"] = {
        "core_cs": sum(len(p.read_text().splitlines()) for p in (ROOT / "unity/Assets/Scripts/Core").glob("*.cs")),
        "game_cs": sum(len(p.read_text().splitlines()) for p in (ROOT / "unity/Assets/Scripts/Game").glob("*.cs")),
        "test_cs": sum(len(p.read_text().splitlines()) for p in (ROOT / "unity/Assets/Tests").rglob("*.cs")),
    }
    (ROOT / "tools/prove_out.json").write_text(json.dumps(out, indent=2) + "\n")

    print(f"tests: {out['tests']['passed']} passed, {out['tests']['failed']} failed (NUnit {out['tests']['nunit_duration']})")
    print("level   name            route    par  flips  states   search")
    for l in levels:
        print(f"{l['level']} {l['name']:<15} {l['route_seconds']:>5.2f} s  {l['par']:>3}  {l['flips']:>5}  {l['states_searched']:>7}  {l['search_ms']:>4} ms")
    t = out["solver_totals"]
    print(f"solver: {t['levels_finished']} of {t['levels']} levels finished, {t['states_searched']} states, {t['search_ms']} ms")
    print(f"recording: {out['recording']['steps']} steps, {out['recording']['bytes']} bytes")
    print(out["replay_check"])
    print("wrote tools/prove_out.json")


if __name__ == "__main__":
    main()
