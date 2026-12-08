"""Executable acceptance cases S01–S16 using the generated training dataset."""
import json
import sqlite3
import sys
import tempfile
import unittest
from contextlib import closing, contextmanager
from pathlib import Path

from aim2_workflow import advance_scenario_clock, advance_work, execute_replacement, open_work_order, record_inspection, transition
from audit_aim2_registry import BACKUP, integrity, read_db
from build_aim2_business import HERE, create, days, settings
from validate_aim2_business import validate


class TrainingTests(unittest.TestCase):
    db_path = BACKUP / "AIM2_BusinessPilot_v2.sqlite"

    def setUp(self):
        self.db=read_db(self.db_path)
        self.addCleanup(self.db.close)
        self.asof,self.visit=self.db.execute(
            "SELECT AsOf,json_extract(Config,'$.inspection') FROM SimulationScenarios").fetchone()

    @contextmanager
    def write_copy(self):
        with closing(sqlite3.connect(":memory:")) as copy:
            self.db.backup(copy)
            copy.execute("PRAGMA foreign_keys=ON")
            yield copy

    def test_S01_rail_delivery(self):
        row=self.db.execute("""SELECT b.Available,i.Installed,q.Checked,a.Accepted,h.HandedOver,o.Commissioned
          FROM Assets t JOIN InstallationAssets x ON x.Asset=t.AssetKey JOIN InstallationRecords i ON i.Id=x.Installation
          JOIN MaterialBatches b ON b.Id=i.Batch JOIN QualityChecks q ON q.Work=i.Work
          JOIN AcceptanceRecords a ON a.Work=i.Work JOIN HandoverPackages h ON h.Work=i.Work
          JOIN OperationalRecords o ON o.Work=i.Work WHERE t.TypeKey='TRK/Rail' LIMIT 1""").fetchone()
        self.assertEqual(sorted(set(row)),list(row))

    def test_S02_rail_inspection_to_work(self):
        with self.write_copy() as db:
            plan=db.execute("SELECT Id FROM InspectionPlans WHERE Method='TRK/Rail' ORDER BY Id LIMIT 1").fetchone()[0]
            new_visit=days(self.visit,10)
            defect=record_inspection(db,plan,new_visit,"operator",1.25,"Defect","INSPECTION",reviewer="reviewer")
            work=open_work_order(db,defect,"operator",days(new_visit,1),days(new_visit,12))
            for rev,action,person in ((0,"assign","operator"),(1,"repair","operator"),(2,"verify","reviewer")):
                advance_work(db,work,person,rev,action,days(new_visit,rev+2),"REPAIR")
            self.assertEqual(db.execute("SELECT Status FROM Defects WHERE Id=?",(defect,)).fetchone()[0],"Resolved")
            self.assertIsNotNone(db.execute("SELECT 1 FROM LifecycleEvents WHERE Id=?",("REPAIR:"+work,)).fetchone())

    def check_method(self, code, expected):
        row=self.db.execute("""SELECT m.ValueType,d.Id,w.Id,p.Scope FROM InspectionMethods m
         JOIN InspectionPlans p ON p.Method=m.Id JOIN Inspections i ON i.Plan=p.Id
         JOIN Defects d ON d.Inspection=i.Id JOIN MaintenancePlans mp ON mp.Defect=d.Id
         JOIN WorkOrders w ON w.Plan=mp.Id WHERE m.Id=? LIMIT 1""",(code,)).fetchone()
        self.assertIsNotNone(row)
        self.assertEqual(row[0],expected)
        self.assertTrue(row[1] and row[2] and row[3])

    def test_S03_bridge(self):
        self.check_method("BRG/IfcBeam","Number")

    def test_S04_tunnel(self):
        self.check_method("TUN/Lining","Boolean")

    def test_S05_overhead(self):
        self.check_method("OCL/Contact","Number")

    def test_S06_subgrade(self):
        self.check_method("SBG/Drain","Boolean")

    def test_S07_station_facilities(self):
        names=self.db.execute("""SELECT a.AssetId FROM Assets a JOIN ScopeAssets s ON s.Asset=a.AssetKey
          JOIN HandoverPackages h ON h.Work=s.Scope WHERE a.TypeKey='STA/Station' ORDER BY a.AssetId""").fetchall()
        self.assertEqual([n[0] for n in names],["YTHL-D00-STA-BE-STA-000001","YTHL-D00-STA-EN-STA-000001"])

    def test_S08_replacement_preserves_binding(self):
        with self.write_copy() as db:
            key,old,stock,date=db.execute("""SELECT r.Id,r.OldAsset,r.NewStockRef,k.Available FROM ReplacementRecords r
                JOIN ReplacementStock k ON k.Id=r.NewStockRef LIMIT 1""").fetchone()
            with self.assertRaises(ValueError):
                execute_replacement(db,key,"reviewer",days(date,-1))
            advance_scenario_clock(db,"publisher",date)
            execute_replacement(db,key,"reviewer",date)
            self.assertEqual(db.execute("SELECT Retired,NewStockRef FROM OperationalAssets WHERE AssetKey=?",
                                        (old,)).fetchone(),(1,stock))
            self.assertEqual(db.execute("SELECT Retired FROM Assets WHERE AssetKey=?",(old,)).fetchone(),(0,))
            self.assertEqual(db.execute("SELECT count(*) FROM ModelBinding WHERE AssetKey=?",(old,)).fetchone(),(1,))
            with self.assertRaises(sqlite3.IntegrityError):
                db.execute("UPDATE Assets SET Retired=1 WHERE AssetKey=?",(old,))

    def test_S09_cost_no_duplicates(self):
        with self.write_copy() as db:
            row=db.execute("SELECT * FROM CostRecords LIMIT 1").fetchone()
            self.assertIsNotNone(row)
            with self.assertRaises(sqlite3.IntegrityError):
                db.execute("INSERT INTO CostRecords VALUES(?,?,?)",row)

    def test_S10_cde_history(self):
        with self.write_copy() as db:
            cid,date=db.execute("SELECT Container,Updated FROM ContainerRevisions WHERE State='WIP' "
                                "AND Container NOT IN (SELECT Container FROM Approvals) LIMIT 1").fetchone()
            state=("WIP",date,0)
            for index,(action,actor) in enumerate((("Share","reviewer"),("Publish","publisher"),("Archive","publisher")),1):
                state=transition(db,cid,1,state,action,actor,days(date,index))
            self.assertEqual(state[0],"Archive")
            self.assertEqual(db.execute("SELECT count(*) FROM Approvals WHERE Container=?",(cid,)).fetchone()[0],3)

    def test_S11_wrong_permissions_and_state(self):
        with self.write_copy() as db:
            cid,date=db.execute("SELECT Container,Updated FROM ContainerRevisions WHERE State='WIP' "
                                "AND Container NOT IN (SELECT Container FROM Approvals) LIMIT 1").fetchone()
            with self.assertRaises(PermissionError):
                transition(db,cid,1,("WIP",date,0),"Share","author",date)
            with self.assertRaises(ValueError):
                transition(db,cid,1,("WIP",date,0),"Publish","publisher",date)

    def test_S12_conflict_and_rollback(self):
        with self.write_copy() as db:
            cid,date=db.execute("SELECT Container,Updated FROM ContainerRevisions WHERE State='WIP' "
                                "AND Container NOT IN (SELECT Container FROM Approvals) LIMIT 1").fetchone()
            stale=("WIP",date,0)
            state=transition(db,cid,1,stale,"Share","reviewer",date)
            transition(db,cid,1,state,"Return","reviewer",date,"Rà soát phạm vi")
            with self.assertRaises(ValueError):
                transition(db,cid,1,stale,"Share","reviewer",date)
            plan=db.execute("SELECT Id FROM InspectionPlans WHERE Method='TRK/Rail' LIMIT 1").fetchone()[0]
            before=db.execute("SELECT count(*) FROM Inspections").fetchone()[0]
            with self.assertRaises(sqlite3.IntegrityError):
                record_inspection(db,plan,days(self.visit,15),"operator",0,"BadStatus","INSPECTION")
            self.assertEqual(db.execute("SELECT count(*) FROM Inspections").fetchone()[0],before)

    def test_S13_regeneration(self):
        with tempfile.TemporaryDirectory(dir=BACKUP) as folder:
            other=Path(folder)/"pilot.sqlite"
            create(other,settings(HERE/"aim2_scenario_v2.json"),True)
            # Compare logical rows, independent of SQLite page layout.
            with closing(read_db(other)) as rebuilt:
                for table, in self.db.execute("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'"):
                    cols=len(self.db.execute(f"PRAGMA table_info({table})").fetchall())
                    select=f"SELECT * FROM {table} ORDER BY "+",".join(map(str,range(1,cols+1)))
                    self.assertEqual([tuple(row) for row in rebuilt.execute(select)],
                                     [tuple(row) for row in self.db.execute(select)],table)

    def test_S14_backup_restore(self):
        with tempfile.TemporaryDirectory(dir=BACKUP) as folder, closing(sqlite3.connect(Path(folder)/"restore.sqlite")) as restored:
            self.db.backup(restored)
            integrity(restored)
            self.assertEqual(tuple(self.db.execute("SELECT RegistryHash FROM RegistrySnapshot").fetchone()),
                             restored.execute("SELECT RegistryHash FROM RegistrySnapshot").fetchone())
            self.assertEqual(self.db.execute("SELECT count(*) FROM WorkOrders").fetchone()[0],
                             restored.execute("SELECT count(*) FROM WorkOrders").fetchone()[0])

    def test_S15_typed_states(self):
        with self.write_copy() as db:
            p,k,kind=db.execute("SELECT PropertyKey,OwnerKey,ValueType FROM PropertyValues WHERE ValueType='Boolean' LIMIT 1").fetchone()
            for state in ("Unknown","NotApplicable","NotYetDue"):
                db.execute("UPDATE PropertyValues SET State=?,BoolValue=NULL WHERE OwnerKey=? AND PropertyKey=?",(state,k,p))
                self.assertEqual(db.execute("SELECT State,BoolValue FROM PropertyValues WHERE OwnerKey=? AND PropertyKey=?",
                                            (k,p)).fetchone(),(state,None))
            db.execute("UPDATE PropertyValues SET State='Known',BoolValue=0 WHERE OwnerKey=? AND PropertyKey=?",(k,p))
            self.assertEqual(db.execute("SELECT BoolValue FROM PropertyValues WHERE OwnerKey=? AND PropertyKey=?",
                                        (k,p)).fetchone(),(0,))
            with self.assertRaises(sqlite3.IntegrityError):
                db.execute("UPDATE PropertyValues SET State='Unknown' WHERE OwnerKey=? AND PropertyKey=?",(k,p))
            a,b=db.execute("SELECT OwnerKey,PropertyKey FROM PropertyValues WHERE ValueType='Number' LIMIT 1").fetchone()
            db.execute("UPDATE PropertyValues SET NumberValue=0 WHERE OwnerKey=? AND PropertyKey=?",(a,b))
            self.assertEqual(db.execute("SELECT NumberValue FROM PropertyValues WHERE OwnerKey=? AND PropertyKey=?",
                                        (a,b)).fetchone(),(0.0,))

    def test_S16_provenance(self):
        count,_=validate(self.db,True)
        self.assertGreater(count,57)
        self.assertGreater(self.db.execute("SELECT count(*) FROM AssetPropertyEvidence").fetchone()[0],0)


if __name__=="__main__":
    if len(sys.argv)>1:
        TrainingTests.db_path=Path(sys.argv.pop(1)).resolve()
    unittest.main(verbosity=2)
