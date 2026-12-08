"""Build an isolated training candidate from the verified AIM v4 registry."""
import argparse
import csv
import hashlib
import json
import sqlite3
from pathlib import Path

from unified_profile_catalog import PROFILES

STAGES = ("Planning", "Design", "Construction", "Operation", "Maintenance", "Upgrade")
CORE = set("""
Assets AssetAlias AssetCounters AssetCoverage AssetClasses AssetTypes AssetTypeAssignments
ModelBinding GeometryMeasurements Projects Sections RegistrySnapshot SimulationScenarios
ScopeAssets WorkScopes GenerationRules TypeEvidence
PropertyDefinitions PropertySources PropertyEditPolicy ClassPropertyRules ClassMinimums
TypeProperties TypeFactProvenance CodeCatalogEdits
""".split())
IDENTITY = ("Assets", "AssetAlias", "AssetCoverage", "ModelBinding", "GeometryMeasurements", "AssetTypeAssignments")

def fingerprint(db, table):
    columns = [col[1] for col in db.execute(f'PRAGMA table_info("{table}")')]
    digest = hashlib.sha256()
    for row in db.execute(f'SELECT * FROM "{table}" ORDER BY '+','.join(f'"{col}"' for col in columns)):
        digest.update((json.dumps(tuple(row), ensure_ascii=False, separators=(",", ":"))+"\n").encode())
    return digest.hexdigest()

def lifecycle(profile, label):
    _, plan, construct, observe, maintain, upgrade, quantities = profile
    quantities = ", ".join(item.partition(":")[0] for item in quantities.split(";"))
    return (
        ("2023-11-15","Kịch bản quy hoạch",plan,"Xác định vị trí và phạm vi sử dụng "+label.lower()+" trong tuyến mô phỏng."),
        ("2024-10-15","Phương án kỹ thuật","Tiêu chí thiết kế",f"Kiểm tra {quantities.lower()}; đối chiếu hình học hiển thị và giao diện lắp."),
        ("2025-09-15","Lắp đặt mô phỏng",construct,"Kiểm tra vị trí, hướng và khả năng tiếp cận trước bàn giao mô phỏng."),
        ("2026-03-12","Kiểm tra vận hành",observe.partition(":")[0],"Kịch bản kiểm tra trực quan; chưa ghi phép đo hiện trường."),
        ("2026-09-12","Bảo trì định kỳ",maintain,"Theo dõi định kỳ; chỉ lập phương án sửa khi kết quả kiểm tra cho thấy cần can thiệp."),
        ("2028-01-01","Điều kiện nâng cấp",upgrade,"Xem xét khi thay đổi yêu cầu khai thác hoặc có kết quả đánh giá cần cải tạo."),
    )

