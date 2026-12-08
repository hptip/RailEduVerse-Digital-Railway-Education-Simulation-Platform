"""Initialize an identity-only AIM schema from the verified backup."""
import csv
import json
import sqlite3
from contextlib import closing
from pathlib import Path
from tempfile import TemporaryDirectory

from audit_aim2_registry import BACKUP, REPORT, UNIFIED, integrity, read_db, sha256

SCHEMA = Path(__file__).with_name("aim2_schema.sql")
IDENTITY = ("Assets", "AssetAlias", "AssetCounters", "AssetCoverage", "ModelBinding", "AssetRelations")


def initialize(shadow):
    with open(SCHEMA, encoding="utf-8") as stream:
        shadow.executescript(stream.read())
    shadow.execute("ATTACH DATABASE ? AS baseline",
                   ((BACKUP / UNIFIED).resolve().as_uri() + "?mode=ro",))
    with shadow:
        shadow.execute("INSERT INTO RegistrySnapshot SELECT Id,RegistryHash FROM baseline.Dataset")
        shadow.execute("INSERT INTO AssetClasses SELECT DISTINCT TypeKey,System,TypeCode FROM baseline.Assets")
        for table in IDENTITY:
            shadow.execute(f"INSERT INTO main.{table} SELECT * FROM baseline.{table}")
        with (REPORT / "GEOMETRY_PROPERTIES.csv").open(encoding="utf-8-sig", newline="") as stream:
            shadow.executemany("INSERT INTO GeometryMeasurements VALUES(?,?,?,?)", (
                (r["AssetKey"], r["Measurement"][-1], float(r["Extent"]), r["Method"])
                for r in csv.DictReader(stream)))
    shadow.execute("DETACH DATABASE baseline")


def verify(shadow):
    integrity(shadow)
    if shadow.execute("PRAGMA user_version").fetchone()[0] != 1:
        raise ValueError("Unexpected AIM schema version")
    shadow.execute("ATTACH DATABASE ? AS baseline",
                   ((BACKUP / UNIFIED).resolve().as_uri() + "?mode=ro",))
    results = {}
    for table in IDENTITY:
        for first,second in (("main","baseline"),("baseline","main")):
            statement = f"SELECT * FROM {first}.{table} EXCEPT SELECT * FROM {second}.{table}"
            if shadow.execute(statement).fetchone() is not None:
                raise ValueError("AIM registry differs from checkpoint: " + table)
        results[table] = shadow.execute(f"SELECT count(*) FROM main.{table}").fetchone()[0]
    shadow.execute("DETACH DATABASE baseline")
    for table in ("GeometryMeasurements","PropertyValues","AssetTypes"):
        results[table] = shadow.execute(f"SELECT count(*) FROM {table}").fetchone()[0]
    return results


def main():
    destination = BACKUP / "AIM2_IdentityShadow_v1.sqlite"
    if not destination.exists():
        with TemporaryDirectory(dir=BACKUP) as stage:
            candidate = Path(stage) / destination.name
            with closing(sqlite3.connect(candidate.resolve().as_uri(), uri=True)) as shadow:
                shadow.execute("PRAGMA foreign_keys=ON")
                initialize(shadow)
                verify(shadow)
            candidate.rename(destination)
    with closing(read_db(destination)) as shadow:
        results = verify(shadow)
    results["sha256"] = sha256(destination)
    (REPORT / "SHADOW_CHECK.json").write_text(json.dumps(results,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(results))


if __name__ == "__main__":
    main()
