"""Build the immutable Unity BIM seed from the reviewed inventory and field mapping."""
import argparse
import collections
from contextlib import closing
import csv
import gzip
import hashlib
import re
import sqlite3
import tempfile
from pathlib import Path
from unified_profile_catalog import extend_profiles, merge_research_profiles
from vietnamese_asset_names import vietnamese_name

ROOT = Path(__file__).resolve().parents[2]
DOC = ROOT / "Documentation"
ASSETS = ROOT / "Assets"
STRUCTURE_CATALOGS = {
    "InfrastructureCatalog.asset": "TS.Bound",
    "SO201_SevenSpan_Catalog.asset": "TS.CatalogBound",
}
ID_FORMAT = re.compile(r"YTHL-D\d{2}-[A-Z]{3}-[A-Z0-9]{2}-[A-Z]{3}-\d{6}\Z")
STAGES = ("Technical", "Planning", "Design", "Construction", "Operation", "Maintenance", "Upgrade")
SCHEMA = """
PRAGMA foreign_keys=ON;
CREATE TABLE Dataset(Id INTEGER PRIMARY KEY CHECK(Id=1), SchemaVersion INTEGER NOT NULL,
  RegistryHash TEXT NOT NULL, Revision INTEGER NOT NULL CHECK(Revision>=0));
CREATE TABLE Assets(AssetKey TEXT PRIMARY KEY, AssetId TEXT NOT NULL UNIQUE CHECK(length(AssetId)=26),
  ParentKey TEXT REFERENCES Assets(AssetKey) DEFERRABLE INITIALLY DEFERRED,
  InternalKey TEXT NOT NULL UNIQUE, LegacyId TEXT, DisplayName TEXT NOT NULL,
  Level TEXT NOT NULL, TypeKey TEXT NOT NULL, TypeCode TEXT NOT NULL, Section TEXT NOT NULL,
  System TEXT NOT NULL, Location TEXT NOT NULL, StartM REAL, EndM REAL, Retired INTEGER NOT NULL DEFAULT 0);
CREATE UNIQUE INDEX AssetLegacy ON Assets(LegacyId) WHERE LegacyId IS NOT NULL;
CREATE INDEX AssetParent ON Assets(ParentKey);
CREATE INDEX AssetType ON Assets(TypeKey, AssetId);
CREATE TABLE AssetAlias(Namespace TEXT NOT NULL, Alias TEXT NOT NULL, AssetKey TEXT NOT NULL REFERENCES Assets,
  PRIMARY KEY(Namespace,Alias)) WITHOUT ROWID;
CREATE TABLE AssetCounters(Prefix TEXT PRIMARY KEY, IssuedSequence INTEGER NOT NULL CHECK(IssuedSequence BETWEEN 1 AND 999999));
CREATE TABLE AssetCoverage(AssetKey TEXT NOT NULL REFERENCES Assets, Zone TEXT NOT NULL,
  PRIMARY KEY(AssetKey,Zone)) WITHOUT ROWID;
CREATE TABLE ModelBinding(AssetKey TEXT NOT NULL REFERENCES Assets, Representation TEXT NOT NULL,
  Binding TEXT NOT NULL, OwnerZone TEXT, VisualZone TEXT, Source TEXT,
  PRIMARY KEY(AssetKey,Representation)) WITHOUT ROWID;
CREATE TABLE AssetRelations(SubjectKey TEXT REFERENCES Assets, Relation TEXT, ObjectKey TEXT REFERENCES Assets,
  PRIMARY KEY(SubjectKey,Relation,ObjectKey)) WITHOUT ROWID;
CREATE TABLE Definitions(FieldKey TEXT PRIMARY KEY, Stage TEXT NOT NULL, Label TEXT NOT NULL,
  ValueType TEXT NOT NULL CHECK(ValueType IN ('Text','Number','Boolean','Date','Enum','Reference')),
  Unit TEXT NOT NULL, Meaning TEXT NOT NULL, ReadOnly INTEGER NOT NULL, Choices TEXT NOT NULL);
CREATE TABLE Applicability(TypeKey TEXT NOT NULL, FieldKey TEXT NOT NULL REFERENCES Definitions,
  PRIMARY KEY(TypeKey,FieldKey)) WITHOUT ROWID;
CREATE TABLE AssetValues(AssetKey TEXT NOT NULL REFERENCES Assets, FieldKey TEXT NOT NULL REFERENCES Definitions,
  State INTEGER NOT NULL CHECK(State BETWEEN 0 AND 2), EntryLabel TEXT,
  TextValue TEXT, NumberValue REAL, BoolValue INTEGER CHECK(BoolValue IS NULL OR BoolValue IN (0,1)),
  UpdatedRevision INTEGER NOT NULL,
  CHECK((State=2 AND ((TextValue IS NOT NULL)+(NumberValue IS NOT NULL)+(BoolValue IS NOT NULL))=1)
     OR (State<>2 AND TextValue IS NULL AND NumberValue IS NULL AND BoolValue IS NULL)),
  PRIMARY KEY(AssetKey,FieldKey)) WITHOUT ROWID;
CREATE TABLE AssetHistory(EventID TEXT PRIMARY KEY, AssetKey TEXT NOT NULL REFERENCES Assets,
  Stage TEXT NOT NULL, EventType TEXT NOT NULL, DateISO TEXT NOT NULL, Description TEXT NOT NULL,
  Result TEXT NOT NULL, Document TEXT NOT NULL, Notes TEXT NOT NULL,
  SourceSystem TEXT, LegacyEventID TEXT, Revision INTEGER NOT NULL,
  UNIQUE(SourceSystem,LegacyEventID));
CREATE INDEX HistoryByAsset ON AssetHistory(AssetKey,DateISO);
CREATE TABLE ExportSnapshots(ExportId TEXT PRIMARY KEY, Revision INTEGER NOT NULL,
  RegistryHash TEXT NOT NULL, CreatedUtc TEXT NOT NULL);
CREATE TABLE ExportSnapshotCells(ExportId TEXT NOT NULL REFERENCES ExportSnapshots,
  AssetKey TEXT NOT NULL REFERENCES Assets, FieldKey TEXT NOT NULL, State INTEGER NOT NULL, Value TEXT,
  PRIMARY KEY(ExportId,AssetKey,FieldKey)) WITHOUT ROWID;
CREATE TABLE ExportSnapshotColumns(ExportId TEXT NOT NULL REFERENCES ExportSnapshots,
  SheetKey TEXT NOT NULL, FieldKey TEXT NOT NULL, PRIMARY KEY(ExportId,SheetKey,FieldKey)) WITHOUT ROWID;
CREATE TABLE ImportRevisions(Revision INTEGER PRIMARY KEY, ExportId TEXT REFERENCES ExportSnapshots,
  Source TEXT NOT NULL, CreatedUtc TEXT NOT NULL);
CREATE TABLE ImportChanges(Revision INTEGER NOT NULL REFERENCES ImportRevisions,
  AssetKey TEXT NOT NULL REFERENCES Assets, FieldKey TEXT NOT NULL, BeforeState INTEGER NOT NULL,
  BeforeValue TEXT, AfterState INTEGER NOT NULL, AfterValue TEXT, PRIMARY KEY(Revision,AssetKey,FieldKey));
"""

