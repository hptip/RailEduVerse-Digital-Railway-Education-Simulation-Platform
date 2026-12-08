"""Read-only model/catalog reconciliation and local backup for AIM 2.0."""
import csv
import hashlib
import json
import re
import sqlite3
from collections import Counter
from contextlib import closing
from itertools import chain, zip_longest
from pathlib import Path

import build_unified_seed as seed


ROOT = seed.ROOT
REPORT = ROOT / "Documentation/AIM2_Rebuild"
BACKUP = ROOT / "Backups/AIM2_Local"
UNIFIED = "QuanLyVongDoiTaiSan.Unified.db"
CATALOGS = {
    "rail": "Assets/ProjectLopHoc/Generated/RailwayLifecycleBim/Catalog.asset",
    "infra": "Assets/ProjectLopHoc/Generated/InfrastructureProduction/InfrastructureCatalog.asset",
    "bridge": "Assets/ExternalBIM/SO201Extended/Finalization/Placed/SO201_SevenSpan_Catalog.asset",
}


def read_db(path):
    connection = sqlite3.connect(path.resolve().as_uri() + "?mode=ro", uri=True)
    connection.row_factory = sqlite3.Row
    return connection


def integrity(db):
    if [tuple(row) for row in db.execute("PRAGMA integrity_check")] != [("ok",)]:
        raise ValueError("SQLite integrity_check failed")
    if db.execute("PRAGMA foreign_key_check").fetchone() is not None:
        raise ValueError("SQLite foreign_key_check failed")


def sha256(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def backup():
    BACKUP.mkdir(parents=True, exist_ok=True)
    (BACKUP / ".gitignore").write_text("*\n!.gitignore\n", encoding="utf-8")
    manifest_path = BACKUP / "manifest.json"
    if manifest_path.exists():
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        for entry in manifest:
            if sha256(ROOT / entry["backup"]) != entry["sha256"]:
                raise ValueError("Backup fingerprint mismatch")
        return manifest
    manifest = []
    for name in ("QuanLyVongDoiTaiSan.db", UNIFIED):
        source = ROOT / "UserData" / name
        output = BACKUP / name
        if output.exists():
            raise FileExistsError(output)
        with closing(read_db(source)) as live, closing(sqlite3.connect(output)) as copy:
            live.backup(copy)
            integrity(copy)
        manifest.append(dict(source=source.relative_to(ROOT).as_posix(),
                             backup=output.relative_to(ROOT).as_posix(),
                             bytes=output.stat().st_size, sha256=sha256(output)))
    manifest_path.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    return manifest


def export_csv(filename, rows, headers=None):
    iterator = iter(rows)
    first = next(iterator, None)
    columns = headers or list(dict(first))
    with (REPORT / filename).open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=columns)
        writer.writeheader()
        if first is not None:
            writer.writerow(dict(first))
            writer.writerows(map(dict, iterator))


def catalog_records(path):
    data = (ROOT / path).read_text(encoding="utf-8-sig")
    results = {}
    for entry in re.split(r"(?m)^  - globalId: ", data)[1:]:
        record = dict(re.findall(r"(?m)^    (\w+):[ \t]*(.*)$", entry))
        identity = record["assetId"].strip()
        if identity:
            if identity in results:
                raise ValueError("Duplicate catalog occurrence: " + identity)
            results[identity] = {**record, "occurrence": entry.splitlines()[0]}
    return results


