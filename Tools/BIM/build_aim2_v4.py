"""Generate v4 from the approved v3 checkpoint without modifying its file."""
import argparse
import csv
import datetime as dt
import json
import sqlite3
from contextlib import closing
from pathlib import Path
from tempfile import TemporaryDirectory

from aim2_logical import IDENTITY, logical_manifest
from aim2_workflow import NUMERIC_RULES, record_inspection
from audit_aim2_registry import BACKUP, integrity, read_db, sha256
from build_aim2_business import days, digest, prop_key
from build_aim2_v3 import HERE, V3


V4=BACKUP/"AIM2_BusinessShadow_v4.sqlite"
APPROVED_V3="982c7e2db64c88bdbe23ba660052bc7bc6abd5eeff965172cae513dee15df24a"
VERSION="4.0.0"


def define(db,code,label,kind,unit,source,stage="Technical"):
    key=prop_key(code,stage,label)
    db.execute("""INSERT OR IGNORE INTO PropertyDefinitions(PropertyKey,Label,Stage,ValueType,Unit) VALUES(?,?,?,?,?)""",
               (key,label,stage,kind,unit))
    d=db.execute("SELECT ValueType,Unit FROM PropertyDefinitions WHERE PropertyKey=?",(key,)).fetchone()
    if d!=(kind,unit):
        raise ValueError(f"Incompatible definition {code} {label}: {d}")
    db.execute("INSERT OR IGNORE INTO ClassPropertyRules VALUES(?,?)",(code,key))
    db.execute("INSERT OR IGNORE INTO PropertySources VALUES(?,?,?)",(key,source,"Mẫu" if stage=="Technical" else "Cấu kiện"))
    return key


def design(db):
    with (HERE/"aim2_design_v4.tsv").open(encoding="utf-8",newline="") as stream:
        rows=list(csv.DictReader(stream,delimiter="\t"))
    for r in rows:
        code,label,kind,unit,raw,reference,location,basis=(r[k] for k in (
            "TypeKey","Label","Kind","Unit","Value","Reference","Location","Basis"))
        key=define(db,code,label,kind,unit or None,reference)
        types=db.execute("SELECT AssetTypeKey FROM AssetTypes WHERE TypeKey=? ORDER BY AssetTypeKey",(code,)).fetchall()
        if not types:
            raise ValueError("Unknown class "+code)
        for model, in types:
            db.execute("""INSERT INTO TypeProperties VALUES(?,?,?,'Known',?,?,NULL,'DESIGN4')
                ON CONFLICT(AssetTypeKey,PropertyKey) DO UPDATE SET State='Known',TextValue=excluded.TextValue,
                NumberValue=excluded.NumberValue,BoolValue=NULL,Rule='DESIGN4'""",
                (model,key,kind,raw if kind=="Text" else None,float(raw) if kind=="Number" else None))
            db.execute("""INSERT INTO TypeFactProvenance VALUES(?,?,'SIMULATED',?,?,?)
                ON CONFLICT(AssetTypeKey,PropertyKey) DO UPDATE SET Category='SIMULATED',Source=excluded.Source,
                RuleVersion=excluded.RuleVersion,Basis=excluded.Basis""",
                (model,key,reference,VERSION,"DESIGN_ASSUMPTION · "+basis))
            db.execute("INSERT INTO DesignAssumptions VALUES(?,?,?,?,?)",(model,key,reference,location,basis))