def read_csv(path):
    with path.open(encoding="utf-8-sig", newline="") as source:
        return list(csv.DictReader(source))

def stable_key(internal):
    return hashlib.sha256(("UTTVR/YTHL/asset/v1/" + internal).encode()).hexdigest()[:32]

def type_key(row):
    return row["System"] + "/" + row["Type"]

def registry_rows():
    rows = read_csv(DOC / "BIM_Asset_Inventory.csv")
    for row in rows:
        if row["Level"] == "FacilityCandidate":
            position = {"station:Start": "BE", "station:End": "EN"}[row["InternalKey"]]
            global_id = re.search(r"GlobalObjectId_V1-2-[\da-f]{32}-\d+-0", row["ModelBinding"])
            if global_id is None:
                raise ValueError("Missing verified station binding: " + row["InternalKey"])
            row.update(Location=position, Level="Facility", ProfileStatus="REGISTERED_FACILITY",
                       NewAssetID=f"YTHL-D00-STA-{position}-STA-000001")
    route = ASSETS / "ProjectLopHoc/Scenes/YenTuHaLongXanh.unity"
    segments = re.findall(r"(?m)^  - zoneId: (Zone_\d+)\r?\n    startChainage: ([\d.]+)\r?\n    endChainage: ([\d.]+)\r?\n    scenePath: (.+)$", route.read_text(encoding="utf-8-sig"))
    if len(segments) != 17 or any(not (ROOT / item[3].strip()).is_file() for item in segments):
        raise ValueError("The production route registry no longer matches the reviewed 17-zone baseline.")
    route_scope = "|".join(item[0] for item in segments)
    zone_text = {z: (ROOT/path.strip()).read_text(encoding="utf-8-sig") for z,_,_,path in segments}
    ocl_scope = "|".join(z for z,s in zone_text.items() if "m_Name: OCL_" in s or 'm_Name: "OCL_' in s)
    existing = {r["InternalKey"]: r for r in rows}
    root = existing["route:YTH"]
    root.update(ScopeZones=route_scope, ChainageStart_m=segments[0][1], ChainageEnd_m=segments[-1][2])
    supplemental = [
        ("system:route:TRK", "Hệ đường ray toàn tuyến", "TRK", route_scope,
         "RailwayMicroChunkData/324 mesh references across 162 chunks; verified route domain", segments[0][1], segments[-1][2]),
        ("system:route:OCL", "Hệ điện tiếp xúc toàn tuyến", "OCL", ocl_scope,
         "RuntimeZones OCL_Continuous and audited Detailed catalog; coverage varies by zone", "", ""),
        ("system:route:RDW", "Đường giao thông phụ trợ có hình học", "RDW",
         "|".join(z for z,s in zone_text.items() if "m_Name: RoadChunk_" in s),
         "RuntimeZones/RoadChunk geometry; individual roads not assigned", "", ""),
    ]
    for key, name, system, coverage, binding, start, end in supplemental:
        if not coverage:
            raise ValueError("Missing geometry coverage: " + key)
        if key in existing:
            continue
        rows.append(dict(InternalKey=key, LegacyAssetID="", Name=name, Level="System", Type="System", TypeCode="SYS",
                         Section="D00", System=system, Location="00", ParentInventoryKey="route:YTH", SourceParentKey="",
                         NewParentID="YTHL-D00-GEN-00-RTE-000001", Zone="", OwnerZone="", ChainageStart_m=start,
                         ChainageEnd_m=end, ModelBinding=binding, Source=str(route.relative_to(ROOT)),
                         ProfileStatus="REGISTERED_SYSTEM", NewAssetID=f"YTHL-D00-{system}-00-SYS-000001", ScopeZones=coverage))
    validate_registry(rows)
    return rows

