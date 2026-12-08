"""Generate a repeatable AIM 2.0 training dataset from the verified identity checkpoint."""
import argparse
import csv
import datetime as dt
import hashlib
import json
import sqlite3
from collections import defaultdict
from contextlib import closing
from pathlib import Path
from tempfile import TemporaryDirectory

from audit_aim2_registry import BACKUP, integrity, read_db, sha256
from build_aim2_shadow import IDENTITY
from aim2_workflow import advance_work, open_work_order, record_inspection, transition

HERE = Path(__file__).parent
V1 = BACKUP / "AIM2_IdentityShadow_v1.sqlite"
TECHNICAL = json.loads((HERE / "aim2_technical_v2.json").read_text(encoding="utf-8"))
RULES = {
    "SCOPE": ("CP01 registry", "Định phạm vi theo đoạn và hệ trên registry"),
    "TYPE": ("Catalog CP01", "Nhóm mẫu đào tạo theo lớp và bối cảnh catalog, chưa xác nhận tương đương chế tạo"),
    "DELIVERY": ("SIMULATION", "Chuỗi gói thiết kế, cung ứng, thi công, chất lượng và bàn giao"),
    "INSPECTION": ("aim2_technical_v2.json", "Giá trị giả lập theo phương pháp, độc lập với ngưỡng an toàn"),
    "REPAIR": ("aim2_technical_v2.json", "Công việc và xác nhận từ hư hỏng đã ghi"),
    "CDE": ("ISO 19650 định hướng", "Luồng chia sẻ phát hành và lưu trữ phục vụ đào tạo"),
    "UPGRADE": ("SIMULATION", "Đề xuất tương lai giữ nguyên binding hiện tại"),
}


def digest(value):
    return hashlib.sha256(value.encode()).hexdigest()


def days(date, n):
    return (dt.date.fromisoformat(date) + dt.timedelta(days=n)).isoformat()


def settings(path):
    cfg=json.loads(path.read_text(encoding="utf-8"))
    dates=[cfg[k] for k in ("planning","design","supply","constructionStart","installed","constructionEnd",
                           "quality","acceptance","handover","commissioned","inspection","asOf","upgrade")]
    if sorted(set(dates))!=dates or any(dt.date.fromisoformat(d).isoformat()!=d for d in dates):
        raise ValueError("Scenario dates must be strictly ordered ISO dates")
    if days(cfg["inspection"],8)>cfg["asOf"]:
        raise ValueError("The inspection needs eight days before the scenario as-of date")
    if min(cfg["watchPercent"],cfg["defectPercent"])<0 or cfg["watchPercent"]+cfg["defectPercent"]>100:
        raise ValueError("Invalid scenario ratios")
    return cfg


def load_dictionary():
    # Draft labels and scopes from CP01, without any legacy property values.
    with (HERE/"aim2_fields_cp01.csv").open(encoding="utf-8-sig",newline="") as source:
        return list(csv.DictReader(source))


def foundation(db,cfg):
    db.execute("INSERT INTO SimulationScenarios VALUES(?,?,?,?,?)",
               (cfg["id"],cfg["seed"],cfg["rulesVersion"],cfg["asOf"],json.dumps(cfg,sort_keys=True)))
    db.executemany("INSERT INTO GenerationRules VALUES(?,?,?,?)",
                   ((key,cfg["id"],*value) for key,value in RULES.items()))
    org = {"Designer":"Nhóm thiết kế đào tạo","Supplier":"Xưởng cấu kiện đào tạo",
           "Builder":"Đội lắp đặt đào tạo","Operator":"Đội quản lý tuyến đào tạo",
           "Information":"Nhóm kiểm soát thông tin đào tạo"}
    db.executemany("INSERT INTO Organizations VALUES(?,?)",org.items())
    people={"author":"Designer","reviewer":"Information","publisher":"Information","operator":"Operator"}
    db.executemany("INSERT INTO Users VALUES(?,?)",people.items())
    root,=db.execute("SELECT AssetKey FROM Assets WHERE Level='Route'").fetchone()
    db.execute("INSERT INTO Projects VALUES('YTHL','Yên Tử – Hạ Long Xanh',?,?)",(root,cfg["id"]))
    parts=dict(db.execute("SELECT Section,AssetKey FROM Assets WHERE Level='Section'"))
    parts["D00"]=root
    for section,key in sorted(parts.items()):
        db.execute("INSERT INTO Sections VALUES(?,'YTHL',?)",(section,key))
        db.executemany("INSERT INTO Responsibilities VALUES(?,?,?)",
                       ((who,section,who.title()) for who in people))