def horizontal_wear(db):
    method="TRK/Rail/Horizontal"
    label="Hao mòn ngang mặt dẫn đầu ray"
    key=prop_key(method,"Operation",label)
    db.execute("INSERT INTO PropertyDefinitions(PropertyKey,Label,Stage,ValueType,Unit) VALUES(?,?,'Operation','Number','mm')",
               (key,label))
    db.execute("INSERT INTO ClassPropertyRules VALUES('TRK/Rail',?)",(key,))
    db.execute("INSERT INTO PropertySources VALUES(?,'AM-RAIL','Phép đo')",(key,))
    db.execute("INSERT INTO InspectionMethods VALUES(?,'TRK/Rail',?,'Number','mm',?,'AM-RAIL')",
               (method,label,"Đo chênh biên dạng ngang tại cùng vị trí trên mặt dẫn."))
    db.execute("INSERT INTO DefectTypes VALUES(?,?,'Đo lại theo hướng ngang tại cùng vị trí')",
               (method,"Hao mòn ngang tại đầu ray"))
    db.execute("INSERT INTO MaintenanceTasks VALUES(?,?,'Đối chiếu lại vị trí và hướng đo')",
               (method,"Kiểm lại biên dạng và điều kiện tiếp xúc đầu ray"))
    db.execute("""INSERT INTO InformationRequirements VALUES('AIR4-HORIZONTAL','AIR','TRK/Rail','Operation',?,
        'Tách số đo thành ray theo hướng ngang','Operator','Có trục đo, thời điểm và biên dạng tham chiếu',
        'Kiểm lại theo phạm vi đường cong','2026-12-01',1,4,'TrainingBaseline','Inspection',?)""",(label,key))
    rows=db.execute("""SELECT a.AssetKey,s.Scope,a.Location,coalesce(a.StartM,0)
        FROM Assets a JOIN ScopeAssets s ON s.Asset=a.AssetKey WHERE a.TypeKey='TRK/Rail'
        ORDER BY a.Location,a.StartM,a.AssetId""").fetchall()
    for i,(asset,scope,side,start) in enumerate(rows):
        date=days("2026-10-02",-(int(start)//30)%18+(0 if side=="TR" else 3))
        plan="HORIZONTAL:"+asset
        db.execute("INSERT INTO InspectionPlans VALUES(?,?,?,?,?)",(plan,asset,method,scope,days(date,90)))
        base=round(0.16+0.025*((int(start)//24)%8),3)
        record_inspection(db,plan,date,"operator",base,"Normal","HORIZONTAL4","mm","reviewer")
        if i%19==0:
            record_inspection(db,plan,days(date,24),"operator",round(base+0.08,3),"Normal","HORIZONTAL4","mm","reviewer")
    db.execute("""INSERT INTO ScopeInspections SELECT p.Scope,p.Method,max(i.Performed),count(DISTINCT p.Asset),
        (SELECT count(*) FROM ScopeAssets s JOIN Assets a ON a.AssetKey=s.Asset WHERE s.Scope=p.Scope AND a.TypeKey='TRK/Rail')
        FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id WHERE p.Method=? GROUP BY 1,2""",(method,))


def permissions(db):
    db.execute("INSERT INTO PropertyEditPolicy SELECT PropertyKey,'READ_ONLY' FROM PropertyDefinitions")
    db.execute("UPDATE PropertyEditPolicy SET Mode='TYPE' WHERE PropertyKey IN (SELECT PropertyKey FROM TypeFactProvenance)")
    for method,label in db.execute("SELECT Id,Subject FROM InspectionMethods").fetchall():
        field=prop_key(method,"Operation",label)
        db.execute("UPDATE PropertyEditPolicy SET Mode='EVENT' WHERE PropertyKey=?",(field,))
    for code, in db.execute("SELECT TypeKey FROM AssetClasses ORDER BY TypeKey").fetchall():
        key=define(db,code,"Ghi chú đối chiếu hiện trạng","Text",None,"Hồ sơ quan sát đào tạo")
        db.execute("INSERT INTO PropertyEditPolicy VALUES(?,'INSTANCE')",(key,))
        db.execute("INSERT INTO WorkbookFieldRules VALUES(?,?,NULL,0)",(key,code))
    for code,label,unit in (("TRK/Rail","Mốc quan sát bổ sung",None),("TUN/Lining","Vị trí ảnh kiểm tra bổ sung",None),
                            ("OCL/Mast","Dấu mốc nhận biết khi kiểm tra",None)):
        key=define(db,code,label,"Text",unit,"Hồ sơ quan sát đào tạo")
        db.execute("INSERT INTO PropertyEditPolicy VALUES(?,'INSTANCE')",(key,))
        db.execute("INSERT INTO WorkbookFieldRules VALUES(?,?,?,0)",(key,code,unit))


def schedules_and_docs(db):
    for i,(work,scope,started,complete,checked) in enumerate(db.execute("""SELECT w.Id,d.Scope,w.Started,w.Completed,q.Checked
        FROM WorkPackages w JOIN DesignPackages d ON d.Id=w.Design JOIN QualityChecks q ON q.Work=w.Id ORDER BY 1""").fetchall()):
        delay=5+i%8 if i%4==1 else 0
        db.execute("INSERT INTO WorkPlanBaselines VALUES(?,?,?,?)",
                   (work,days(started,-delay),days(complete,-delay),"Điều chỉnh lịch mặt bằng" if delay else None))
        if i%5==2:
            db.execute("INSERT INTO QualityFollowups VALUES(?,1,?,'Rework',?,'reviewer')",
                       (work,days(checked,-3),"Thiếu xác nhận mốc lắp ở hồ sơ theo phạm vi "+scope))
        db.execute("INSERT INTO QualityFollowups VALUES(?,?,?,?,?,'reviewer')",
                   (work,2 if i%5==2 else 1,checked,"AcceptedForTraining","Đã rà lại bản ghi và phạm vi"))
    for name,revision,body in db.execute("SELECT Document,Revision,Body FROM DocumentContents ORDER BY Document").fetchall():
        db.execute("INSERT INTO DocumentRevisionBodies VALUES(?,?,?,?)",(name,revision,body,digest(body)))


def create(destination,source=V3):
    if destination.exists():
        raise FileExistsError(destination)
    if sha256(source)!=APPROVED_V3:
        raise ValueError("v3 baseline SHA-256 does not match the reviewed delivery")
    destination.parent.mkdir(parents=True,exist_ok=True)
    with TemporaryDirectory(dir=destination.parent) as folder:
        path=Path(folder)/destination.name
        with closing(read_db(source)) as old, closing(sqlite3.connect(path)) as db:
            old.backup(db)
            baseline=logical_manifest(old,IDENTITY)
            db.execute("PRAGMA foreign_keys=ON")
            db.executescript((HERE/"aim2_business_v4.sql").read_text(encoding="utf-8"))
            sid,raw=db.execute("SELECT Id,Config FROM SimulationScenarios").fetchone()
            cfg=json.loads(raw); cfg.update(rulesVersion=VERSION,measurementTrainingRanges=NUMERIC_RULES)
            db.execute("UPDATE SimulationScenarios SET RuleVersion=?,Config=?",(VERSION,json.dumps(cfg,sort_keys=True)))
            db.executemany("INSERT INTO GenerationRules VALUES(?,?,?,?)",(
                ("DESIGN4",sid,"aim2_design_v4.tsv","Giả định thiết kế và số liệu catalogue theo lớp."),
                ("HORIZONTAL4",sid,"AM-RAIL","Lượt đo ngang mô phỏng tách phương pháp đứng.")))
            design(db)
            horizontal_wear(db)
            permissions(db)
            schedules_and_docs(db)
            db.commit()
            integrity(db)
            if baseline["tables"]!=logical_manifest(db,IDENTITY)["tables"]:
                raise AssertionError("Protected registry has changed")
        path.rename(destination)


if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("destination",type=Path,nargs="?",default=V4)
    p.add_argument("--source",type=Path,default=V3)
    a=p.parse_args()
    create(a.destination.resolve(),a.source.resolve())
    print(a.destination,sha256(a.destination))
