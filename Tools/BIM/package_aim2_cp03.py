"""Validate and package the separate v3 database and CP03 evidence."""
import csv
import datetime as dt
import json
import re
from pathlib import Path

from audit_aim2_registry import REPORT, ROOT, sha256
from build_aim2_v3 import V2, V3
from package_aim2_cp02 import archive
from report_aim2_v3 import OUT, csv_rows, emit


def read(name):
    return (OUT/name).read_text(encoding="utf-8-sig")


def main():
    before=re.findall(r"(test_RV\d\d_\w+) \([^\n]+\) \.\.\. FAIL",read("RV_BEFORE.txt"))
    after=re.findall(r"(test_RV\d\d_\w+) \([^\n]+\) \.\.\. ok",read("RV_AFTER.txt"))
    assert before==after and len(after)==4
    csv_rows("CP03_REGRESSION_TESTS.csv",(dict(Case=name.split("_")[1],Test=name,Before="FAIL",After="PASS",
             Evidence="RV_BEFORE.txt | RV_AFTER.txt") for name in after))
    business=re.findall(r"(test_\w+) \([^\n]+\) \.\.\. ok",read("TEST_RUN.txt"))
    assert len(business)==20 and sum(name.startswith("test_S") for name in business)==16
    rows=[dict(Case=name,Result="PASS",Evidence="TEST_RUN.txt") for name in business]
    csv_rows("BUSINESS_WORKFLOW_TESTS.csv",rows)
    with (OUT/"UNITY_PLAY.tsv").open(encoding="utf-8-sig",newline="") as f:
        play=list(csv.DictReader(f,delimiter="\t"))
    assert len(play)==6 and all(r["UI"]=="True" and int(r["Highlight"])>0 for r in play)
    actual=json.loads(read("UNITY_REOPEN.json"))["result"]
    expected=json.loads(read("PYTHON_CONTRACT_EXPECTED.json"))
    contract=json.loads(read("UNITY_CONTRACT.json"))["result"]
    assert (actual["work"],actual["measurement"],actual["cde"],actual["fk"])==(
            expected["WorkState"],expected["Measurement"],expected["CDESate"],0)
    assert contract["cdeInvalidDateBlocked"] and contract["staleBlocked"]
    rows.extend(dict(Case=c,Result=s,Evidence=e) for c,s,e in (
        ("RV01–RV04","PASS","CP03_REGRESSION_TESTS.csv"),
        ("Unity D01–D06 resolve, highlight, render","PASS","UNITY_PLAY.tsv"),
        ("SQLite reopen, Unity/Python workflow CDE","PASS","UNITY_CONTRACT.json; UNITY_REOPEN.json"),
        ("Lookup route and both station assets without detail load","PASS","UNITY_SCOPE_LOOKUP.json"),
        ("Unity player full GUI and geometry regression","NOT TESTED","UNITY_TEST_REPORT.md"),
        ("PC / WebGL / IndexedDB / Quest","NOT TESTED","WEB_TEST_REPORT.md"),
        ("XLSX v3 inside Unity","NOT TESTED","EXCEL_TEST_REPORT.md"),
    ))
    csv_rows("TEST_RESULTS.csv",rows)
    manifest=json.loads(read("BUSINESS_DB_MANIFEST.json"))
    assert manifest["sha256"]==sha256(V3) and manifest["v2Sha256"]==sha256(V2)
    manifest["generatedUtc"]=dt.datetime.fromtimestamp(V3.stat().st_mtime,dt.timezone.utc).isoformat()
    emit("BUSINESS_DB_MANIFEST.json",manifest)
    progress=dict(task="RailEduVerse AIM 2.0",checkpoint=3,cutover=False,
                  assets=49208,database=V3.name,registry=manifest["registry"],
                  CP03A="PASS_TESTED_REGRESSIONS",CP03B="PARTIAL",CP03C="PARTIAL",CP03D="PASS_TESTED_COVERAGE",
                  CP03E="PASS_EDITOR_PLAY_MODE",CP03F="PARTIAL",CP03G="PARTIAL_OFFLINE_EXCEL_AND_UNITY_CDE",
                  CP03H="PARTIAL_NO_PLAYER_BUILDS",report="CP03/RELEASE_READINESS.md")
    emit("PROGRESS.json",progress)
    (REPORT/"PROGRESS.json").write_text(json.dumps(progress,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    report_members={f"CP03/{p.name}":p for p in sorted(OUT.iterdir()) if p.is_file() and p.name!="EVIDENCE_MANIFEST.json"}
    tools="""aim2_schema.sql aim2_business_v2.sql aim2_business_v3.sql aim2_technical_v2.json
 aim2_technical_v3.tsv aim2_fields_cp01.csv aim2_scenario_v2.json aim2_workflow.py build_aim2_v3.py
 build_aim2_business.py build_aim2_shadow.py validate_aim2_business.py audit_aim2_registry.py report_aim2_business.py
 report_aim2_v3.py test_aim2_business.py test_aim2_regressions.py test_aim2_v3.py aim2_excel_v3.py
 package_aim2_cp02.py package_aim2_cp03.py build_unified_seed.py unified_profile_catalog.py
 vietnamese_asset_names.py stage_aim2_cp03.py""".split()
    source_members={f"Tools/BIM/{name}":ROOT/"Tools/BIM"/name for name in tools}
    life="Assets/ProjectLopHoc/Scripts/Lifecycle"
    unity=[f"{life}/Unified/{p}" for p in ("Aim2CandidateRepository.cs","Aim2CandidateRepository.Operations.cs",
        "RailwayBimDashboard.Aim2.cs","RailwayBimController.Unified.cs")]
    unity.extend([f"{life}/RailwayBimController.cs",f"{life}/RailwayBimDashboard.cs","Assets/Editor/Aim2V3PreviewMenu.cs"])
    for name in unity:
        source_members[name]=ROOT/name
        candidate=ROOT/(name+".meta")
        if candidate.exists():
            source_members[name+".meta"]=candidate
    everything={**report_members,**source_members}
    emit("EVIDENCE_MANIFEST.json",{k:sha256(file) for k,file in everything.items()})
    everything["CP03/EVIDENCE_MANIFEST.json"]=OUT/"EVIDENCE_MANIFEST.json"
    archive(REPORT.with_name("AIM2_Checkpoint03_Integration_Evidence.zip"),everything)
    archive(REPORT.with_name("AIM2_BusinessShadow_v3.zip"),{
        V3.name:V3,"BUSINESS_DB_MANIFEST.json":OUT/"BUSINESS_DB_MANIFEST.json",
        "README.md":OUT/"CANDIDATE_README.md","SCENARIO_CONFIG.json":OUT/"SCENARIO_CONFIG.json",
        **{k:v for k,v in source_members.items() if k.startswith("Tools/BIM/")},
    })
    print(json.dumps(dict(entries=len(everything),db=manifest["bytes"],businessTests=len(business),
                         regressionTests=len(after),unityCases=len(play))))


if __name__=="__main__":
    main()