def library(db,cfg):
    dictionary=load_dictionary()
    all_types={r[0] for r in db.execute("SELECT TypeKey FROM AssetClasses")}
    for code in sorted(all_types):
        dictionary.append(dict(TypeKey=code,Stage="Technical",Field="Phân nhóm mẫu theo catalog",
                               Type="Text",Unit="",Scope="Mẫu",Source="SCOPE",Status="TRAINING"))
    for name,label,stage,kind,unit,scope in (
        ("coverage","Phạm vi hồ sơ theo đoạn / hệ","Planning","Text","","Đoạn / hệ"),
        ("drawing","Hồ sơ bản vẽ theo gói","Design","Text","","Gói thiết kế"),
        ("batch","Lô vật tư theo hạng mục","Construction","Text","","Lô / gói"),
        ("inspection","Hồ sơ kiểm tra theo phương pháp áp dụng","Operation","Text","","Cấu kiện / đại diện"),
        ("repair","Công việc sửa chữa theo hư hỏng","Maintenance","Text","","Công việc"),
        ("renewal","Kế hoạch nâng cấp theo phạm vi","Upgrade","Text","","Đoạn / hệ"),
    ):
        for code in sorted(all_types):
            use=(name in ("coverage","drawing","renewal") and code.endswith(("/Route","/Section","/Facility","/Station","/System"))
                 or name in ("inspection","repair") and code in TECHNICAL
                 or name=="batch" and code.endswith(("/Assembly","/Rail","/Lining","/Contact","/SubgradeLayer","/Station")))
            if use:
                dictionary.append(dict(TypeKey=code,Stage=stage,Field=label,Type=kind,
                                       Unit=unit,Scope=scope,Source="DELIVERY",Status="TRAINING"))
    for r in dictionary:
        code,stage,label,kind,unit,scope,source=(r[k] for k in ("TypeKey","Stage","Field","Type","Unit","Scope","Source"))
        key=prop_key(code,stage,label)
        db.execute("INSERT INTO PropertyDefinitions(PropertyKey,Label,Stage,ValueType,Unit) VALUES(?,?,?,?,?)",
                   (key,label,stage,kind,unit or None))
        db.execute("INSERT INTO ClassPropertyRules VALUES(?,?)",(code,key))
        db.execute("INSERT INTO PropertySources VALUES(?,?,?)",(key,source,scope))
        important=stage=="Technical"
        add_requirement(db,(f"AIR-{key}","AIR",code,stage,label,"Thông tin phục vụ tra cứu và đánh giá",
                            "Operator","Đúng phạm vi, kiểu và nguồn","Khi cập nhật hồ sơ",cfg["asOf"],
                            int(important),2,"TrainingBaseline","Type" if important else "Property",key))
    for req,kind,stage,purpose,evidence,due,role in (
        ("OIR-ROUTE","OIR","Planning","Xác định phạm vi bài thực hành","Planning","planning","Author"),
        ("PIR-DESIGN","PIR","Design","Đối chiếu hồ sơ thiết kế theo đoạn và hệ","Design","design","Author"),
        ("PIR-HANDOVER","PIR","Construction","Bàn giao sau kiểm tra chất lượng và nghiệm thu","Handover","handover","Reviewer"),
        ("EIR-REVISION","EIR","Construction","Kiểm soát revision và quyền phát hành","CDE","handover","Publisher"),
    ):
        add_requirement(db,(req,kind,None,stage,purpose,purpose,role,"Truy vết tới phạm vi và ngày",
                            "Theo gói công việc",cfg[due],1,2,"TrainingBaseline",evidence,None))
    for code,values in sorted(TECHNICAL.items()):
        label,kind,unit,_,_,_,method,defect,task,acceptance,source=values
        mkey=prop_key(code,"Operation",label)
        db.execute("INSERT OR IGNORE INTO PropertyDefinitions(PropertyKey,Label,Stage,ValueType,Unit) "
                   "VALUES(?,?,'Operation',?,?)",(mkey,label,kind,unit))
        db.execute("INSERT OR IGNORE INTO ClassPropertyRules VALUES(?,?)",(code,mkey))
        db.execute("INSERT OR IGNORE INTO PropertySources VALUES(?,?,'Phép đo')",(mkey,source))
        db.execute("INSERT INTO InspectionMethods VALUES(?,?,?,?,?,?,?)",(code,code,label,kind,unit,method,source))
        db.execute("INSERT INTO DefectTypes VALUES(?,?,?)",(code,defect,method))
        db.execute("INSERT INTO MaintenanceTasks VALUES(?,?,?)",(code,task,acceptance))
        add_requirement(db,("AIR-PLAN:"+code,"AIR",code,"Operation",label,"Theo dõi theo mẫu kiểm tra đại diện",
                            "Operator","Có kế hoạch, mốc, đơn vị, kết quả và provenance","Kỳ kiểm tra",
                            cfg["asOf"],1,2,"TrainingBaseline","Inspection",None))


