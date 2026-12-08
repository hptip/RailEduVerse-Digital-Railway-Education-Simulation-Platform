"""Apply AIM schema revision 1 to a new SQLite v4 candidate. Source remains read-only."""
from pathlib import Path
import hashlib,json,sqlite3,sys
from contextlib import closing

source, target = (Path(value).resolve() for value in sys.argv[1:3])
if source == target or target.exists():
    raise SystemExit("Choose a new database candidate path.")
target.parent.mkdir(parents=True, exist_ok=True)
sql = Path(__file__).with_name("001_aim_management.sql").read_text(encoding="utf-8")
protected = ("Assets","AssetAlias","AssetCounters","ModelBinding","GeometryMeasurements","PropertyValues")
def fingerprints(db):
    return {table: fingerprint(db.execute(f'SELECT * FROM "{table}" ORDER BY 1,2')) for table in protected}
def fingerprint(rows):
    digest = hashlib.sha256()
    for row in rows:
        digest.update(json.dumps(row,ensure_ascii=False).encode("utf8")+b"\n")
    return digest.hexdigest()

with closing(sqlite3.connect(source.as_uri()+"?mode=ro",uri=True)) as original, closing(sqlite3.connect(target)) as candidate:
    if original.execute("PRAGMA user_version").fetchone()[0] != 4:
        raise SystemExit("Expected SQLite v4.")
    original.backup(candidate)
    before = fingerprints(candidate)
    candidate.execute("PRAGMA foreign_keys=ON")
    try:
        candidate.executescript("BEGIN IMMEDIATE;\n"+sql)
        candidate.execute("INSERT INTO AimSchemaMigrations VALUES(1,strftime('%Y-%m-%dT%H:%M:%fZ','now'))")
        assert candidate.execute("PRAGMA quick_check").fetchall()==[("ok",)]
        assert candidate.execute("PRAGMA foreign_key_check").fetchall()==[]
        assert fingerprints(candidate)==before
        candidate.execute("SAVEPOINT test_part_key")
        candidate.execute("INSERT INTO ExchangePreviewJobs VALUES('test',(SELECT Id FROM Users LIMIT 1))")
        for part in ("part-a","part-b"):
            candidate.execute("INSERT INTO ExchangeStage(JobId,PartId,Sheet,RowNo,ColumnId,Decision) VALUES('test',?,'Sheet',4,'field','Pending')",(part,))
        assert candidate.execute("SELECT COUNT(*) FROM ExchangeStage").fetchone()==(2,)
        candidate.execute("ROLLBACK TO test_part_key")
        candidate.execute("RELEASE test_part_key")
        candidate.commit()
    except Exception:
        candidate.rollback()
        raise
with closing(sqlite3.connect(target.as_uri()+"?mode=ro",uri=True)) as reopened:
    assert fingerprints(reopened)==before
    assert reopened.execute("SELECT Version FROM AimSchemaMigrations").fetchone()==(1,)
    assert reopened.execute("SELECT COUNT(*) FROM ExchangeStage").fetchone()==(0,)
print(json.dumps(dict(schemaRevision=1,protectedHashes=before,multipartRowsInTest=2,rollbackStaging=True,reopen=True)))

