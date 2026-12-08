PRAGMA user_version=3;
CREATE TABLE InspectionReviews(
 Inspection TEXT PRIMARY KEY REFERENCES Inspections,
 State TEXT NOT NULL CHECK(State IN ('Pending','Accepted','Voided')),
 Reviewer TEXT REFERENCES Users, Updated TEXT NOT NULL, Revision INTEGER NOT NULL CHECK(Revision>=0),
 CHECK(State='Pending' OR Reviewer IS NOT NULL)
) STRICT;
CREATE TABLE InspectionAmendments(
 Id INTEGER PRIMARY KEY, Inspection TEXT NOT NULL REFERENCES Inspections,
 Actor TEXT NOT NULL REFERENCES Users, Date TEXT NOT NULL, Reason TEXT NOT NULL,
 Previous TEXT NOT NULL CHECK(json_valid(Previous))
) STRICT;
CREATE TABLE TypeFactProvenance(
 AssetTypeKey TEXT NOT NULL, PropertyKey TEXT NOT NULL, Category TEXT NOT NULL
 CHECK(Category IN ('MODEL_MEASURED','DERIVED','REFERENCE','SIMULATED','UNKNOWN')),
 Source TEXT NOT NULL, RuleVersion TEXT NOT NULL, Basis TEXT NOT NULL,
 PRIMARY KEY(AssetTypeKey,PropertyKey),
 FOREIGN KEY(AssetTypeKey,PropertyKey) REFERENCES TypeProperties(AssetTypeKey,PropertyKey)
) WITHOUT ROWID, STRICT;
CREATE TABLE DocumentContents(
 Document TEXT PRIMARY KEY REFERENCES Documents, Revision INTEGER NOT NULL,
 Responsible TEXT NOT NULL REFERENCES Users, Body TEXT NOT NULL,
 Provenance TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE ClassMinimums(
 TypeKey TEXT NOT NULL REFERENCES AssetClasses, PropertyKey TEXT NOT NULL REFERENCES PropertyDefinitions,
 Reason TEXT NOT NULL, PRIMARY KEY(TypeKey,PropertyKey)
) WITHOUT ROWID, STRICT;
CREATE TABLE ScopeInspections(
 Scope TEXT NOT NULL REFERENCES WorkScopes, Method TEXT NOT NULL REFERENCES InspectionMethods,
 Recorded TEXT NOT NULL, Inspected INTEGER NOT NULL CHECK(Inspected>0),
 Population INTEGER NOT NULL CHECK(Population>=Inspected),
 PRIMARY KEY(Scope,Method)
) WITHOUT ROWID, STRICT;
CREATE TABLE WorkbookBaseline(
 ExportId TEXT NOT NULL REFERENCES ExportSnapshots, Asset TEXT NOT NULL REFERENCES Assets,
 Property TEXT NOT NULL REFERENCES PropertyDefinitions, State TEXT NOT NULL,
 Value TEXT NOT NULL CHECK(json_valid(Value)), Revision INTEGER NOT NULL,
 PRIMARY KEY(ExportId,Asset,Property)
) WITHOUT ROWID, STRICT;
CREATE TABLE WorkbookFieldRules(
 PropertyKey TEXT PRIMARY KEY REFERENCES PropertyDefinitions, TypeKey TEXT NOT NULL REFERENCES AssetClasses,
 Unit TEXT, Required INTEGER NOT NULL CHECK(Required IN (0,1))
) STRICT;
CREATE TABLE WorkbookBaselineColumns(
 ExportId TEXT NOT NULL REFERENCES ExportSnapshots, Property TEXT NOT NULL REFERENCES PropertyDefinitions,
 DefinitionRevision INTEGER NOT NULL, PRIMARY KEY(ExportId,Property)
) WITHOUT ROWID, STRICT;
CREATE TABLE WorkbookRollbacks(
 ImportId TEXT PRIMARY KEY REFERENCES ImportJobs, Actor TEXT NOT NULL REFERENCES Users, Date TEXT NOT NULL
) STRICT;
CREATE VIEW EffectiveTypeProperties AS
 SELECT a.AssetId,x.AssetKey,d.PropertyKey,d.Label,d.Stage,d.ValueType,d.Unit,
 tp.State,tp.TextValue,tp.NumberValue,tp.BoolValue,p.Category,p.Source,p.RuleVersion,p.Basis
 FROM AssetTypeAssignments x JOIN Assets a USING(AssetKey) JOIN TypeProperties tp USING(AssetTypeKey)
 JOIN PropertyDefinitions d ON d.PropertyKey=tp.PropertyKey
 JOIN TypeFactProvenance p ON p.AssetTypeKey=tp.AssetTypeKey AND p.PropertyKey=tp.PropertyKey
 WHERE d.Retired=0;
