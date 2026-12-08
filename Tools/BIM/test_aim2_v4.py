"""v4 acceptance using the released data, not custom-field fixtures."""
import hashlib
import io
import json
import sqlite3
import tempfile
import unittest
from contextlib import closing
from pathlib import Path

import openpyxl

from aim2_excel_v3 import export, preview, apply
from aim2_workflow import add_inspection_plan, record_inspection, review_inspection, transition, write_document_revision
from audit_aim2_registry import BACKUP, REPORT, read_db
from aim2_logical import IDENTITY, logical_manifest, validate_release
from build_aim2_v4 import create, V4
import test_aim2_v3


class ReleaseV4Tests(test_aim2_v3.FullV3Tests):
    db_path=V4

    def test_S13_regeneration(self):
        with tempfile.TemporaryDirectory(dir=BACKUP) as temp:
            rebuilt=Path(temp)/"logical.sqlite"
            create(rebuilt)
            with closing(read_db(rebuilt)) as other:
                self.assertEqual(logical_manifest(self.db),logical_manifest(other))

    def test_S16_provenance(self):
        manifest=json.loads((REPORT/"CP04/V4_BASELINE_MANIFEST.json").read_text(encoding="utf-8"))
        validate_release(self.db_path,manifest)
        self.assertEqual(len(manifest["trustedIdentity"]["tables"]),len(IDENTITY))
        self.assertGreaterEqual(self.db.execute("SELECT count(*) FROM DesignAssumptions").fetchone()[0],30)
        self.assertEqual(self.db.execute("SELECT count(*) FROM DocumentRevisionBodies").fetchone()[0],185)

    def test_RV05_export_from_untouched_release(self):
        with self.write_copy() as cp:
            book=export(cp,"operator","D06-TRK","TRK/Rail","Technical")
            self.assertEqual(preview(cp,"operator",book)[1:],([],[]))
            sheet=openpyxl.load_workbook(io.BytesIO(book),read_only=True)["Cấu kiện"]
            self.assertEqual(sheet.max_row,670)
            self.assertEqual(sheet.max_column,3)

    def test_RV07_no_projection_edit(self):
        with self.write_copy() as cp:
            projection=cp.execute("SELECT PropertyKey FROM PropertyEditPolicy WHERE Mode='EVENT' LIMIT 1").fetchone()[0]
            with self.assertRaises(sqlite3.IntegrityError):
                cp.execute("INSERT INTO WorkbookFieldRules VALUES(?,'TRK/Rail','mm',0)",(projection,))

    def test_RV08_many_methods_one_asset(self):
        with self.write_copy() as cp:
            key=cp.execute("SELECT AssetKey FROM Assets WHERE TypeKey='TRK/Rail' ORDER BY AssetId LIMIT 1").fetchone()[0]
            plan=add_inspection_plan(cp,key,"TRK/Rail/Horizontal","operator","2027-01-05")
            new=record_inspection(cp,plan,"2026-11-29","operator",0.37,"Normal","HORIZONTAL4","mm")
            review_inspection(cp,new,"reviewer",0,"2026-12-01","accept","Đã đối chiếu")
            self.assertEqual(cp.execute("SELECT count(*) FROM AssetPropertyEvidence WHERE Asset=?",(key,)).fetchone()[0],2)
            with self.assertRaises(ValueError):
                add_inspection_plan(cp,key,"SBG/Drain","operator","2027-01-05")

    def test_RV10_document_revisions_are_immutable(self):
        with self.write_copy() as cp:
            doc,rev=write_document_revision(cp,"D06-TRK","author","2026-12-01","Phiếu thử","Bản số một")
            shared=transition(cp,doc,rev,("WIP","2026-12-01",0),"Share","reviewer","2026-12-01")
            transition(cp,doc,rev,shared,"Publish","publisher","2026-12-01")
            _,new=write_document_revision(cp,"D06-TRK","author","2026-12-01","Phiếu thử","Bản số hai",
                                          container=doc,expected=rev)
            self.assertEqual(new,2)
            original=cp.execute("SELECT Body FROM DocumentRevisionBodies WHERE Container=? AND Revision=?",
                                (doc,rev)).fetchone()[0]
            self.assertEqual(original,"Bản số một")
            with self.assertRaises(sqlite3.IntegrityError):
                cp.execute("UPDATE DocumentRevisionBodies SET Body='overwritten' WHERE Container=? AND Revision=1",(doc,))

    def test_RV11_actor_wrong_role_or_not_independent(self):
        with self.write_copy() as cp:
            day="2026-12-01"
            with self.assertRaises(PermissionError):
                write_document_revision(cp,"D06-TRK","operator",day,"Test","Nội dung")
            doc,rev=write_document_revision(cp,"D06-TRK","author",day,"Test","Nội dung")
            shared=transition(cp,doc,rev,("WIP",day,0),"Share","reviewer",day)
            cp.execute("INSERT INTO Responsibilities VALUES('reviewer','D06','Publisher')")
            cp.commit()
            with self.assertRaises(PermissionError):
                transition(cp,doc,rev,shared,"Publish","reviewer",day)


if __name__=="__main__":
    unittest.main(verbosity=2)
