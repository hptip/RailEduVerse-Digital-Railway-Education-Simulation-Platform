"""AIM 2.0 checkpoint validation with the actual project identity snapshot."""
import csv
import json
import sqlite3
import tempfile
import unittest
from contextlib import closing
from pathlib import Path

from audit_aim2_registry import BACKUP, REPORT, UNIFIED, integrity, read_db
from build_aim2_shadow import initialize, verify


class ShadowTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.temp = tempfile.TemporaryDirectory(dir=BACKUP)
        cls.candidate = Path(cls.temp.name) / "test.sqlite"
        with closing(sqlite3.connect(cls.candidate.as_uri(), uri=True)) as db:
            db.execute("PRAGMA foreign_keys=ON")
            initialize(db)

    @classmethod
    def tearDownClass(cls):
        cls.temp.cleanup()

    def test_exact_registry_and_no_legacy_payload(self):
        with closing(read_db(self.candidate)) as db:
            counts = verify(db)
            self.assertEqual(counts["Assets"], 49208)
            self.assertEqual(counts["ModelBinding"], counts["Assets"])
            self.assertEqual(counts["PropertyValues"], 0)
            self.assertEqual(counts["GeometryMeasurements"], 143298)
            self.assertIsNone(db.execute("SELECT name FROM sqlite_master WHERE name IN "
                                         "('AssetValues','AssetHistory','Definitions')").fetchone())

    def test_editor_occurrence_evidence(self):
        evidence = REPORT / "Unity_Editor_Occurrences.json"
        if not evidence.exists():
            self.skipTest("Capture Unity Editor occurrence evidence first")
        result = json.loads(evidence.read_text(encoding="utf-8-sig"))["result"]
        with (REPORT / "SO201_OCCURRENCE_PROVENANCE.csv").open(encoding="utf-8-sig") as stream:
            occurrences = [row["Occurrence"] for row in csv.DictReader(stream)]
        self.assertCountEqual(result["occurrenceIds"], occurrences)
        self.assertEqual(result["segments"], 34)
        self.assertEqual({row["side"]: row["count"] for row in result["railBlocks"]}, {"TR":167, "TL":167})
        for key in ("missingBridgeRenderer","missingDetailMesh","missingBlockOverview"):
            self.assertEqual(result[key], 0)

    def test_typed_values_and_rollback(self):
        with closing(sqlite3.connect(self.candidate.as_uri(), uri=True)) as db:
            db.execute("PRAGMA foreign_keys=ON")
            key, = db.execute("SELECT AssetKey FROM Assets WHERE Level='Physical' ORDER BY AssetId LIMIT 1").fetchone()
            with db:
                db.execute("INSERT INTO PropertyDefinitions VALUES ('number','Số','Technical','Number','mm',0,0)")
                db.execute("INSERT INTO PropertyDefinitions VALUES ('bool','Có','Operation','Boolean',NULL,0,0)")
                db.execute("INSERT INTO PropertyValues VALUES (?,'number','Number','Known',NULL,0,NULL,'SIMULATED',1)",(key,))
                db.execute("INSERT INTO PropertyValues VALUES (?,'bool','Boolean','Known',NULL,NULL,0,'SIMULATED',1)",(key,))
            with self.assertRaises(sqlite3.IntegrityError), db:
                db.execute("UPDATE PropertyValues SET NumberValue=1 WHERE PropertyKey='number'")
                db.execute("UPDATE PropertyValues SET BoolValue=2 WHERE PropertyKey='bool'")
        with closing(read_db(self.candidate)) as db:
            self.assertEqual([tuple(row) for row in db.execute(
                "SELECT NumberValue,BoolValue FROM PropertyValues ORDER BY PropertyKey")], [(None,0),(0.0,None)])

    def test_sqlite_restore(self):
        restore = Path(self.temp.name) / "restored.sqlite"
        with closing(read_db(BACKUP / UNIFIED)) as source, closing(sqlite3.connect(restore)) as db:
            source.backup(db)
            integrity(db)
            self.assertEqual(db.execute("SELECT count(*) FROM Assets").fetchone()[0], 49208)
            self.assertEqual(db.execute("SELECT count(*) FROM AssetValues").fetchone()[0], 143299)
            self.assertEqual(db.execute("SELECT RegistryHash FROM Dataset").fetchone(),
                             tuple(source.execute("SELECT RegistryHash FROM Dataset").fetchone()))


if __name__ == "__main__":
    unittest.main(verbosity=2)