def add_requirement(db,values):
    db.execute("INSERT INTO InformationRequirements VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)",values)


def prop_key(code,stage,label):
    return "P-"+digest(f"{code}|{stage}|{label}")[:20]


def select_assets(db,pilot):
    all_assets=list(db.execute("SELECT a.*,b.Source FROM Assets a JOIN ModelBinding b USING(AssetKey) ORDER BY AssetId"))
    if not pilot:
        return all_assets
    cohorts=defaultdict(list)
    for a in all_assets:
        cohorts[a["Section"],a["TypeKey"]].append(a)
    return sorted((a for group in cohorts.values() for a in group[:4]+[r for r in group[4:]
                  if r["Level"] in ("Route","Section","Facility")]),key=lambda row:row["AssetId"])


def assign(db,assets):
    assignments={}
    types=set()
    for a in assets:
        family=Path(a["Source"].replace("\\","/")).stem or "registry"
        context=f'{a["TypeKey"]}|{family}|{a["Section"]}'
        key="TYPE-"+digest(context)[:16]
        if key not in types:
            db.execute("INSERT INTO AssetTypes VALUES(?,?,?)",(key,a["TypeKey"],context))
            db.execute("INSERT INTO TypeEvidence VALUES(?,?,?,?)",
                       (key,family,"Giả định phân nhóm đào tạo theo lớp, catalog và đoạn quản lý","TYPE"))
            db.execute("INSERT INTO TypeProperties VALUES(?,?,'Text','Known',?,NULL,NULL,'TYPE')",
                       (key,prop_key(a["TypeKey"],"Technical","Phân nhóm mẫu theo catalog"),context))
            types.add(key)
        db.execute("INSERT INTO AssetTypeAssignments VALUES(?,?)",(a["AssetKey"],key))
        assignments[a["AssetKey"]]=key
    return assignments


