"""Prepare independent Unity fixtures and a Python oracle for CDE/inspection contracts."""
import json
import sqlite3
from contextlib import closing

from aim2_workflow import advance_work, open_work_order, record_inspection, review_inspection, transition
from audit_aim2_registry import BACKUP, ROOT, read_db
from build_aim2_v3 import V3


def main():
    folder=ROOT/"Temp"
    for name,source in (
        ("AIM2_CP03_Candidate.sqlite",V3),
        ("AIM2_CP03_Legacy.sqlite",BACKUP/"QuanLyVongDoiTaiSan.db"),
        ("AIM2_CP03_Unified.sqlite",BACKUP/"QuanLyVongDoiTaiSan.Unified.db"),
    ):
        target=folder/name
        if target.exists():
            raise FileExistsError(target)
        with closing(read_db(source)) as original, closing(sqlite3.connect(target)) as snapshot:
            original.backup(snapshot)
    with closing(read_db(V3)) as source, closing(sqlite3.connect(":memory:")) as db:
        source.backup(db)
        db.execute("PRAGMA foreign_keys=ON")
        stamp="2026-11-27"
        today="2026-12-01"
        ident="YTHL-D06-TRK-TL-RAI-000020"
        plan=db.execute("SELECT p.Id FROM InspectionPlans p JOIN Assets a ON a.AssetKey=p.Asset "
                        "WHERE a.AssetId=? ORDER BY p.Due DESC,p.Id LIMIT 1",(ident,)).fetchone()[0]
        visit=record_inspection(db,plan,stamp,"operator",1.25,"Defect","HISTORY3","mm")
        review_inspection(db,visit,"reviewer",0,today,"accept","Xác nhận trên ứng dụng đào tạo")
        work=open_work_order(db,visit,"operator",today,"2026-12-31")
        for revision,action,actor in ((0,"assign","operator"),(1,"repair","operator"),(2,"verify","reviewer")):
            advance_work(db,work,actor,revision,action,today,"REPAIR")
        cde="D06-TRK:COST:3"
        state=transition(db,cde,1,("WIP",today,0),"Share","reviewer",today)
        state=transition(db,cde,1,state,"Publish","publisher",today)
        doc=db.execute("SELECT State FROM ContainerRevisions WHERE Container=?",(cde,)).fetchone()[0]
        props=db.execute("SELECT NumericValue FROM Measurements WHERE Inspection=?",(visit,)).fetchone()[0]
        result=dict(Asset=ident,Plan=plan,Visit=visit,Work=work,WorkState="Completed",CDE=cde,CDESate=doc,Measurement=props)
        (folder/"AIM2_CP03_ContractExpected.json").write_text(json.dumps(result)+"\n",encoding="utf-8")
        print(json.dumps(result))


if __name__=="__main__":
    main()
