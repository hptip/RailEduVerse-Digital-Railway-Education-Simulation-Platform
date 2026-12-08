"""Full-candidate business, data and offline workbook acceptance."""
import datetime as dt
import hashlib
import io
import sqlite3
import tempfile
import unittest
from contextlib import closing
from pathlib import Path

import openpyxl

from aim2_excel_v3 import apply, export, field_impact, load_cells, preview, rollback, set_field
from aim2_workflow import advance_work, execute_replacement, measurement, record_cost, record_inspection, review_inspection
from audit_aim2_registry import BACKUP, read_db, sha256
from build_aim2_business import days
from build_aim2_v3 import create, V3
from aim2_logical import logical_manifest
import test_aim2_business as baseline_suite
from validate_aim2_business import validate


class FullV3Tests(baseline_suite.TrainingTests):
    db_path=V3

    def test_S13_regeneration(self):
        with tempfile.TemporaryDirectory(dir=BACKUP) as folder:
            other=Path(folder)/"full.sqlite"
            create(other)
            with closing(read_db(other)) as regenerated:
                self.assertEqual(logical_manifest(self.db),logical_manifest(regenerated))

    def test_S16_provenance(self):
        count,_=validate(self.db,False)
        self.assertEqual(count,49208)
        for sql in (
            """SELECT count(*) FROM AssetTypes x WHERE NOT EXISTS (SELECT 1 FROM TypeFactProvenance p
                 WHERE p.AssetTypeKey=x.AssetTypeKey AND p.Category='SIMULATED')""",
            """SELECT count(*) FROM AssetClasses c WHERE NOT EXISTS(SELECT 1 FROM ClassMinimums k WHERE k.TypeKey=c.TypeKey)""",
            """SELECT count(*) FROM AssetPropertyEvidence e JOIN Inspections i ON i.Id=e.Inspection
                 JOIN InspectionPlans p ON p.Id=i.Plan WHERE EXISTS(SELECT 1 FROM Inspections j
                 JOIN InspectionPlans q ON q.Id=j.Plan JOIN InspectionReviews r ON r.Inspection=j.Id
                 WHERE q.Asset=p.Asset AND q.Method=p.Method AND r.State='Accepted' AND j.Performed>i.Performed)""",
            """SELECT count(*) FROM ScopeInspections s WHERE s.Inspected>s.Population""",
        ):
            self.assertEqual(self.db.execute(sql).fetchone()[0],0,sql)
        self.assertGreater(self.db.execute("SELECT count(*) FROM DocumentContents").fetchone()[0],150)
        self.assertGreater(self.db.execute("SELECT count(DISTINCT Installed) FROM InstallationRecords").fetchone()[0],1)
        self.assertEqual(self.db.execute("""SELECT count(DISTINCT p.Asset) FROM InspectionPlans p
            JOIN Inspections i ON i.Plan=p.Id WHERE p.Method='TRK/Rail'""").fetchone()[0],668)

    def test_negative_inputs(self):
        self.assertEqual(measurement("OCL/Contact","Number","mm",-2,"Watch","mm"),(None,-2,None))
        with self.write_copy() as db:
            p=db.execute("SELECT Id FROM InspectionPlans WHERE Method='TRK/Rail' ORDER BY Id LIMIT 1").fetchone()[0]
            before=db.execute("SELECT count(*) FROM Inspections").fetchone()[0]
            for value,grade,unit in ((float("nan"),"Normal","mm"),(float("inf"),"Defect","mm"),
                                     (0.25,"Normal","cm"),(7.5,"Normal","mm"),(False,"Normal","mm")):
                with self.assertRaises(ValueError):
                    record_inspection(db,p,"2026-11-15","operator",value,grade,"INSPECTION",unit)
            self.assertEqual(db.execute("SELECT count(*) FROM Inspections").fetchone()[0],before)
            for who,stamp in (("operator","2099-01-01"),("operator","2026-2-19"),("author","2026-11-11")):
                w=db.execute("SELECT Id,Revision FROM WorkOrders WHERE Status='Unassigned' LIMIT 1").fetchone()
                with self.assertRaises((ValueError,PermissionError)):
                    advance_work(db,w[0],who,w[1],"assign",stamp,"REPAIR")
            replacement=db.execute("SELECT Id FROM ReplacementRecords LIMIT 1").fetchone()[0]
            with self.assertRaises(ValueError):
                execute_replacement(db,replacement,"reviewer","9999-01-01")
            done=db.execute("SELECT Id FROM WorkOrders WHERE Status='Completed' LIMIT 1").fetchone()[0]
            with self.assertRaises(ValueError):
                record_cost(db,done,"publisher","2026-11-22",-10)
            with self.assertRaises(PermissionError):
                record_cost(db,done,"operator","2026-11-22",50000)
            with self.assertRaises(sqlite3.IntegrityError):
                db.execute("UPDATE ModelBinding SET Binding='bad' WHERE AssetKey IN (SELECT AssetKey FROM Assets LIMIT 1)")

    def test_inspection_review_projection(self):
        with self.write_copy() as db:
            plan,asset=db.execute("SELECT Id,Asset FROM InspectionPlans WHERE Method='TRK/Rail' LIMIT 1").fetchone()
            old=db.execute("""SELECT e.Inspection FROM AssetPropertyEvidence e JOIN Inspections i ON i.Id=e.Inspection
                JOIN InspectionPlans p ON p.Id=i.Plan WHERE e.Asset=? AND p.Method='TRK/Rail'""",(asset,)).fetchone()[0]
            id=record_inspection(db,plan,"2026-11-04","operator",0.7,"Watch","INSPECTION","mm")
            def current():
                return db.execute("""SELECT e.Inspection,v.NumberValue FROM AssetPropertyEvidence e
                    JOIN PropertyValues v ON v.OwnerKey=e.Asset AND v.PropertyKey=e.Property
                    JOIN Inspections i ON i.Id=e.Inspection JOIN InspectionPlans p ON p.Id=i.Plan
                    WHERE e.Asset=? AND p.Method='TRK/Rail'""",(asset,)).fetchone()
            self.assertEqual(current()[0],old)
            with self.assertRaises(PermissionError):
                review_inspection(db,id,"operator",0,"2026-11-05","accept","Review")
            review_inspection(db,id,"reviewer",0,"2026-11-05","accept","Review")
            self.assertEqual(current(),(id,0.7))
            review_inspection(db,id,"reviewer",1,"2026-11-06","correct","Corrected reading",0.3,"Normal","mm")
            self.assertEqual(current(),(id,0.3))
            with self.assertRaises(ValueError):
                review_inspection(db,id,"reviewer",1,"2026-11-06","void","Stale")
            review_inspection(db,id,"reviewer",2,"2026-11-07","void","Unusable sensor reading")
            self.assertEqual(current()[0],old)
            self.assertEqual(db.execute("SELECT count(*) FROM InspectionAmendments WHERE Inspection=?",(id,)).fetchone()[0],3)

    def set_fixture(self,db):
        num=set_field(db,"publisher","2026-12-01",code="TRK/Rail",label="Giá trị tra kiểm",unit="mm",kind="Number")
        boolean=set_field(db,"publisher","2026-12-01",code="TRK/Rail",label="Có ghi chú",kind="Boolean")
        stamp=set_field(db,"publisher","2026-12-01",code="TRK/Rail",label="Ngày kiểm hồ sơ",kind="Date")
        scope,a,b=db.execute("""SELECT s.Scope,min(a.AssetId),max(a.AssetId) FROM ScopeAssets s JOIN Assets a
          ON a.AssetKey=s.Asset WHERE a.TypeKey='TRK/Rail' GROUP BY s.Scope LIMIT 1""").fetchone()
        content=export(db,"operator",scope,"TRK/Rail","Technical")
        return content,(num,boolean,stamp),a,b,scope

    def edited(self,blob,updates,reorder=False):
        book=openpyxl.load_workbook(io.BytesIO(blob))
        sheet=book["Cấu kiện"]
        positions={c.value:c.column for c in sheet[1]}
        for i,field,value in updates:
            sheet.cell(i,positions[field],value)
        if reorder:
            for i in range(1,sheet.max_row+1):
                a,b=sheet.cell(i,2),sheet.cell(i,3)
                a.value,b.value=b.value,a.value
        buffer=io.BytesIO()
        book.save(buffer)
        return buffer.getvalue()

    def test_xlsx_native_roundtrip_reorder_and_rollback(self):
        with self.write_copy() as db:
            file,fields,a,b,scope=self.set_fixture(db)
            self.assertEqual(preview(db,"operator",file)[1:],([],[]))
            changed=self.edited(file,[(3,fields[0],0),(3,fields[1],False),(3,fields[2],dt.date(2026,11,30))],True)
            sha=hashlib.sha256(changed).hexdigest()
            token,diff,errors=preview(db,"operator",changed)
            self.assertEqual((len(diff),errors),(3,[]))
            self.assertEqual(apply(db,"operator","2026-12-01",changed,sha),3)
            self.assertEqual(apply(db,"operator","2026-12-01",changed,sha),0)
            for kind,expected in enumerate((0.0,False,"2026-11-30")):
                key=db.execute("SELECT AssetKey FROM Assets WHERE AssetId=?",(a,)).fetchone()[0]
                self.assertEqual(load_cells(db,key,fields[kind]),("Known",expected,0))
            batch=db.execute("SELECT Id FROM ImportJobs WHERE Snapshot=?",(token,)).fetchone()[0]
            self.assertEqual(rollback(db,"operator","2026-12-01",batch),3)
            self.assertEqual(load_cells(db,key,fields[0]),("Unknown",None,1))

    def test_xlsx_conflict_and_invalid_workbook(self):
        with self.write_copy() as db:
            orig,fields,a,b,scope=self.set_fixture(db)
            first=self.edited(orig,[(3,fields[0],10)])
            competing=self.edited(orig,[(3,fields[0],11)])
            formula=self.edited(orig,[(3,fields[0],"=1+1")])
            self.assertTrue(preview(db,"operator",formula)[2])
            with self.assertRaises(ValueError):
                preview(db,"reviewer",orig)
            apply(db,"operator","2026-12-01",first,hashlib.sha256(first).hexdigest())
            self.assertTrue(preview(db,"operator",competing)[2])
            with self.assertRaises(ValueError):
                apply(db,"operator","2026-12-01",competing,hashlib.sha256(competing).hexdigest())
            self.assertEqual(field_impact(db,fields[0]),("TRK/Rail",668,1))
            set_field(db,"publisher","2026-12-01",field=fields[0],action="rename",label="Quan sát bên trái")
            with self.assertRaises(ValueError):
                preview(db,"operator",orig)
            with self.assertRaises(ValueError):
                set_field(db,"publisher","2026-12-01",field=fields[0],action="scope",code="TRK/Sleeper")
            for action,retired in (("retire",1),("restore",0)):
                set_field(db,"publisher","2026-12-01",field=fields[0],action=action)
                self.assertEqual(db.execute("SELECT Retired FROM PropertyDefinitions WHERE PropertyKey=?",(fields[0],)).fetchone()[0],retired)


if __name__=="__main__":
    unittest.main(verbosity=2)