def reconcile(db):
    rows = seed.registry_rows()
    expected = {seed.stable_key(row["InternalKey"]): row for row in rows}
    actual = list(db.execute("SELECT * FROM Assets ORDER BY AssetId"))
    if len(expected) != len(actual):
        raise ValueError("Runtime registry asset count differs from verified inventory")
    bindings = {r["AssetKey"]: r for r in db.execute("SELECT * FROM ModelBinding")}
    if len(bindings) != len(actual) or db.execute("SELECT count(*) FROM ModelBinding").fetchone()[0] != len(actual):
        raise ValueError("Expected a single baseline binding per registry entry")
    bridge = catalog_records(CATALOGS["bridge"])
    infra = catalog_records(CATALOGS["infra"])
    rail_text = (ROOT / CATALOGS["rail"]).read_text(encoding="utf-8-sig")
    rail_parts, rail_blocks = rail_text.split("\n  blocks:", 1)
    parts = set(re.findall(r"(?m)^  - key: (C\d+)$", rail_parts))
    rail_blocks, rail_segments = rail_blocks.split("\n  segments:", 1)
    blocks = set(re.findall(r"(?m)^  - id: (Z021-\S+)$", rail_blocks))
    segments = set(re.findall(r"(?m)^  - id: (Z021-\S+)$", rail_segments))
    inventory = Counter()
    legacy_catalog_ids = {"bridge": set(), "infra": set()}
    rail_seen = set()
    for row in actual:
        key = row["AssetKey"]
        item = expected[key]
        parent = seed.stable_key(item["ParentInventoryKey"]) if item["ParentInventoryKey"] else None
        binding = bindings[key]
        if (row["AssetId"], row["ParentKey"], binding["Binding"], binding["Source"]) != (
            item["NewAssetID"], parent, item["ModelBinding"], item["Source"]
        ):
            raise ValueError("Identity, parent or model binding mismatch: " + row["AssetId"])
        if row["Level"] != "Physical":
            continue
        source = Path(binding["Source"]).as_posix()
        alias = row["LegacyId"]
        if source == CATALOGS["rail"]:
            block, part = alias.rsplit("-", 1)
            if part not in parts or block not in blocks or (block, part) in rail_seen:
                raise ValueError("Missing or duplicate rail placement: " + alias)
            rail_seen.add((block, part))
            inventory["rail"] += 1
        else:
            group = "bridge" if source == CATALOGS["bridge"] else "infra"
            catalog = bridge if group == "bridge" else infra
            if source != CATALOGS[group] or alias not in catalog or alias in legacy_catalog_ids[group]:
                raise ValueError("Missing or duplicate catalog placement: " + alias)
            legacy_catalog_ids[group].add(alias)
            inventory[group] += 1
    if len(rail_seen) != len(parts) * len(blocks):
        raise ValueError("Incomplete rail catalog coverage")
    if {r["InternalKey"].rsplit(":", 1)[-1] for r in actual if r["Level"] == "RailSegment"} != segments:
        raise ValueError("Rail segment registry differs from catalog")
    if any(set(records) != legacy_catalog_ids[name] for name, records in (("bridge",bridge),("infra",infra))):
        raise ValueError("Unregistered catalog occurrence")
    occurrences = [record["occurrence"] for record in bridge.values()]
    if len(occurrences) != len(set(occurrences)):
        raise ValueError("Bridge occurrence identifiers are not unique")
    if db.execute("SELECT count(*) FROM Assets a LEFT JOIN AssetAlias x "
                  "ON x.AssetKey=a.AssetKey AND x.Namespace='Legacy' AND x.Alias=a.LegacyId "
                  "WHERE a.LegacyId IS NOT NULL AND x.AssetKey IS NULL").fetchone()[0]:
        raise ValueError("Missing legacy alias")
    return rows, actual, inventory, len(blocks), len(parts), bridge


def export_report(db):
    rows, actual, inventory, blocks, parts, bridge = reconcile(db)
    export_csv("ASSET_REGISTRY.csv", actual)
    export_csv("MODEL_INVENTORY.csv", rows)
    export_csv("ASSET_CLASS_INVENTORY.csv", db.execute(
        "SELECT TypeKey,TypeCode,Level,System,count(*) AS Occurrences FROM Assets GROUP BY 1,2,3,4 ORDER BY 1,3"))
    export_csv("ASSET_MODEL_BINDINGS.csv", db.execute(
        "SELECT a.AssetId,b.* FROM ModelBinding b JOIN Assets a USING(AssetKey) ORDER BY a.AssetId"))
    export_csv("SO201_OCCURRENCE_PROVENANCE.csv", (
        dict(LegacyAssetId=key, Occurrence=record["occurrence"], SourceGlobalId=record["sourceGlobalId"])
        for key, record in sorted(bridge.items())))
    export_csv("GEOMETRY_PROPERTIES.csv", (
        dict(AssetKey=key, Measurement=measurement, Extent=value, Unit="mm",
             Provenance="MODEL_MEASURED", Method="Serialized catalog bounds")
        for key, measurement, value in chain(seed.geometrical_values(rows),
            seed.geometry_cells(seed.structure_geometry(rows)))))
    (REPORT / "ASSET_HIERARCHY.json").write_text(json.dumps({
        row["AssetKey"]: row["ParentKey"] for row in actual
    }, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
    sections = dict(db.execute("SELECT Section,count(*) FROM Assets WHERE Level='Physical' GROUP BY 1").fetchall())
    zones = db.execute("SELECT DISTINCT Zone FROM AssetCoverage ORDER BY 1").fetchall()
    return dict(assets=len(actual), physical=sum(inventory.values()), byCatalog=dict(inventory),
                classes=db.execute("SELECT count(DISTINCT TypeKey) FROM Assets").fetchone()[0],
                leafClasses=db.execute("SELECT count(DISTINCT TypeKey) FROM Assets WHERE Level='Physical'").fetchone()[0],
                bySection=sections, railBlocks=blocks, partsPerBlock=parts, zones=[row[0] for row in zones],
                registryHash=db.execute("SELECT RegistryHash FROM Dataset").fetchone()[0])


def main():
    REPORT.mkdir(parents=True, exist_ok=True)
    manifest = backup()
    (REPORT / "BACKUP_MANIFEST.json").write_text(json.dumps(manifest, indent=2)+"\n", encoding="utf-8")
    with closing(read_db(BACKUP / UNIFIED)) as source, closing(read_db(ROOT / "UserData" / UNIFIED)) as live:
        if any(saved != current for saved, current in zip_longest(source.iterdump(), live.iterdump())):
            raise ValueError("Registry source changed after backup; obtain a new reviewed checkpoint")
        summary = export_report(source)
    (REPORT / "REGISTRY_CHECK.json").write_text(json.dumps(summary,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(summary))


if __name__ == "__main__":
    main()