def validate_registry(rows):
    keys = {row["InternalKey"] for row in rows}
    ids = {row["NewAssetID"] for row in rows}
    if len(keys) != len(rows) or len(ids) != len(rows) or any(not ID_FORMAT.fullmatch(i) or i.endswith("-000000") for i in ids):
        raise ValueError("Duplicate or invalid allocated ID.")
    parents = {row["InternalKey"]: row["ParentInventoryKey"] for row in rows}
    for key in keys:
        seen = {key}
        parent = parents[key]
        while parent:
            if parent in seen or parent not in parents:
                raise ValueError("Missing or cyclic parent: " + key)
            seen.add(parent)
            parent = parents[parent]

TEMPLATE_SELECTORS = {
    "RTE_Tuyen": ("GEN/Route",), "SEC_DoanTuyen": ("GEN/Section",), "TRK_HeThong": ("TRK/System",),
    "BRG_CongTrinh": ("BRG/Facility",), "TUN_CongTrinh": ("TUN/Facility",),
    "OCL_HeThong": ("OCL/System",), "SBG_HeThong": ("SBG/System",), "STA_CongTrinh": ("STA/Station",),
    "TRK_CumLapRap": ("TRK/Assembly",), "TRK_ThanhRay": ("TRK/Rail",), "TRK_KepRay": ("TRK/Fastener",),
    "TRK_TamDem": ("TRK/Pad",), "TRK_BuLong": ("TRK/Bolt",), "TRK_TaVet": ("TRK/Sleeper",),
    "BRG_DamCau": ("BRG/IfcBeam",), "BRG_TruCau": ("BRG/IfcColumn",), "TUN_VoHam": ("TUN/Lining",),
    "OCL_CotDien": ("OCL/Mast",), "SBG_TuongChan": ("SBG/Wall",),
}

