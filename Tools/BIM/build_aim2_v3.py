"""Expand the approved CP02 SQLite dataset as a reproducible, separate v3 candidate."""
import argparse
import csv
import json
import sqlite3
from collections import defaultdict
from contextlib import closing
from pathlib import Path
from tempfile import TemporaryDirectory

from aim2_workflow import NUMERIC_RULES, record_inspection, transition
from audit_aim2_registry import BACKUP, integrity, read_db, sha256
from build_aim2_business import HERE, days, digest, prop_key


V2=BACKUP/"AIM2_BusinessShadow_v2.sqlite"
V3=BACKUP/"AIM2_BusinessShadow_v3.sqlite"
VERSION="3.0.0"
PHYSICAL_UNITS={
    "TRK/Rail":"kg/m","TRK/Pad":"kN/mm","TRK/Fastener":"kN","TRK/Bolt":"mm",
    "TRK/Anchor":"mm","TRK/BasePlate":"mm","TRK/GuidePlate":"mm","TRK/Support":"mm",
    "TRK/TrackSegment":"m","TRK/Washer":"mm","BRG/IfcBeam":"m","BRG/IfcColumn":"m",
    "BRG/IfcCovering":"mm","BRG/IfcEarthworksFill":"%","BRG/IfcFooting":"m","BRG/IfcPile":"m",
    "BRG/IfcPavement":"mm","BRG/IfcPipeSegment":"mm","BRG/IfcSlab":"mm","TUN/Lining":"mm",
    "TUN/Invert":"%","TUN/TunnelBolt":"mm","TUN/Assembly":"mm","OCL/Contact":"mm²",
    "OCL/Messenger":"kN","OCL/Dropper":"mm","OCL/Mast":"mm","OCL/Insulator":"mm","OCL/System":"kV",
    "SBG/SubgradeLayer":"%","SBG/Slope":"%","SBG/Drain":"%","SBG/CableDuct":"mm²",
    "STA/Station":"người","RDW/System":"m",
}

EXTRA_RAIL=(
    ("Tiết diện ray thiết kế","Text",None),
    ("Mác thép ray được duyệt","Text",None),
    ("Chiều cao tiết diện danh nghĩa","Number","mm"),
    ("Chiều dài sản phẩm khi cung ứng","Number","m"),
    ("Phương pháp kiểm hao mòn ngang","Text",None),
)


def dictionary():
    with (HERE/"aim2_technical_v3.tsv").open(encoding="utf-8",newline="") as stream:
        rows=list(csv.DictReader(stream,delimiter="\t"))
    if any(None in row or None in row.values() for row in rows):
        raise ValueError("Malformed technical library")
    return {row["TypeKey"]:row for row in rows}


def type_fact(db, model, code, label, kind, unit, value, category, source, basis, required=False):
    field=prop_key(code,"Technical",label)
    db.execute("""INSERT INTO PropertyDefinitions(PropertyKey,Label,Stage,ValueType,Unit) VALUES(?,?,'Technical',?,?)
                  ON CONFLICT(PropertyKey) DO NOTHING""",(field,label,kind,unit))
    db.execute("INSERT OR IGNORE INTO PropertySources VALUES(?,?,'Mẫu')",(field,source))
    db.execute("INSERT OR IGNORE INTO ClassPropertyRules VALUES(?,?)",(code,field))
    db.execute("""INSERT INTO TypeProperties VALUES(?,?,?,?,?,?,?,'TECH3') ON CONFLICT(AssetTypeKey,PropertyKey)
         DO UPDATE SET State=excluded.State,TextValue=excluded.TextValue,NumberValue=excluded.NumberValue,
           BoolValue=excluded.BoolValue,Rule=excluded.Rule""",
         (model,field,kind,"Known" if value is not None else "Unknown",value if kind=="Text" else None,
          value if kind=="Number" else None,value if kind=="Boolean" else None))
    db.execute("INSERT INTO TypeFactProvenance VALUES(?,?,?,?,?,?)",(model,field,category,source,VERSION,basis))
    if required:
        db.execute("INSERT OR IGNORE INTO ClassMinimums VALUES(?,?,?)",
                   (code,field,"Mục đích và quy cách mẫu cần đọc trước khi đánh giá khả năng áp dụng."))
    return field


