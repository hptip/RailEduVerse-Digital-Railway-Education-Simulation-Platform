"""Windows acceptance runner for AIM v4, using the project's own C# repository."""
import argparse
import csv
import hashlib
import json
import os
from pathlib import Path
import shutil
import sqlite3
import subprocess
import time
from contextlib import closing
from datetime import datetime, timezone

ROOT = Path(__file__).resolve().parents[2]
DOCS = ROOT / "Documentation/AIM_Architecture/Implementation"
PROTECTED = ("Assets", "AssetAlias", "AssetCounters", "ModelBinding", "GeometryMeasurements")
CASES = {
    "AIM-TECH": "MasterWorkbookProbe",
    "AIM-INSPECTION": "InspectionWorkbookProbe",
    "AIM-MAINTENANCE": "MaintenanceWorkbookProbe",
}

def ro(path):
    return sqlite3.connect(path.resolve().as_uri() + "?mode=ro", uri=True)

def verify(db):
    if db.execute("PRAGMA user_version").fetchone() != (4,):
        raise ValueError("Expected SQLite AIM v4")
    if db.execute("PRAGMA quick_check").fetchall() != [("ok",)] or db.execute("PRAGMA foreign_key_check").fetchone():
        raise AssertionError("SQLite integrity or foreign key check failed")
    return {
        table: digest_rows(db.execute(f'SELECT * FROM "{table}" ORDER BY 1,2'))
        for table in PROTECTED
    }

def digest_rows(rows):
    digest = hashlib.sha256()
    for row in rows:
        digest.update(json.dumps(row, ensure_ascii=False).encode("utf-8") + b"\n")
    return digest.hexdigest()

def command(args, log, env):
    with log.open("w", encoding="utf-8") as stream:
        result = subprocess.run([str(x) for x in args], cwd=ROOT, env=env,
                                stdout=stream, stderr=subprocess.STDOUT, timeout=120)
    if result.returncode:
        raise RuntimeError(f"Exit {result.returncode}. See {log.name}")

def prepare(editor, out):
    responses = sorted((ROOT / "Library/Bee/artifacts").glob("*E.dag/Assembly-CSharp.rsp"),
                       key=lambda p: p.stat().st_mtime, reverse=True)
    if not responses:
        raise FileNotFoundError("Unity Editor compilation artifacts are missing")
    response = responses[0]
    options = response.read_text(encoding="utf-8-sig").splitlines()
    options = [line for line in options if not line.startswith(("-out:", "-refout:", "-target:"))]
    runtime = editor / "Data/NetCoreRuntime"
    compiler = editor / "Data/DotNetSdkRoslyn/csc.dll"
    runtime_version = max((runtime / "shared/Microsoft.NETCore.App").iterdir(), key=lambda p: tuple(map(int,p.name.split(".")))).name
    native = next((ROOT / "Library/PackageCache").glob("com.gilzoide.sqlite-net@*/Plugins/lib/windows/x86_64/gilzoide-sqlite-net.dll"))
    for dependency in (
        ROOT / "Library/ScriptAssemblies/Gilzoide.SqliteNet.dll",
        ROOT / "Assets/Packages/ExcelDataReader.3.9.0/lib/netstandard2.1/ExcelDataReader.dll",
        editor / "Data/Managed/UnityEngine/UnityEngine.CoreModule.dll",
        native,
    ):
        shutil.copy2(dependency, out / dependency.name)
    return response, options, runtime / "dotnet.exe", compiler, runtime_version

def run_case(out, case, name, options, runtime, compiler, framework, source, protected):
    case_dir = out / case
    case_dir.mkdir()
    clone = case_dir / "candidate.sqlite"
    with closing(ro(source)) as original, closing(sqlite3.connect(clone)) as candidate:
        original.backup(candidate)
    binary = out / (name + ".dll")
    config = out / (name + ".runtimeconfig.json")
    config.write_text(json.dumps({"runtimeOptions":{"framework":{"name":"Microsoft.NETCore.App","version":framework}}}), encoding="utf-8")
    response = out / (name + ".rsp")
    probe = DOCS / "Logs" / (name + ".cs")
    response.write_text("\n".join(options + ["-target:exe", f'-out:"{binary}"', f'"{probe}"']), encoding="utf-8")
    env = os.environ.copy()
    env["PATH"] = str(out) + os.pathsep + env.get("PATH","")
    command([runtime, compiler, "@" + str(response)], case_dir / "compile.log", env)
    command([runtime, binary, clone, case_dir], case_dir / "test.log", env)
    with closing(ro(clone)) as after:
        if verify(after) != protected:
            raise AssertionError("Protected tables changed")
    # On success only, remove the exact disposable database this run created.
    clone.unlink()

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--editor", type=Path, default=Path("F:/6000.3.0f1/Editor"),
                        help="Unity Editor installation directory")
    parser.add_argument("--seed", type=Path, default=ROOT / "Temp/AIM2_Master_A_Revision1.sqlite",
                        help="Candidate SQLite v4 fixture, opened read-only")
    parser.add_argument("--out", type=Path, default=ROOT / "Temp/AIM_Acceptance")
    options = parser.parse_args()
    parent = options.out.resolve()
    if ROOT not in parent.parents:
        parser.error("The test output directory must be inside the project")
    run = parent / datetime.now(timezone.utc).strftime("%Y%m%d-%H%M%S-%f")
    run.mkdir(parents=True)
    cases = []
    def record(test, result, detail, elapsed=0):
        cases.append({
            "ID":test,"Result":result,"Scope":"Windows native C# / SQLite clone",
            "Seconds":round(elapsed,3),"Detail":detail
        })
        print(result, test, detail, flush=True)
    try:
        with closing(ro(options.seed)) as db:
            protected = verify(db)
        record("AIM-INTEGRITY","PASS","SQLite v4, quick_check, FK and protected-table baseline")
        response, compopts, runtime, compiler, framework = prepare(options.editor.resolve(),run)
        for case,name in CASES.items():
            start=time.perf_counter()
            try:
                run_case(run,case,name,compopts,runtime,compiler,framework,options.seed,protected)
                record(case,"PASS",f"{case}/test.log; protected tables match",time.perf_counter()-start)
            except (OSError, ValueError, RuntimeError, AssertionError, subprocess.TimeoutExpired) as ex:
                record(case,"FAIL",str(ex),time.perf_counter()-start)
        with closing(ro(options.seed)) as db:
            if verify(db)!=protected:
                raise AssertionError("Read-only source changed during the run")
        record("AIM-SOURCE","PASS","Read-only source still matches")
    except (OSError, ValueError, AssertionError, sqlite3.Error, StopIteration) as ex:
        record("AIM-SETUP","FAIL",str(ex))
    for test,scope in (("AIM-EDITOR-POINTER","Unity Editor"),("AIM-WINDOWS-PLAYER","Windows Player"),
                       ("AIM-WEB","WebGL"),("AIM-QUEST","Quest")):
        cases.append({"ID":test,"Result":"NOT_RUN","Scope":scope,"Seconds":0,
                      "Detail":"Separate platform/GUI run required"})
    (run / "results.json").write_text(json.dumps(cases,indent=2),encoding="utf-8")
    with (run / "TEST_RESULTS.csv").open("w",encoding="utf-8-sig",newline="") as stream:
        csv_writer=csv.DictWriter(stream,fieldnames=list(cases[0]))
        csv_writer.writeheader()
        csv_writer.writerows(cases)
    print("Evidence:",run)
    return int(any(case["Result"]=="FAIL" for case in cases))

if __name__ == "__main__":
    raise SystemExit(main())