def definitions(registry, expanded=True):
    definitions = {}
    applicability = set()
    types = {type_key(row) for row in registry}
    for row in read_csv(DOC / "BIM_Data_Mapping.csv"):
        source = row["Source"]
        if source.startswith("Workbook AIM"):
            selectors = TEMPLATE_SELECTORS.get(row["AppliesTo"], ())
        elif source.startswith("Đề xuất"):
            selectors = (row["AppliesTo"],)
        else:
            continue
        selectors = set(selectors) & types
        if not selectors:
            continue
        stage, key = row["TargetStage"], row["TargetFieldKey"]
        if stage not in STAGES or key == "TS.ModelBinding":
            continue
        unit = row["CanonicalUnit"]
        value_type = row["DataType"]
        if key in ("TK.Length", "TK.Width", "TK.Thickness", "TS.ModelLength"):
            unit = "mm"
        if key == "QH.DesignLife":
            unit = "năm"
        if key == "BT.Interval":
            unit = "tháng"
        if key == "VH.Condition":
            value_type = "Enum"
        choices = "Tốt|Đạt|Theo dõi|Cần sửa|Ngừng sử dụng" if key == "VH.Condition" else ""
        if value_type not in ("Text", "Number", "Boolean", "Date", "Enum", "Reference"):
            raise ValueError(f"Unrecognized data type {value_type} for {key}")
        value = (key, stage, row["LabelVI"], value_type, unit, row["Reason"],
                 int(key in ("TS.ModelLength", "TS.RouteLength", "TS.BeamAxialLength")), choices)
        previous = definitions.setdefault(key, value)
        if previous[3:5] != value[3:5]:
            raise ValueError(f"Definition requires reconciliation: {key} {previous[3:5]} vs {value[3:5]}")
        for selector in selectors:
            applicability.add((selector, key))
    route_default = ("QH.Function", "Planning", "Chức năng", "Text", "",
                     "Công năng của phạm vi tài sản.", 0, "")
    definitions.setdefault(route_default[0], route_default)
    for type_ in types - {t for t, _ in applicability}:
        applicability.add((type_, route_default[0]))
    dimensional = [
        ("TS.BoundX", "Bao mô hình theo trục X", "Đo từ local Bounds, quy đổi m sang mm.", "mm"),
        ("TS.BoundY", "Bao mô hình theo trục Y", "Đo từ local Bounds, quy đổi m sang mm.", "mm"),
        ("TS.BoundZ", "Bao mô hình theo trục Z", "Đo từ local Bounds, quy đổi m sang mm.", "mm"),
    ]
    for key,label,why,unit in dimensional:
        definitions[key]=(key,"Technical",label,"Number",unit,why,1,"")
        applicability.update((type_key(r),key) for r in registry if r["Level"]=="Physical" and r["System"]=="TRK")
    if expanded:
        for axis in "XYZ":
            key = "TS.CatalogBound"+axis
            definitions[key] = (key, "Technical", f"Bao hình học SO 201 theo trục {axis}", "Number", "mm",
                                "Bao theo trục đã lưu trong SO201_SevenSpan_Catalog. Không phải kích thước thiết kế.", 1, "")
            for row in registry:
                if row["Level"] != "Physical":
                    continue
                prefix = STRUCTURE_CATALOGS.get(Path(row["Source"]).name)
                if prefix:
                    applicability.add((type_key(row), prefix+axis))
        merge_research_profiles(read_csv(DOC / "Railway_BIM_Attribute_Dictionary.csv"), types, definitions, applicability)
        extend_profiles(types, definitions, applicability)
        for type_ in types:
            stages = {definitions[key][1] for owner, key in applicability if owner == type_}
            if set(STAGES) != stages:
                raise ValueError(f"Profile incomplete: {type_}, missing {set(STAGES) - stages}")
    return definitions.values(), sorted(applicability)

