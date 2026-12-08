PRAGMA user_version = 1;
CREATE TABLE RegistrySnapshot (
    Id INTEGER PRIMARY KEY CHECK (Id = 1),
    RegistryHash TEXT NOT NULL
) STRICT;
CREATE TABLE AssetClasses (
    TypeKey TEXT PRIMARY KEY,
    System TEXT NOT NULL,
    TypeCode TEXT NOT NULL
) STRICT;
CREATE TABLE Assets (
    AssetKey TEXT PRIMARY KEY,
    AssetId TEXT NOT NULL UNIQUE,
    ParentKey TEXT REFERENCES Assets DEFERRABLE INITIALLY DEFERRED,
    InternalKey TEXT NOT NULL UNIQUE,
    LegacyId TEXT,
    DisplayName TEXT NOT NULL,
    Level TEXT NOT NULL,
    TypeKey TEXT NOT NULL REFERENCES AssetClasses,
    TypeCode TEXT NOT NULL,
    Section TEXT NOT NULL,
    System TEXT NOT NULL,
    Location TEXT NOT NULL,
    StartM REAL,
    EndM REAL,
    Retired INTEGER NOT NULL CHECK (Retired IN (0,1))
) STRICT;
CREATE INDEX AssetParent ON Assets(ParentKey);
CREATE INDEX AssetScope ON Assets(Section,System,TypeKey,AssetId);
CREATE TABLE AssetAlias (
    Namespace TEXT NOT NULL,
    Alias TEXT NOT NULL,
    AssetKey TEXT NOT NULL REFERENCES Assets,
    PRIMARY KEY(Namespace,Alias)
) WITHOUT ROWID, STRICT;
CREATE TABLE AssetCounters (
    Prefix TEXT PRIMARY KEY,
    IssuedSequence INTEGER NOT NULL CHECK(IssuedSequence BETWEEN 1 AND 999999)
) STRICT;
CREATE TABLE AssetCoverage (
    AssetKey TEXT NOT NULL REFERENCES Assets,
    Zone TEXT NOT NULL,
    PRIMARY KEY(AssetKey,Zone)
) WITHOUT ROWID, STRICT;
CREATE INDEX AssetZone ON AssetCoverage(Zone,AssetKey);
CREATE TABLE ModelBinding (
    AssetKey TEXT NOT NULL REFERENCES Assets,
    Representation TEXT NOT NULL,
    Binding TEXT NOT NULL,
    OwnerZone TEXT NOT NULL,
    VisualZone TEXT NOT NULL,
    Source TEXT NOT NULL,
    PRIMARY KEY(AssetKey,Representation,Binding)
) WITHOUT ROWID, STRICT;
CREATE TABLE AssetRelations (
    SubjectKey TEXT NOT NULL REFERENCES Assets,
    Relation TEXT NOT NULL,
    ObjectKey TEXT NOT NULL REFERENCES Assets,
    PRIMARY KEY(SubjectKey,Relation,ObjectKey)
) WITHOUT ROWID, STRICT;
CREATE TABLE GeometryMeasurements (
    AssetKey TEXT NOT NULL REFERENCES Assets,
    Axis TEXT NOT NULL CHECK(Axis IN ('X','Y','Z')),
    ExtentMm REAL NOT NULL CHECK(ExtentMm >= 0),
    Method TEXT NOT NULL,
    PRIMARY KEY(AssetKey,Axis)
) WITHOUT ROWID, STRICT;
CREATE TABLE AssetTypes (
    AssetTypeKey TEXT PRIMARY KEY,
    TypeKey TEXT NOT NULL REFERENCES AssetClasses,
    Name TEXT NOT NULL,
    UNIQUE(TypeKey,Name)
) STRICT;
CREATE TABLE AssetTypeAssignments (
    AssetKey TEXT PRIMARY KEY REFERENCES Assets,
    AssetTypeKey TEXT NOT NULL REFERENCES AssetTypes
) STRICT;
CREATE TABLE PropertyDefinitions (
    PropertyKey TEXT PRIMARY KEY,
    Label TEXT NOT NULL,
    Stage TEXT NOT NULL CHECK(Stage IN ('Technical','Planning','Design','Construction','Operation','Maintenance','Upgrade')),
    ValueType TEXT NOT NULL CHECK(ValueType IN ('Text','Number','Boolean','Date','Enum')),
    Unit TEXT,
    Revision INTEGER NOT NULL DEFAULT 0 CHECK(Revision >= 0),
    Retired INTEGER NOT NULL DEFAULT 0 CHECK(Retired IN (0,1)),
    UNIQUE(PropertyKey,ValueType)
) STRICT;
CREATE TABLE ClassPropertyRules (
    TypeKey TEXT NOT NULL REFERENCES AssetClasses,
    PropertyKey TEXT NOT NULL REFERENCES PropertyDefinitions,
    PRIMARY KEY(TypeKey,PropertyKey)
) WITHOUT ROWID, STRICT;
CREATE TABLE PropertyValues (
    OwnerKey TEXT NOT NULL REFERENCES Assets,
    PropertyKey TEXT NOT NULL,
    ValueType TEXT NOT NULL,
    State TEXT NOT NULL CHECK(State IN ('Known','Unknown','NotApplicable','NotYetDue')),
    TextValue TEXT,
    NumberValue REAL,
    BoolValue INTEGER CHECK(BoolValue IN (0,1)),
    Provenance TEXT CHECK(Provenance IN ('MODEL_MEASURED','DERIVED','REFERENCE','SIMULATED','UNKNOWN')),
    Revision INTEGER NOT NULL CHECK(Revision>=0),
    PRIMARY KEY(OwnerKey,PropertyKey),
    FOREIGN KEY(PropertyKey,ValueType) REFERENCES PropertyDefinitions(PropertyKey,ValueType),
    CHECK((State<>'Known' AND TextValue IS NULL AND NumberValue IS NULL AND BoolValue IS NULL) OR
          (State='Known' AND Provenance IS NOT NULL AND (
           (ValueType IN ('Text','Date','Enum') AND TextValue IS NOT NULL AND NumberValue IS NULL AND BoolValue IS NULL) OR
           (ValueType='Number' AND NumberValue IS NOT NULL AND TextValue IS NULL AND BoolValue IS NULL) OR
           (ValueType='Boolean' AND BoolValue IS NOT NULL AND TextValue IS NULL AND NumberValue IS NULL))))
) WITHOUT ROWID, STRICT;