def delivery(db,assets,assignments,cfg):
    scopes=defaultdict(list)
    for a in assets:
        scopes[a["Section"],a["System"]].append(a)
    scope_assets={}
    for (section,system),group in sorted(scopes.items()):
        scope=f"{section}-{system}"
        root=next((a for a in group if a["Level"] in ("System","Facility","Route","Section")),group[0])
        root_key=root["AssetKey"]
        scope_assets[scope]=group
        db.execute("INSERT INTO WorkScopes VALUES(?,?,?,?,'SCOPE')",(scope,section,system,root_key))
        db.executemany("INSERT INTO ScopeAssets VALUES(?,?)",((scope,a["AssetKey"]) for a in group))
        db.execute("INSERT INTO PlanningRecords VALUES(?,?,?,'SCOPE')",
                   (scope,cfg["planning"],f"Quản lý hồ sơ {system} trong phạm vi {section}"))
        db.execute("INSERT INTO DesignPackages VALUES(?,?,?,1,?,'DELIVERY')",
                   (scope,scope,cfg["design"],f"Bố trí và yêu cầu lắp đặt {system} tại {section}"))
        db.execute("INSERT INTO WorkPackages VALUES(?,?,?,?)",
                   (scope,scope,cfg["constructionStart"],cfg["constructionEnd"]))
        material_assets=defaultdict(list)
        for a in group:
            if a["Level"]=="Physical":
                material_assets[assignments[a["AssetKey"]]].append(a)
        for type_key,items in sorted(material_assets.items()):
            material=type_key
            batch=f"{scope}:{type_key}"
            db.execute("INSERT OR IGNORE INTO Materials VALUES(?,?,?,'TYPE')",(material,type_key,items[0]["TypeKey"]))
            db.execute("INSERT INTO MaterialBatches VALUES(?,?,'Supplier',?,?,'DELIVERY')",
                       (batch,material,scope,cfg["supply"]))
            db.execute("INSERT INTO InstallationRecords VALUES(?,?,?,?,'DELIVERY')",
                       (batch,scope,batch,cfg["installed"]))
            db.executemany("INSERT INTO InstallationAssets VALUES(?,?)",((a["AssetKey"],batch) for a in items))
        db.execute("INSERT INTO QualityChecks VALUES(?,?,?,'AcceptedForTraining')",
                   (scope,cfg["quality"],"Đối chiếu phạm vi gói, lô vật tư và bản ghi lắp đặt"))
        db.execute("INSERT INTO AcceptanceRecords VALUES(?,?,'reviewer')",(scope,cfg["acceptance"]))
        db.execute("INSERT INTO HandoverPackages VALUES(?,?,'operator')",(scope,cfg["handover"]))
        db.execute("INSERT INTO OperationalRecords VALUES(?,?)",(scope,cfg["commissioned"]))
        db.execute("INSERT INTO Budgets VALUES(?,'VND',?)",(scope,15000000+len(group)*1000))
        db.execute("INSERT INTO Documents VALUES(?,?,?,'Construction',?,'CDE')",
                   (scope,scope,f"Gói bàn giao {section} · {system}",cfg["handover"]))
        db.execute("INSERT INTO DocumentLinks VALUES(?,?)",(scope,root_key))
        db.execute("INSERT INTO InformationContainers VALUES(?,?)",(scope,scope))
        db.execute("INSERT INTO ContainerRevisions VALUES(?,1,'author',?,'WIP',?)",
                   (scope,digest(f"{scope}|{cfg['handover']}|{cfg['rulesVersion']}"),cfg["handover"]))
        db.execute("INSERT INTO LifecycleEvents VALUES(?,?,?,'Construction',?,'DELIVERY')",
                   ("HANDOVER:"+scope,root_key,cfg["handover"],"Bàn giao phạm vi đã nghiệm thu"))
        db.execute("INSERT INTO UpgradeProjects VALUES(?,?,?,?,'UPGRADE')",
                   (scope,scope,cfg["upgrade"],f"Rà soát nhu cầu thay thế và khả năng tương thích {system}"))
        db.execute("INSERT INTO Risks VALUES(?,?,?,?)",
                   (scope,scope,"Hồ sơ phạm vi thiếu căn cứ trước khi giao việc","Rà soát vị trí, tình trạng và tài liệu trước phê duyệt"))
        if section=="D01":
            db.execute("INSERT INTO Incidents VALUES(?,?,?,?)",
                       ("EXERCISE:"+scope,scope,cfg["inspection"],"Bài tập phát hiện phạm vi phiếu kiểm tra thoát nước bị bỏ sót"))
    db.commit()
    for i,scope in enumerate(sorted(scope_assets)):
        stamp=cfg["handover"]
        state=("WIP",stamp,0)
        if i%5:
            state=transition(db,scope,1,state,"Share","reviewer",days(stamp,1))
        if i%5==2:
            transition(db,scope,1,state,"Return","reviewer",days(stamp,2),"Bổ sung xác nhận phạm vi bàn giao")
        if i%5 in (3,4):
            state=transition(db,scope,1,state,"Publish","publisher",days(stamp,2))
        if i%5==4:
            transition(db,scope,1,state,"Archive","publisher",days(stamp,3))
    return scope_assets


