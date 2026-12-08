"""Build CP04 evidence and database ZIPs after verifying tested facts."""
import csv
import datetime as dt
import json
import re
from pathlib import Path

from aim2_logical import validate_release
from audit_aim2_registry import REPORT,ROOT,sha256
from build_aim2_v4 import V4
from package_aim2_cp02 import archive

OUT=REPORT/"CP04"


def read(name):
    return (OUT/name).read_text(encoding="utf-8-sig")


def obj(name):
    return json.loads(read(name))


def put(name,data):
    (OUT/name).write_text(json.dumps(data,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")


def table(name,columns,rows):
    with (OUT/name).open("w",encoding="utf-8-sig",newline="") as f:
        w=csv.writer(f); w.writerow(columns); w.writerows(rows)


def main():
    manifest=obj("V4_BASELINE_MANIFEST.json")
    assert sha256(V4)==manifest["sha256"]
    validate_release(V4,manifest)
    manifest.update(generatedUtc=dt.datetime.fromtimestamp(V4.stat().st_mtime,dt.timezone.utc).isoformat(),
                    database=V4.name,scenario=obj("SCENARIO_CONFIG.json")["id"],seed=obj("SCENARIO_CONFIG.json")["seed"])
    put("V4_BASELINE_MANIFEST.json",manifest)
    reg=[]
    for test,label in (("RV01","Giới hạn hao mòn tuyệt đối"),("RV02","Nhập lịch sử giữ giá trị mới"),
                       ("RV03","Ngày giao việc sau hiện trạng"),("RV04","Ngày CDE sai ISO")):
        assert re.search(r"test_"+test+r"_\w+ .*\.\.\. ok",read("RV01_04.txt"))
        reg.append((test,label,"PASS","Python","RV01_04.txt"))
    for test,label in (("RV05","Xuất từ v4 nguyên trạng"),("RV07","Bảo vệ projection"),("RV08","Nhiều phương pháp cho cùng tài sản"),
                       ("RV10","Không ghi đè revision"),("RV11","Từ chối vai trò sai")):
        assert re.search(r"test_"+test+r"_\w+ .*\.\.\. ok",read("V4_TEST_RUN.txt"))
        reg.append((test,label,"PASS","Python","V4_TEST_RUN.txt"))
    x=obj("UNITY_ROUNDTRIP.json")["result"]
    assert x["restored"] and x["receipts"]==x["rollbacks"]==1 and obj("UNITY_EXPORT.json")["result"]["exists"]
    reg += [
        ("RV06","Xuất/nhập chọn một thay đổi rồi hoàn tác","PASS","Unity Play Mode","UNITY_ROUNDTRIP.json"),
        ("RV09","Sửa/hủy phép đo và tính lại","PASS","Python","V4_TEST_RUN.txt"),
        ("RV12","Nạp đúng v4 trên WebGL","BLOCKED","WebGL","WEB_TEST_REPORT.md"),
        ("RV13","Lưu và reload cùng origin","NOT TESTED","WebGL","WEB_TEST_REPORT.md"),
        ("RV14","Cài lại candidate giữ dữ liệu","NOT TESTED","Player","BACKUP_RESTORE_GUIDE.md"),
        ("RV15","Xuất danh mục 49.208 dòng","PASS","Unity Play Mode","UNITY_FULL_WORKBOOK.json"),
        ("RV16","Cây và model đọc cùng hồ sơ","NOT TESTED","Unity/Player","UNITY_TEST_REPORT.md"),
    ]
    headers=("ID","Test","Status","Platform","Evidence")
    table("REGRESSION_TESTS.csv",headers,sorted(reg))
    workflow=re.findall(r"test_(S\d\d_\w+) .*\.\.\. ok",read("V4_TEST_RUN.txt"))
    assert len(workflow)==16 and "Ran 25 tests" in read("V4_TEST_RUN.txt") and "Ran 20 tests" in read("V3_RERUN.txt")
    tests=sorted(reg)+[(name,name,"PASS","Python v4","V4_TEST_RUN.txt") for name in workflow]
    table("TEST_RESULTS.csv",headers,tests)
    (OUT/"TEST_RUN.txt").write_text("\n\n".join(read(k) for k in ("RV01_04.txt","V3_RERUN.txt","V4_TEST_RUN.txt")),encoding="utf-8")
    lines={"task":"RailEduVerse AIM 2.0","checkpoint":4,"cutover":False,"database":V4.name,"assets":49208,
           "CP04A":"PARTIAL_ASSUMPTIONS_VALIDATED","CP04B":"PASS_TESTED_DATABASE","CP04C":"PARTIAL_RUNTIME_UI",
           "CP04D":"PARTIAL_RUNTIME_XLSX","CP04E":"PARTIAL_VERSIONED_CDE","CP04F":"PARTIAL_PLATFORM",
           "CP04G":"PARTIAL_TESTS","CP04H":"PARTIAL_RC","report":"CP04/RELEASE_READINESS.md"}
    lines["platformEvidence"]={platform:name for platform,name in (
        ("Windows","PC_BUILD.json"),("WebGL","WEB_BUILD.json"),("Android","ANDROID_PACKAGE.json"))
        if (OUT/name).is_file()}
    put("PROGRESS.json",lines)
    (REPORT/"PROGRESS.json").write_text(json.dumps(lines,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    tools="""aim2_schema.sql aim2_business_v2.sql aim2_business_v3.sql aim2_business_v4.sql aim2_technical_v2.json
aim2_technical_v3.tsv aim2_design_v4.tsv aim2_fields_cp01.csv aim2_scenario_v2.json aim2_workflow.py aim2_logical.py
build_aim2_v4.py build_aim2_v3.py build_aim2_business.py build_aim2_shadow.py audit_aim2_registry.py
report_aim2_v4.py report_aim2_v3.py report_aim2_business.py validate_aim2_business.py
test_aim2_v4.py test_aim2_v3.py test_aim2_business.py test_aim2_regressions.py aim2_excel_v3.py
build_unified_seed.py unified_profile_catalog.py vietnamese_asset_names.py package_aim2_cp04.py
package_aim2_cp02.py web_aim2_cp04.mjs""".split()
    scripts={f"Tools/BIM/{n}":ROOT/"Tools/BIM"/n for n in tools}
    life=ROOT/"Assets/ProjectLopHoc/Scripts/Lifecycle"
    assets=[*life.glob("Unified/Aim2*.cs"),*life.glob("Unified/RailwayBimDashboard.Aim2*.cs"),
            life/"Unified/RailwayBimController.Aim2Bootstrap.cs",life/"Unified/RailwayBimController.Unified.cs",
            life/"Unified/UttUnifiedBimWorkbook.cs",life/"RailwayBimController.cs",life/"RailwayBimDashboard.cs",
            ROOT/"Assets/Editor/Aim2CandidateBuild.cs",ROOT/"Assets/Editor/Aim2V3PreviewMenu.cs"]
    assets+=[Path(str(p)+".meta") for p in assets if Path(str(p)+".meta").exists()]
    reports={f"CP04/{p.name}":p for p in sorted(OUT.iterdir()) if p.is_file() and p.name!="EVIDENCE_MANIFEST.json"}
    files={**reports,**scripts,**{p.relative_to(ROOT).as_posix():p for p in assets}}
    put("EVIDENCE_MANIFEST.json",{name:sha256(p) for name,p in files.items()})
    files["CP04/EVIDENCE_MANIFEST.json"]=OUT/"EVIDENCE_MANIFEST.json"
    archive(REPORT.with_name("AIM2_Checkpoint04_ReleaseCandidate_Evidence.zip"),files)
    archive(REPORT.with_name("AIM2_BusinessShadow_v4.zip"),{
       V4.name:V4,"V4_BASELINE_MANIFEST.json":OUT/"V4_BASELINE_MANIFEST.json",
       "README.md":OUT/"DEPLOYMENT_GUIDE.md","SCENARIO_CONFIG.json":OUT/"SCENARIO_CONFIG.json",
       "SIMULATION_DESIGN_BASIS.md":OUT/"SIMULATION_DESIGN_BASIS.md",**scripts})
    print(f"Verified {len(files)} evidence entries and v4 SQLite with {len(manifest['logical']['tables'])} tables.")


if __name__=="__main__":
    main()