def geometrical_values(registry):
    # Source Bounds on the 99 canonical rail meshes in the model local coordinate system.
    asset = ASSETS / "ProjectLopHoc/Generated/RailwayLifecycleBim/Catalog.asset"
    data = asset.read_text(encoding="utf-8-sig").split("\n  blocks:")[0]
    bounds = {}
    for part in re.split(r"(?m)^  - key: ", data)[1:]:
        key = part.splitlines()[0]
        match = re.search(r"m_Extent: \{x: ([\d.eE+-]+), y: ([\d.eE+-]+), z: ([\d.eE+-]+)\}", part)
        if match:
            bounds[key] = tuple(round(2000 * float(s), 6) for s in match.groups())
    if len(bounds) != 99:
        raise ValueError("Canonical rail part bounds did not match the audited registry.")
    for row in registry:
        if row["Level"] == "Physical" and row["System"] == "TRK":
            part = row["LegacyAssetID"].rsplit("-",1)[-1]
            for axis,value in zip("XYZ", bounds[part]):
                yield stable_key(row["InternalKey"]), "TS.Bound"+axis, value

def structure_geometry(registry):
    catalogs = {}
    pattern = re.compile(r"modeledBounds: \{x: ([\d.eE+-]+), y: ([\d.eE+-]+), z: ([\d.eE+-]+)\}")
    for row in registry:
        source = Path(row["Source"])
        prefix = STRUCTURE_CATALOGS.get(source.name)
        if row["Level"] != "Physical" or not prefix:
            continue
        if source not in catalogs:
            records = (ROOT/source).read_text(encoding="utf-8-sig")
            bounds = {}
            for entry in re.split(r"(?m)^  - globalId:", records)[1:]:
                identity = re.search(r"(?m)^    assetId: (\S+)$", entry)
                match = pattern.search(entry)
                if not identity or not match:
                    continue
                key = identity.group(1)
                if key in bounds:
                    raise ValueError(f"Duplicate asset in geometry catalog: {key}")
                bounds[key] = tuple(round(float(v)*1000, 6) for v in match.groups())
            catalogs[source] = bounds
        shape = catalogs[source].get(row["LegacyAssetID"])
        if shape is None or min(shape) < 0 or not any(shape):
            raise ValueError(f"Missing measured bounds: {row['LegacyAssetID']}")
        yield stable_key(row["InternalKey"]), prefix, *shape


def geometry_cells(structures):
    for key, prefix, *shape in structures:
        for axis, value in zip("XYZ", shape):
            yield key, prefix+axis, value