def enrich_types(db,cfg):
    classes=dictionary()
    assert set(classes)=={row[0] for row in db.execute("SELECT TypeKey FROM AssetClasses")}
    ranges=defaultdict(list)
    for model,axis,lo,hi in db.execute("""SELECT x.AssetTypeKey,g.Axis,min(g.ExtentMm),max(g.ExtentMm)
            FROM AssetTypeAssignments x JOIN GeometryMeasurements g USING(AssetKey) GROUP BY 1,2"""):
        ranges[model].append((axis,lo,hi))
    data=db.execute("SELECT AssetTypeKey,TypeKey FROM AssetTypes ORDER BY 1").fetchall()
    for model,code in data:
        r=classes[code]
        ref=r["Source"]
        for label,key in (("Công dụng trong kịch bản","Function"),("Cấu tạo áp dụng","Construction")):
            type_fact(db,model,code,label,"Text",None,r[key],"SIMULATED",ref,
                      "Mô tả chức năng đào tạo theo lớp và phạm vi catalog.",True)
        unit=r["NominalUnit"] or PHYSICAL_UNITS.get(code)
        kind="Number" if unit else "Text"
        nominal=float(r["NominalValue"]) if r["NominalValue"] and kind=="Number" else r["NominalValue"] or None
        type_fact(db,model,code,r["NominalLabel"],kind,unit,nominal,"SIMULATED" if nominal is not None else "UNKNOWN",
                  ref,"Giả định khổ ray chuẩn của kịch bản, chưa đo tim ray." if nominal is not None
                  else "Chưa có thiết kế, catalogue mua hàng hoặc kết quả đo danh nghĩa phù hợp.",True)
        if r["MaterialAssumption"]:
            type_fact(db,model,code,"Nhóm vật liệu thiết kế giả lập","Text",None,r["MaterialAssumption"],
                      "SIMULATED",ref,"Giả định cho lớp, không đọc từ Material Unity.")
        for axis,lo,hi in ranges[model]:
            paired=((f"Bao mô hình theo {axis}",lo),) if lo==hi else (
                (f"Bao mô hình nhỏ nhất theo {axis}",lo),(f"Bao mô hình lớn nhất theo {axis}",hi))
            for label,value in paired:
                type_fact(db,model,code,label,"Number","mm",value,"DERIVED","CP01 GeometryMeasurements",
                          "min/max ExtentMm của tài sản đã gán mẫu; không phải kích thước danh nghĩa.")
        if code=="TRK/Rail":
            for label,kind,unit in EXTRA_RAIL:
                known=label=="Phương pháp kiểm hao mòn ngang"
                type_fact(db,model,code,label,kind,unit,"So biên dạng đầu ray ngang tại mốc chuẩn" if known else None,
                          "SIMULATED" if known else "UNKNOWN","RB-RAIL","Phương pháp bài tập." if known
                          else "Không dùng tên mesh để chọn profile hoặc mác thép.",not known)
    for key,code,reason in db.execute("SELECT PropertyKey,TypeKey,Reason FROM ClassMinimums ORDER BY 1").fetchall():
        label=db.execute("SELECT Label FROM PropertyDefinitions WHERE PropertyKey=?",(key,)).fetchone()[0]
        db.execute("""INSERT INTO InformationRequirements VALUES(?, 'AIR',?,'Technical',?,?,'Author',?,
             'Khi đổi mẫu hoặc có tài liệu',?,1,3,'TrainingBaseline','Type',?)""",
             ("AIR3:"+key,code,label,reason,"Có giá trị hợp lệ, đơn vị nếu áp dụng và nguồn truy vết",cfg["asOf"],key))


def stagger_delivery(db):
    # Every event in a scope shifts by the same cohort offset. Original CDE release dates are a later exchange cycle.
    for index,(scope,) in enumerate(db.execute("SELECT Id FROM WorkScopes ORDER BY Section,System").fetchall()):
        offset=-7*(index%8)
        for table,key,columns in (
            ("PlanningRecords","Scope",("Approved",)),("DesignPackages","Scope",("Approved",)),
            ("MaterialBatches","Scope",("Available",)),("WorkPackages","Id",("Started","Completed")),
            ("InstallationRecords","Work",("Installed",)),("QualityChecks","Work",("Checked",)),
            ("AcceptanceRecords","Work",("Accepted",)),("HandoverPackages","Work",("HandedOver",)),
            ("OperationalRecords","Work",("Commissioned",)),
        ):
            SET=",".join(f"{column}=date({column},?)" for column in columns)
            db.execute(f"UPDATE {table} SET {SET} WHERE {key}=?",(f"{offset} days",)*len(columns)+(scope,))
        db.execute("UPDATE LifecycleEvents SET Date=date(Date,?) WHERE Id=?",
                   (f"{offset} days","HANDOVER:"+scope))