def operations(db,scopes,cfg):
    visits=cfg["inspection"]
    event=0
    featured={"TRK/Rail","BRG/IfcBeam","TUN/Lining","OCL/Contact","SBG/Drain"}
    for scope,group in sorted(scopes.items()):
        classes=defaultdict(list)
        for a in group:
            if a["TypeKey"] in TECHNICAL:
                classes[a["TypeKey"]].append(a)
        for code,items in sorted(classes.items()):
            rng=lambda a: digest(f'{cfg["seed"]}|{a["AssetKey"]}')
            sample=sorted(items,key=rng)[:4]
            for i,a in enumerate(sample):
                key=a["AssetKey"]
                visit_id="PLAN:"+key
                due=days(cfg["asOf"],(9,-5,90,30)[i])
                db.execute("INSERT INTO InspectionPlans VALUES(?,?,?,?,?)",(visit_id,key,code,scope,due))
                if i==0:
                    db.execute("INSERT INTO InspectionPlans VALUES(?,?,?,?,?)",
                               ("FOLLOWUP:"+key,key,code,scope,days(cfg["asOf"],-3)))
                    db.execute("INSERT INTO InspectionPlans VALUES(?,?,?,?,?)",
                               ("NEXT:"+key,key,code,scope,days(cfg["asOf"],9)))
                db.commit()
                if i==3:
                    continue
                score=int(rng(a)[:8],16)%100
                grade=("Defect" if i==0 and code in featured or score<cfg["defectPercent"] else
                       "Watch" if score<cfg["defectPercent"]+cfg["watchPercent"] else "Normal")
                value=TECHNICAL[code][{"Normal":3,"Watch":4,"Defect":5}[grade]]
                result=record_inspection(db,visit_id,visits,"operator",value,grade,"INSPECTION")
                if grade!="Defect":
                    continue
                event+=1
                work=open_work_order(db,result,"operator",days(visits,1),days(visits,30))
                if event%4:
                    rev=advance_work(db,work,"operator",0,"assign",days(visits,2),"REPAIR")
                    if event%4>=2:
                        rev=advance_work(db,work,"operator",rev,"repair",days(visits,4),"REPAIR")
                    if event%4==3:
                        advance_work(db,work,"reviewer",rev,"verify",days(visits,8),"REPAIR")
                        with db:
                            db.execute("INSERT INTO CostRecords VALUES(?,?,?)",(work,scope,380000+125000*(event%7)))
                if code=="TRK/Rail" and i==0:
                    with db:
                        db.execute("INSERT INTO ReplacementStock VALUES(?,?,?,'UPGRADE')",
                                   ("STOCK:"+key,code,cfg["upgrade"]))
                        db.execute("INSERT INTO ReplacementRecords VALUES(?,?,?,?,'Planned',NULL)",
                                   ("RENEW:"+key,scope,key,"STOCK:"+key))


def create(destination,cfg,pilot):
    if destination.exists():
        raise FileExistsError(destination)
    destination.parent.mkdir(parents=True,exist_ok=True)
    with TemporaryDirectory(dir=destination.parent) as tmp:
        target=Path(tmp)/destination.name
        with closing(read_db(V1)) as baseline, closing(sqlite3.connect(target.resolve().as_uri(),uri=True)) as db:
            baseline.backup(db)
            db.row_factory=sqlite3.Row
            db.execute("PRAGMA foreign_keys=ON")
            db.executescript((HERE/"aim2_business_v2.sql").read_text(encoding="utf-8"))
            with db:
                for table in (*IDENTITY,"GeometryMeasurements","RegistrySnapshot"):
                    for action in ("INSERT","UPDATE","DELETE"):
                        db.execute(f"CREATE TRIGGER Protect_{table}_{action} BEFORE {action} ON {table} "
                                   "BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END")
                foundation(db,cfg)
                library(db,cfg)
                assets=select_assets(db,pilot)
                assignments=assign(db,assets)
            scopes=delivery(db,assets,assignments,cfg)
            operations(db,scopes,cfg)
            integrity(db)
        target.rename(destination)


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination",type=Path)
    parser.add_argument("--pilot",action="store_true")
    parser.add_argument("--scenario",type=Path,default=HERE/"aim2_scenario_v2.json")
    args=parser.parse_args()
    create(args.destination.resolve(),settings(args.scenario),args.pilot)
    print(args.destination,sha256(args.destination))
