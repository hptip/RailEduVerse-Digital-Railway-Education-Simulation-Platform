"""Independent before/after regression probes against the accepted v2 dataset."""
import sqlite3
import unittest
from contextlib import closing

from aim2_workflow import advance_work, record_inspection, transition
from audit_aim2_registry import BACKUP, read_db


class ReviewRegressions(unittest.TestCase):
    def setUp(self):
        self.db=sqlite3.connect(":memory:")
        self.addCleanup(self.db.close)
        with closing(read_db(BACKUP/"AIM2_BusinessShadow_v2.sqlite")) as source:
            source.backup(self.db)
        self.db.execute("PRAGMA foreign_keys=ON")
        self.plan,self.visit,self.asset=self.db.execute("""SELECT p.Id,i.Performed,p.Asset FROM InspectionPlans p
             JOIN Inspections i ON i.Plan=p.Id WHERE p.Method='TRK/Rail' ORDER BY p.Id LIMIT 1""").fetchone()

    def current(self):
        return self.db.execute("SELECT Inspection FROM AssetPropertyEvidence WHERE Asset=?",(self.asset,)).fetchone()

    def test_RV01_negative_absolute_wear(self):
        with self.assertRaises(ValueError):
            record_inspection(self.db,self.plan,"2026-11-09","operator",-1.25,"Normal","INSPECTION")

    def test_RV02_backdated_history_preserves_current(self):
        before=self.current()
        inspection=record_inspection(self.db,self.plan,"2026-02-01","operator",0.2,"Normal","INSPECTION")
        self.assertIsNotNone(self.db.execute("SELECT Id FROM Inspections WHERE Id=?",(inspection,)).fetchone())
        self.assertEqual(self.current(),before)

    def test_RV03_future_work_assignment(self):
        work,rev=self.db.execute("SELECT Id,Revision FROM WorkOrders WHERE Status='Unassigned' LIMIT 1").fetchone()
        with self.assertRaises(ValueError):
            advance_work(self.db,work,"operator",rev,"assign","2099-01-01","REPAIR")

    def test_RV04_non_date_cde(self):
        cid,start,n=self.db.execute("""SELECT Container,Updated,(SELECT count(*) FROM Approvals a
           WHERE a.Container=r.Container AND a.Revision=r.Revision) FROM ContainerRevisions r WHERE State='WIP' LIMIT 1""").fetchone()
        with self.assertRaises(ValueError):
            transition(self.db,cid,1,("WIP",start,n),"Share","reviewer","zzzz")


if __name__=="__main__":
    unittest.main(verbosity=2)