def create_database(destination, registry):
    defs, used = definitions(registry)
    digest=hashlib.sha256("\n".join(sorted("|".join((r["InternalKey"],r["NewAssetID"],r["ParentInventoryKey"],r["ModelBinding"])) for r in registry)).encode()).hexdigest()
    with closing(sqlite3.connect(destination)) as db:
        db.executescript(SCHEMA)
        with db:
            db.execute("INSERT INTO Dataset VALUES(1,3,?,0)",(digest,))
            counters=collections.defaultdict(int)
            for row in sorted(registry,key=lambda r:r["NewAssetID"]):
                token = stable_key(row["InternalKey"])
                parent = stable_key(row["ParentInventoryKey"]) if row["ParentInventoryKey"] else None
                asset_id = row["NewAssetID"]
                db.execute("INSERT INTO Assets VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,0)", (
                    token,asset_id,parent,row["InternalKey"],row["LegacyAssetID"] or None,vietnamese_name(row),row["Level"],
                    type_key(row),row["TypeCode"],row["Section"],row["System"],row["Location"],
                    float(row["ChainageStart_m"]) if row["ChainageStart_m"] else None,
                    float(row["ChainageEnd_m"]) if row["ChainageEnd_m"] else None))
                if row["LegacyAssetID"]:
                    db.execute("INSERT INTO AssetAlias VALUES('Legacy',?,?)",(row["LegacyAssetID"],token))
                db.executemany("INSERT INTO AssetCoverage VALUES(?,?)",(
                    (token,z) for z in sorted(set(row["ScopeZones"].split("|"))) if z))
                visual_zone = row["Zone"]
                if visual_zone == "Zone_015" and any(
                    "Tunnel_C056_Pilot · "+label in row["ModelBinding"] for label in ("Lining joint", "Portal face concrete")):
                    visual_zone = "Zone_016"
                db.execute("INSERT INTO ModelBinding VALUES(?,?,?,?,?,?)",(
                    token,"Occurrence" if row["Level"]=="Physical" else "Scope",row["ModelBinding"],row["OwnerZone"],visual_zone,row["Source"]))
                prefix,sequence = asset_id.rsplit("-",1)
                counters[prefix] = max(counters[prefix],int(sequence))
            db.executemany("INSERT INTO AssetCounters VALUES(?,?)",counters.items())
            db.executemany("INSERT INTO Definitions VALUES(?,?,?,?,?,?,?,?)",defs)
            db.executemany("INSERT INTO Applicability VALUES(?,?)",used)
            db.executemany("INSERT INTO AssetValues VALUES(?,?,2,NULL,NULL,?,NULL,0)",geometrical_values(registry))
            db.executemany("INSERT INTO AssetValues VALUES(?,?,2,NULL,NULL,?,NULL,0)",
                           geometry_cells(structure_geometry(registry)))
            route=next(r for r in registry if r["InternalKey"]=="route:YTH")
            db.execute("INSERT INTO AssetValues VALUES(?,?,2,NULL,NULL,?,NULL,0)",(
                stable_key(route["InternalKey"]),"TS.RouteLength",float(route["ChainageEnd_m"])-float(route["ChainageStart_m"])))
        if db.execute("PRAGMA quick_check").fetchall()!=[("ok",)] or list(db.execute("PRAGMA foreign_key_check")):
            raise ValueError("Generated BIM seed failed integrity validation.")
        print("Assets, leaves, definitions, applicability, values, corrected visual bindings:",
              *(db.execute(query).fetchone()[0] for query in (
                "SELECT count(*) FROM Assets", "SELECT count(*) FROM Assets WHERE Level='Physical'",
                "SELECT count(*) FROM Definitions", "SELECT count(*) FROM Applicability","SELECT count(*) FROM AssetValues",
                "SELECT count(*) FROM ModelBinding WHERE VisualZone='Zone_016' AND Binding LIKE '%Tunnel_C056_Pilot · %'")))
        print("Registry fingerprint:",digest)

def profile_delta(registry):
    old, old_applicability = definitions(registry, expanded=False)
    current, current_applicability = definitions(registry)
    previous_keys = {row[0] for row in old}
    return [row for row in current if row[0] not in previous_keys], sorted(set(current_applicability) - set(old_applicability))


def write_upgrade(path, fields, linked, structures):
    with path.open("w", encoding="utf-8", newline="\n") as output:
        for row in [("D", *field) for field in fields] + [("A", *rule) for rule in linked] + [("G", *shape) for shape in structures]:
            values = tuple(str(value) for value in row)
            if any(any(mark in value for mark in "\t\r\n") for value in values):
                raise ValueError(f"Invalid field in profile upgrade: {row[1]}")
            output.write("\t".join(values) + "\n")


def migrate_profiles(path, fields, linked, structures):
    with closing(sqlite3.connect(path.resolve().as_uri() + "?mode=rw", uri=True)) as db:
        db.execute("PRAGMA foreign_keys=ON")
        with db:
            version, revision = db.execute("SELECT SchemaVersion,Revision FROM Dataset WHERE Id=1").fetchone()
            if version == 3:
                return
            if version not in (1, 2):
                raise ValueError(f"Unexpected schema {version}")
            before = db.total_changes
            db.executemany("INSERT OR IGNORE INTO Definitions VALUES(?,?,?,?,?,?,?,?)", fields)
            db.executemany("INSERT OR IGNORE INTO Applicability VALUES(?,?)", linked)
            db.executemany("INSERT OR IGNORE INTO AssetValues VALUES(?,?,2,NULL,NULL,?,NULL,0)", geometry_cells(structures))
            if version == 1 or db.total_changes > before:
                db.execute("UPDATE Dataset SET SchemaVersion=2,Revision=? WHERE Id=1", (revision+1,))
                db.execute("INSERT INTO ImportRevisions VALUES(?,NULL,'ProfileUpgrade',datetime('now'))", (revision+1,))
            if db.execute("PRAGMA quick_check").fetchall() != [("ok",)] or list(db.execute("PRAGMA foreign_key_check")):
                raise ValueError("Profile upgrade failed integrity validation.")