def build(source, target):
    profiles = {row[0]: row for row in (line.split("|") for line in PROFILES.strip().splitlines())}
    target.parent.mkdir(parents=True, exist_ok=True)
    if target.exists():
        raise FileExistsError(f"Candidate already exists: {target}")
    with sqlite3.connect(source.resolve().as_uri()+"?mode=ro", uri=True) as original, sqlite3.connect(target) as db:
        if original.execute("PRAGMA user_version").fetchone() != (4,):
            raise ValueError("Expected the audited AIM v4 source")
        original.backup(db)
        before = {table:fingerprint(original,table) for table in IDENTITY}
        tables = {name for name, in db.execute("SELECT name FROM sqlite_schema WHERE type='table' AND name NOT LIKE 'sqlite_%'")}
        keep = set(CORE)
        while True:
            parents = {row[2] for name in keep for row in db.execute(f'PRAGMA foreign_key_list("{name}")')}
            if parents <= keep:
                break
            keep |= parents
        db.execute("PRAGMA foreign_keys=OFF")
        with db:
            for trigger,table in db.execute("SELECT name,tbl_name FROM sqlite_schema WHERE type='trigger'").fetchall():
                if table not in keep:
                    db.execute('DROP TRIGGER "'+trigger.replace('"','""')+'"')
            for name in sorted(tables-keep):
                db.execute(f'DELETE FROM "{name}"')
        db.execute("PRAGMA foreign_keys=ON")

        db.executescript("""
CREATE TABLE TrainingSchema (Version INTEGER NOT NULL, Revision INTEGER NOT NULL);
INSERT INTO TrainingSchema VALUES(1,1);
CREATE TABLE TrainingRepresentatives (
 AssetTypeKey TEXT PRIMARY KEY REFERENCES AssetTypes(AssetTypeKey),
 AssetKey TEXT NOT NULL UNIQUE REFERENCES Assets(AssetKey)
);
CREATE TABLE TrainingHistory (Id INTEGER PRIMARY KEY, RecordId TEXT NOT NULL, FieldKey TEXT NOT NULL, BeforeValue TEXT, AfterValue TEXT, ChangedAt TEXT NOT NULL);
CREATE TABLE TrainingRecords (
 RecordId TEXT PRIMARY KEY, AssetKey TEXT NOT NULL REFERENCES Assets(AssetKey),
 Stage TEXT NOT NULL CHECK(Stage IN ('Planning','Design','Construction','Operation','Maintenance','Upgrade')),
 Date TEXT NOT NULL, Status TEXT NOT NULL,
 Provenance TEXT NOT NULL CHECK(Provenance IN ('MODEL','REFERENCE','SIMULATED','CALCULATED'))
);
CREATE INDEX TrainingRecords_AssetStage ON TrainingRecords(AssetKey,Stage,Date);
CREATE TABLE TrainingRecordValues (
 RecordId TEXT NOT NULL REFERENCES TrainingRecords(RecordId),
 FieldKey TEXT NOT NULL, Label TEXT NOT NULL, Value TEXT NOT NULL, Unit TEXT NOT NULL DEFAULT '',
 PRIMARY KEY(RecordId,FieldKey)
);
""")
        candidates = db.execute("""
WITH ranked AS (
 SELECT a.AssetKey,a.AssetId,a.DisplayName,t.AssetTypeKey,t.TypeKey,t.Name,a.Section,a.Location,
        b.OwnerZone,b.Binding,b.Source,
        ROW_NUMBER() OVER(PARTITION BY t.AssetTypeKey ORDER BY
          EXISTS(SELECT 1 FROM GeometryMeasurements m WHERE m.AssetKey=a.AssetKey) DESC,
          a.AssetId) AS Rank,
        COUNT(*) OVER(PARTITION BY t.AssetTypeKey) AS Instances
 FROM Assets a JOIN AssetTypeAssignments x USING(AssetKey) JOIN AssetTypes t USING(AssetTypeKey)
 JOIN ModelBinding b USING(AssetKey)
 WHERE a.Retired=0 AND (
   (a.Level='Physical' AND b.Representation='Occurrence' AND trim(b.Binding)<>'')
   OR (a.Level='Facility' AND a.System='STA' AND b.Binding LIKE '%GlobalObjectId_%'))
)
SELECT AssetKey,AssetId,DisplayName,AssetTypeKey,TypeKey,Name,Section,Location,OwnerZone,Binding,Source,Instances
FROM ranked WHERE Rank=1 ORDER BY TypeKey,AssetTypeKey
""").fetchall()
        if not candidates:
            raise ValueError("No candidate with a verified registry binding")
        with db:
            db.executemany("INSERT INTO PropertyDefinitions(PropertyKey,Label,Stage,ValueType,Unit) VALUES (?,?,'Technical',?,'')", (
                ("TRAIN.Condition","Tình trạng trong kịch bản","Text"),
                ("TRAIN.InstallDate","Ngày lắp đặt theo kịch bản","Date"),
            ))
            for asset_key,asset_id,label,type_id,class_id,*_ in candidates:
                if class_id not in profiles:
                    raise ValueError(f"Missing technical profile for {class_id}")
                db.execute("INSERT INTO TrainingRepresentatives VALUES (?,?)",(type_id,asset_key))
                db.executemany("INSERT INTO PropertyValues VALUES(?,?,?,'Known',?,NULL,NULL,'SIMULATED',0)", (
                    (asset_key,"TRAIN.Condition","Text","Đưa vào khai thác mô phỏng; theo dõi định kỳ"),
                    (asset_key,"TRAIN.InstallDate","Date","2025-09-15"),
                ))
                for stage,(date,status,subject,detail) in zip(STAGES,lifecycle(profiles[class_id],label),strict=True):
                    event = f"TRAIN:{asset_id}:{stage}:01"
                    db.execute("INSERT INTO TrainingRecords VALUES (?,?,?,?,?,?)",(event,asset_key,stage,date,status,"SIMULATED"))
                    db.executemany("INSERT INTO TrainingRecordValues VALUES (?,?,?,?,'')",(
                        (event,"Subject","Nội dung chuyên ngành",subject),
                        (event,"Scenario","Hướng dẫn mô phỏng",detail),
                    ))
        after = {table:fingerprint(db,table) for table in IDENTITY}
        if before != after:
            raise ValueError("Canonical identity or model binding changed")
        if db.execute("PRAGMA foreign_key_check").fetchone() or db.execute("PRAGMA integrity_check").fetchone() != ("ok",):
            raise ValueError("Invalid candidate")
        db.execute("VACUUM")
    with target.with_name("Representatives.csv").open("w", encoding="utf-8-sig",newline="") as stream:
        writer=csv.writer(stream)
        writer.writerow(("AssetKey","AssetID","Name","TypeID","Class","SourceType","Section","Location","Zone","Binding","Source","Instances"))
        writer.writerows(candidates)
    return {"representatives":len(candidates),"classes":len({row[4] for row in candidates}),
            "records":len(candidates)*len(STAGES),"source_bytes":source.stat().st_size,
            "candidate_bytes":target.stat().st_size,"identity_sha256":before,"retained_tables":sorted(keep)}

if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source",type=Path)
    parser.add_argument("output",type=Path)
    args=parser.parse_args()
    print(json.dumps(build(args.source,args.output),indent=2))

