"""Stage a safe Editor-only v2 snapshot and exercise an independent inspection workflow."""
import json
import sqlite3
from contextlib import closing

from aim2_workflow import advance_work, open_work_order, record_inspection
from audit_aim2_registry import BACKUP, REPORT, ROOT, integrity, read_db
from build_aim2_business import days


def main():
    source = BACKUP / "AIM2_BusinessShadow_v2.sqlite"
    candidate = ROOT / "Temp/AIM2_CP02_BusinessProbe.sqlite"
    if candidate.exists():
        raise FileExistsError(candidate)
    with closing(read_db(source)) as original, closing(sqlite3.connect(candidate)) as db:
        original.backup(db)
        db.execute("PRAGMA foreign_keys=ON")
        plan, asset, old_visit = db.execute(
            "SELECT p.Id,a.AssetId,i.Performed FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id "
            "JOIN Assets a ON a.AssetKey=p.Asset WHERE p.Method='TRK/Rail' ORDER BY a.AssetId LIMIT 1").fetchone()
        visit = days(old_visit,10)
        defect = record_inspection(db,plan,visit,"operator",1.25,"Defect","INSPECTION")
        work = open_work_order(db,defect,"operator",days(visit,1),days(visit,12))
        rev = advance_work(db,work,"operator",0,"assign",days(visit,2),"REPAIR")
        rev = advance_work(db,work,"operator",rev,"repair",days(visit,3),"REPAIR")
        advance_work(db,work,"reviewer",rev,"verify",days(visit,4),"REPAIR")
        integrity(db)
    info=dict(asset=asset,work=work,visit=visit,value=1.25,file=str(candidate))
    (REPORT/"CP02_EditorWorkflow.json").write_text(json.dumps(info,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(info))


if __name__=="__main__":
    main()