def history(db,cfg):
    db.execute("""INSERT INTO InspectionReviews SELECT i.Id,'Accepted','reviewer',i.Performed,0 FROM Inspections i""")
    # Initial visit for previously sampled assets. Earlier visits never replace the latest approved one.
    initial=db.execute("""SELECT p.Asset,p.Method,p.Scope,min(i.Performed),m.ValueType
        FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id JOIN InspectionMethods m ON m.Id=p.Method
        GROUP BY p.Asset,p.Method,p.Scope,m.ValueType ORDER BY 3,2,1""").fetchall()
    from build_aim2_business import TECHNICAL
    for index,(asset,method,scope,latest,kind) in enumerate(initial):
        visit=days(latest,-94+(index%5)*4)
        plan="BASELINE:"+asset+":"+method
        db.execute("INSERT INTO InspectionPlans VALUES(?,?,?,?,?)",(plan,asset,method,scope,visit))
        record_inspection(db,plan,visit,"operator",TECHNICAL[method][3],"Normal","HISTORY3",reviewer="reviewer")
    # Exercise all detailed rail leaves for a first individual visit, organized by the two tracks and chainage.
    rails=db.execute("""SELECT a.AssetKey,s.Scope,a.Location,coalesce(a.StartM,0)
        FROM Assets a JOIN ScopeAssets s ON s.Asset=a.AssetKey WHERE a.TypeKey='TRK/Rail'
        AND NOT EXISTS(SELECT 1 FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id WHERE p.Asset=a.AssetKey)
        ORDER BY a.Location,a.StartM,a.AssetId""").fetchall()
    for asset,scope,side,start in rails:
        visit=days("2026-09-21",-((int(start)//36)%9)*3-(0 if side=="TR" else 8))
        plan="RAIL-SWEEP:"+asset
        db.execute("INSERT INTO InspectionPlans VALUES(?,?,?,?,?)",(plan,asset,"TRK/Rail",scope,visit))
        amount=round(0.15+((int(start)//20)%11)*0.035,3)
        record_inspection(db,plan,visit,"operator",amount,"Normal","HISTORY3","mm","reviewer")
    # Post-repair visit for completed orders; this is independent of sign-off and retains the prior defect.
    closed=db.execute("""SELECT p.Asset,p.Method,p.Scope,max(a.Date) FROM WorkOrders w
        JOIN MaintenancePlans mp ON mp.Id=w.Plan JOIN Defects d ON d.Id=mp.Defect
        JOIN Inspections i ON i.Id=d.Inspection JOIN InspectionPlans p ON p.Id=i.Plan
        JOIN AuditLogs a ON a.Entity=w.Id AND a.Action='verify'
        WHERE w.Status='Completed' GROUP BY p.Asset,p.Method,p.Scope""").fetchall()
    for asset,method,scope,verified in closed:
        due=days(verified,14)
        key="CONFIRM:"+asset+":"+method
        db.execute("INSERT INTO InspectionPlans VALUES(?,?,?,?,?)",(key,asset,method,scope,due))
        if due<=cfg["asOf"]:
            record_inspection(db,key,due,"operator",TECHNICAL[method][3],"Normal","HISTORY3",reviewer="reviewer")
    db.execute("""INSERT INTO ScopeInspections
        SELECT p.Scope,p.Method,max(i.Performed),count(DISTINCT p.Asset),
        (SELECT count(*) FROM ScopeAssets s JOIN Assets a ON a.AssetKey=s.Asset WHERE s.Scope=p.Scope AND a.TypeKey=m.TypeKey)
        FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id JOIN InspectionMethods m ON m.Id=p.Method
        GROUP BY p.Scope,p.Method""")


def documents(db,cfg):
    scopes=db.execute("SELECT Id,Section,System FROM WorkScopes ORDER BY 1").fetchall()
    for scope,section,system in scopes:
        installed,=db.execute("SELECT count(*) FROM InstallationAssets x JOIN InstallationRecords i ON i.Id=x.Installation "
                              "WHERE i.Work=?",(scope,)).fetchone()
        dates=db.execute("SELECT Approved,Completed,Accepted,HandedOver FROM DesignPackages d "
                         "JOIN WorkPackages w ON w.Design=d.Id JOIN AcceptanceRecords a ON a.Work=w.Id "
                         "JOIN HandoverPackages h ON h.Work=w.Id WHERE d.Scope=?",(scope,)).fetchone()
        measured,costs=db.execute("""SELECT count(*),(SELECT coalesce(sum(Amount),0) FROM CostRecords WHERE Scope=?)
          FROM Inspections i JOIN InspectionPlans p ON p.Id=i.Plan WHERE p.Scope=?""",(scope,scope)).fetchone()
        count,=db.execute("SELECT count(*) FROM ScopeAssets WHERE Scope=?",(scope,)).fetchone()
        entries=[
            ("EIR","Planning",dates[0],f"Theo dõi định danh, nguồn và báo cáo phạm vi {section} / {system}; có {count} hồ sơ."),
            ("SPEC","Design",dates[0],"Dùng cấu hình mẫu được gán theo catalog. Thông số chưa có hồ sơ phê duyệt mang trạng thái Chưa biết."),
            ("DESIGN","Design",dates[0],f"Rà soát phạm vi {scope}, cấu tạo và phối hợp với tuyến. Ngày trình {dates[0]}."),
            ("SUPPLY","Construction",dates[1],f"Các lô mô phỏng theo mẫu. Có {installed} cấu kiện liên kết tới lắp đặt."),
            ("ACCEPT","Construction",dates[2],f"Đối chiếu ngày hoàn thành {dates[1]} và ngày nghiệm thu bài tập {dates[2]}."),
            ("HANDOVER","Construction",dates[3],f"Bàn giao ngày {dates[3]} với tài liệu mẫu và nguồn dữ liệu chỉ phục vụ đào tạo."),
            ("INSPECT","Operation",cfg["asOf"],f"Có {measured} lượt kiểm tra cá thể. Kết quả không được áp sang cấu kiện chưa đo."),
            ("COST","Maintenance",cfg["asOf"],f"Chi phí ghi theo phiếu đã xác nhận trong kịch bản: {costs:,} VND."),
        ]
        orders=db.execute("""SELECT w.Id,w.Status,r.Result FROM WorkOrders w JOIN MaintenancePlans mp ON mp.Id=w.Plan
          JOIN Defects d ON d.Id=mp.Defect JOIN Inspections i ON i.Id=d.Inspection
          JOIN InspectionPlans p ON p.Id=i.Plan LEFT JOIN MaintenanceResults r ON r.WorkOrder=w.Id WHERE p.Scope=?
          ORDER BY w.Id LIMIT 3""",(scope,)).fetchall()
        for index,(_,state,result) in enumerate(orders):
            entries.append((f"WORK-{index+1}","Maintenance",cfg["asOf"],
                            "Phiếu từ hư hỏng quan sát. Trạng thái "+state+". "+(result or "Đang chờ kết quả.")))
        for kind,stage,issued,body in entries:
            key=f"{scope}:{kind}:3"
            db.execute("INSERT INTO Documents VALUES(?,?,?,?,?,'DOC3')",(key,scope,f"{kind} · {scope}",stage,issued))
            db.execute("INSERT INTO DocumentContents VALUES(?,1,'author',?,'DOC3')",
                       (key,"DỮ LIỆU ĐÀO TẠO · "+body))
            root,=db.execute("SELECT Asset FROM WorkScopes WHERE Id=?",(scope,)).fetchone()
            db.execute("INSERT INTO DocumentLinks VALUES(?,?)",(key,root))
            db.execute("INSERT INTO InformationContainers VALUES(?,?)",(key,key))
            db.execute("INSERT INTO ContainerRevisions VALUES(?,1,'author',?,'WIP',?)",(key,digest(body),issued))
            if kind in ("DESIGN","ACCEPT") and issued<cfg["asOf"]:
                state=transition(db,key,1,("WIP",issued,0),"Share","reviewer",issued)
                transition(db,key,1,state,"Publish","publisher",issued)


def create(path, source=V2):
    if path.exists():
        raise FileExistsError(path)
    with TemporaryDirectory(dir=path.parent) as work:
        first=Path(work)/path.name
        with closing(read_db(source)) as v2, closing(sqlite3.connect(first)) as db:
            if v2.execute("PRAGMA user_version").fetchone()[0]!=2:
                raise ValueError("CP02 is required")
            v2.backup(db)
            db.execute("PRAGMA foreign_keys=ON")
            db.executescript((HERE/"aim2_business_v3.sql").read_text(encoding="utf-8"))
            sid,config=db.execute("SELECT Id,Config FROM SimulationScenarios").fetchone()
            cfg=json.loads(config)
            cfg.update(rulesVersion=VERSION,measurementTrainingRanges={k:v for k,v in NUMERIC_RULES.items() if k!="TRK/Rail/Horizontal"},
                       scheduling="Scope cohort offsets, station reports and rail chainage sampling")
            db.execute("UPDATE SimulationScenarios SET RuleVersion=?,Config=?",(VERSION,json.dumps(cfg,sort_keys=True)))
            db.executemany("INSERT INTO GenerationRules VALUES(?,?,?,?)",(
                ("TECH3",sid,"aim2_technical_v3.tsv","Mẫu giả định và bao hình học tổng hợp theo lớp."),
                ("HISTORY3",sid,"aim2_technical_v2.json","Chuỗi kiểm theo nhóm và lý trình."),
                ("DOC3",sid,"SCENARIO","Tài liệu đào tạo có nội dung theo phạm vi.")))
            enrich_types(db,cfg)
            stagger_delivery(db)
            history(db,cfg)
            documents(db,cfg)
            db.commit()
            integrity(db)
        first.rename(path)


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination",type=Path,nargs="?",default=V3)
    args=parser.parse_args()
    create(args.destination.resolve())
    print(args.destination,sha256(args.destination))