def write_name_upgrade(path, registry):
    lines = []
    for row in registry:
        original, localized = row["Name"], vietnamese_name(row)
        if original != localized:
            values = (stable_key(row["InternalKey"]), original, localized)
            if any(any(ch in value for ch in "\t\r\n") for value in values):
                raise ValueError(f"Unexpected character in label for {row['NewAssetID']}")
            lines.append("\t".join(values))
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def write_profile_audit(path, db_path):
    with (
        closing(sqlite3.connect(db_path.resolve().as_uri() + "?mode=ro", uri=True)) as db,
        path.open("w", encoding="utf-8-sig", newline="") as output,
    ):
        writer = csv.writer(output)
        writer.writerow(["TypeKey", "RepresentativeAssetID", "Assets", *STAGES, "Known", "Unknown",
                         "NotApplicableInTypeProfile", "ExpertFieldKeysOnRepresentative"])
        for type_, asset, count in db.execute("SELECT TypeKey,min(AssetId),count(*) FROM Assets GROUP BY TypeKey ORDER BY TypeKey"):
            requirements = list(db.execute("""SELECT F.FieldKey,F.Stage,F.ReadOnly FROM Applicability L
                            JOIN Definitions F ON F.FieldKey=L.FieldKey WHERE L.TypeKey=? ORDER BY F.Stage,F.FieldKey""", (type_,)))
            totals = collections.Counter(dict(db.execute("""SELECT V.State,count(*) FROM AssetValues V
                JOIN Assets A ON A.AssetKey=V.AssetKey JOIN Applicability L ON L.TypeKey=A.TypeKey AND L.FieldKey=V.FieldKey
                WHERE A.TypeKey=? GROUP BY V.State""", (type_,))))
            non_empty = {key for key, in db.execute("""SELECT FieldKey FROM AssetValues
                WHERE State<>1 AND AssetKey=(SELECT AssetKey FROM Assets WHERE AssetId=?)""", (asset,))}
            unknown = count * len(requirements) - totals[2] - totals[0]
            per_stage = collections.Counter(stage for _, stage, _ in requirements)
            expert = [key for key, _, readonly in requirements if not readonly and key not in non_empty]
            writer.writerow([type_, asset, count, *(per_stage[key] for key in STAGES), totals[2], unknown, totals[0], "|".join(expert)])


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output",type=Path)
    parser.add_argument("--inventory",type=Path)
    parser.add_argument("--profile-upgrade",type=Path)
    parser.add_argument("--migrate",type=Path)
    parser.add_argument("--profile-audit",type=Path)
    parser.add_argument("--name-upgrade",type=Path)
    args=parser.parse_args()
    registry=registry_rows()
    if args.name_upgrade:
        write_name_upgrade(args.name_upgrade, registry)
    if args.output:
        with tempfile.TemporaryDirectory(dir=ROOT/"Temp") as scratch:
            seed=Path(scratch)/"seed.sqlite"
            create_database(seed,registry)
            args.output.parent.mkdir(parents=True,exist_ok=True)
            if args.output.suffix==".bytes":
                args.output.write_bytes(gzip.compress(seed.read_bytes(),compresslevel=9,mtime=0))
            else:
                if args.output.exists():
                    raise FileExistsError(args.output)
                args.output.write_bytes(seed.read_bytes())
    if args.profile_upgrade or args.migrate:
        fields, linked = profile_delta(registry)
        structures = list(structure_geometry(registry))
        if args.profile_upgrade:
            write_upgrade(args.profile_upgrade, fields, linked, structures)
        if args.migrate:
            migrate_profiles(args.migrate, fields, linked, structures)
    if args.profile_audit:
        write_profile_audit(args.profile_audit, args.migrate or args.output)
    if args.inventory:
        with args.inventory.open("w",newline="",encoding="utf-8-sig") as stream:
            writer=csv.DictWriter(stream,fieldnames=list(registry[0]))
            writer.writeheader()
            writer.writerows(registry)

if __name__=="__main__":
    main()
