"""Canonical schema and logical data checks, independent of SQLite page layout."""
import hashlib
import json
import sqlite3
from contextlib import closing
from pathlib import Path

from audit_aim2_registry import integrity, read_db


IDENTITY = ("Assets","AssetAlias","AssetCounters","AssetCoverage","ModelBinding",
            "AssetRelations","GeometryMeasurements","RegistrySnapshot")


def table_hash(db,table):
    quoted='"'+table.replace('"','""')+'"'
    cols=len(db.execute(f"PRAGMA table_info({quoted})").fetchall())
    order=",".join(str(i) for i in range(1,cols+1))
    hash=hashlib.sha256()
    count=0
    for row in db.execute(f"SELECT * FROM {quoted} ORDER BY {order}"):
        # Preserve SQLite storage types, exact binary floats, and Unicode.
        normalized=[{"real":v.hex()} if type(v) is float else {"blob":v.hex()} if isinstance(v,bytes) else v for v in row]
        hash.update(json.dumps(normalized,ensure_ascii=False,separators=(",",":"),allow_nan=False).encode("utf-8")+b"\n")
        count+=1
    return {"rows":count,"sha256":hash.hexdigest()}


def logical_manifest(db,tables=None):
    entries=db.execute("""SELECT type,name,tbl_name,sql FROM sqlite_schema WHERE name NOT LIKE 'sqlite_%'
        AND sql IS NOT NULL ORDER BY type,name""").fetchall()
    data={name:table_hash(db,name) for kind,name,_,_ in entries
          if kind=="table" and (tables is None or name in tables)}
    schema=[list(row) for row in entries if tables is None or row[2] in tables]
    return {"algorithm":"aim2-logical-v1; indexed column order; UTF-8 JSON record per line; IEEE double hex; all timestamps exact",
            "schemaSha256":hashlib.sha256(json.dumps(schema,ensure_ascii=False,separators=(",",":")).encode()).hexdigest(),
            "tables":data}


def validate_release(path,manifest):
    with closing(read_db(path)) as db:
        integrity(db)
        if db.execute("SELECT RegistryHash FROM RegistrySnapshot").fetchone()[0]!=manifest["registry"]:
            raise ValueError("Registry fingerprint mismatch")
        if logical_manifest(db,IDENTITY)["tables"]!=manifest["trustedIdentity"]["tables"]:
            raise ValueError("Identity tables differ from the reviewed v3 baseline")
        if logical_manifest(db)!=manifest["logical"]:
            raise ValueError("Release schema or data does not match the logical manifest")


if __name__=="__main__":
    import argparse
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("database",type=Path)
    parser.add_argument("manifest",type=Path)
    args=parser.parse_args()
    validate_release(args.database,json.loads(args.manifest.read_text(encoding="utf-8")))
    print("SQLite integrity, registry, identity tables and full logical manifest match.")
