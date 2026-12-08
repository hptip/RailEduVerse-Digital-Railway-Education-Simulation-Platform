"""Package the verified CP02 database separately from review evidence."""
import csv
import hashlib
import json
import re
import zipfile
from collections import Counter
from pathlib import Path

from audit_aim2_registry import REPORT, ROOT, sha256
from report_aim2_business import FULL, PILOT, csv_rows, emit


def archive(path, members):
    with zipfile.ZipFile(path,"w",compression=zipfile.ZIP_DEFLATED,compresslevel=5) as z:
        for name,file in members.items():
            z.write(file,name)
    with zipfile.ZipFile(path) as z:
        assert z.testzip() is None and set(z.namelist())==set(members)
        for name,file in members.items():
            with z.open(name) as stream:
                assert hashlib.file_digest(stream,"sha256").hexdigest()==sha256(file)


def main():
    log=REPORT/"CP02_TEST_RUN.txt"
    tests=re.findall(r"test_(S\d\d)_(\w+) \([^\n]+\) \.\.\. ok",log.read_text(encoding="utf-8-sig"))
    assert [number for number,_ in tests]==[f"S{i:02d}" for i in range(1,17)]
    with (REPORT/"CP02_PlayResult.tsv").open(encoding="utf-8-sig",newline="") as stream:
        live=list(csv.DictReader(stream,delimiter="\t"))
    assert len(live)==6 and {x["AssetId"].split("-")[1] for x in live}=={f"D{i:02d}" for i in range(1,7)}
    assert all(x["ProfileMatches"]=="True" and int(x["HighlightedRenderers"])>0 for x in live)
    result=json.loads((REPORT/"CP02_UnityRayPersistence.json").read_text(encoding="utf-8-sig"))["result"]
    assert all(result[key] is True for key in ("profileMatches","persistedMeasurement","completed"))
    manifest=json.loads((REPORT/"BUSINESS_DB_MANIFEST.json").read_text(encoding="utf-8"))
    assert manifest["sha256"]==sha256(FULL)
    counts=json.loads((REPORT/"DATABASE_TABLE_COUNTS.json").read_text(encoding="utf-8"))
    assert counts["full"]["AssetTypeAssignments"]==manifest["fullAssets"]==49208
    assert counts["pilot"]["AssetTypeAssignments"]==manifest["pilotAssets"]==341
    rows=[dict(Case=case,Scope="Pilot v2",Test=title,Status="PASS",Evidence=log.name) for case,title in tests]
    csv_rows("BUSINESS_WORKFLOW_TESTS.csv",rows)
    rows += [dict(Case=case,Scope=scope,Test=title,Status=status,Evidence=evidence) for case,scope,title,status,evidence in (
        ("CP02-A","Unity","Mở integrity FK ghi và reopen v1 độc lập","PASS","CP02_IdentityUnityProbe.json"),
        ("CP02-F","Toàn registry","14 kiểm định nghiệp vụ và đối chiếu v1","PASS","DATA_VALIDATION_RESULTS.csv"),
        ("CP02-H1","Unity Play Mode","Định vị highlight và đối chiếu profile D01–D06","PASS","CP02_PlayResult.tsv"),
        ("CP02-H2","Unity Play Mode","Đọc lại phép đo ray và công việc Completed","PASS","CP02_UnityRayPersistence.json"),
        ("CP02-H3","Unity Editor","Thao tác cửa sổ ứng viên bằng chuột","NOT TESTED","INTEGRATION_REPORT.md"),
        ("PLATFORM","WebGL / Quest","VFS IndexedDB benchmark và chạy Quest","NOT TESTED","RELEASE_READINESS.md"),
        ("EXCEL","Ứng dụng","Excel roundtrip AIM2 schema v2","NOT TESTED","RELEASE_READINESS.md"),
    )]
    csv_rows("TEST_RESULTS.csv",rows)
    (REPORT/"TEST_RUN.txt").write_bytes(log.read_bytes())
    for name,scope,source in (("PILOT_DATA_REPORT.md","Pilot đại diện 57 lớp, hai ga và D00–D06","pilot"),
                              ("FULL_DATA_REPORT.md","Toàn bộ phạm vi registry đã xác minh","full")):
        headers=["AssetTypeAssignments","AssetTypes","PropertyDefinitions","TypeProperties","PropertyValues",
                 "InformationRequirements","MaterialBatches","InstallationRecords","AcceptanceRecords","Inspections",
                 "Measurements","Defects","WorkOrders","MaintenanceResults","Documents","ContainerRevisions",
                 "Approvals","CostRecords","LifecycleEvents"]
        totals="\n".join(f"| {h} | {counts[source][h]:,} |" for h in headers)
        (REPORT/name).write_text(f"# {scope}\n\n| Bảng | Bản ghi |\n| --- | ---: |\n{totals}\n\n"
            "Xem toàn bộ số đếm trong DATABASE_TABLE_COUNTS.json. Các giá trị là dữ liệu đào tạo. "
            "Không có cutover.\n",encoding="utf-8")
    emit("PROGRESS.json",dict(task="RailEduVerse AIM 2.0",checkpoint=2,cutover=False,
         registry=manifest["registry"],business=manifest["database"],scope=49208,pilot=341,
         testStatus=Counter(row["Status"] for row in rows),unity="Editor preview and Play Mode sample selection",
         pending=["Kiểm thao tác GUI","WebGL","Quest","Excel v2","Xác thực và đồng bộ thực",
                  "Đối tượng ngoài catalog và kiểm định kỹ thuật chi tiết theo từng mẫu"]))
    reports="""PROGRESS.json DECISION_LOG.md UNITY_SQLITE_ACCESS_REPORT.md CLASS_PROPERTY_DICTIONARY.csv
 CLASS_STAGE_COVERAGE.csv TECHNICAL_REFERENCE_LIBRARY.csv ASSET_TYPE_LIBRARY.csv INFORMATION_REQUIREMENTS.csv
 ISO19650_TRACEABILITY_MATRIX.csv DATABASE_DESIGN.md DATA_DICTIONARY.md ERD.mmd GENERATION_RULES.json
 SCENARIO_CONFIG.json DATA_ASSUMPTIONS.md DATA_VALIDATION_RESULTS.csv DATA_QUALITY_REPORT.md SCENARIO_DATA_REPORT.md
 DATABASE_TABLE_COUNTS.json PILOT_DATA_REPORT.md FULL_DATA_REPORT.md SAMPLE_ASSET_PROFILES.json PROVENANCE_SAMPLES.csv
 BUSINESS_WORKFLOW_TESTS.csv TEST_RESULTS.csv TEST_RUN.txt INTEGRATION_REPORT.md RELEASE_READINESS.md TECHNICAL_RULES.json
 DEFECT_TYPE_LIBRARY.csv INSPECTION_MEASUREMENT_LIBRARY.csv MAINTENANCE_TASK_LIBRARY.csv CP02_INFORMATION_DELIVERY.md
 CP02_CANDIDATE_README.md BUSINESS_DB_MANIFEST.json CP02_IdentityUnityProbe.json CP02_BusinessUnityProbe.json
 CP02_EditorWorkflow.json CP02_PlayResult.tsv CP02_UnityRayPersistence.json CP02_UnityRestoredScenes.json
 UNVERIFIED_ASSETS.csv REGISTRY_VALIDATION_REPORT.md""".split()
    files={f"AIM2_Rebuild/{name}":REPORT/name for name in reports}
    sources="""aim2_schema.sql aim2_business_v2.sql aim2_scenario_v2.json aim2_technical_v2.json aim2_fields_cp01.csv
 aim2_workflow.py build_aim2_business.py validate_aim2_business.py test_aim2_business.py report_aim2_business.py
 stage_aim2_unity.py package_aim2_cp02.py audit_aim2_registry.py build_aim2_shadow.py
 build_unified_seed.py unified_profile_catalog.py vietnamese_asset_names.py""".split()
    files.update({f"Tools/BIM/{name}":ROOT/"Tools/BIM"/name for name in sources})
    for name in ("Aim2BusinessPreview.cs","Aim2BusinessPreview.cs.meta"):
        files[f"Assets/Editor/{name}"]=ROOT/"Assets/Editor"/name
    emit("EVIDENCE_MANIFEST.json",{name:sha256(path) for name,path in sorted(files.items())})
    files["AIM2_Rebuild/EVIDENCE_MANIFEST.json"]=REPORT/"EVIDENCE_MANIFEST.json"
    archive(REPORT.with_name("AIM2_Checkpoint02_BusinessData_Evidence.zip"),files)
    archive(REPORT.with_name("AIM2_BusinessShadow_v2.zip"),{
        FULL.name:FULL,
        "BUSINESS_DB_MANIFEST.json":REPORT/"BUSINESS_DB_MANIFEST.json",
        "README.md":REPORT/"CP02_CANDIDATE_README.md",
        "aim2_schema.sql":ROOT/"Tools/BIM/aim2_schema.sql",
        "aim2_business_v2.sql":ROOT/"Tools/BIM/aim2_business_v2.sql",
    })
    print(json.dumps(dict(evidenceEntries=len(files),results=Counter(row["Status"] for row in rows),
                          databaseBytes=FULL.stat().st_size,pilotBytes=PILOT.stat().st_size)))


if __name__=="__main__":
    main()
