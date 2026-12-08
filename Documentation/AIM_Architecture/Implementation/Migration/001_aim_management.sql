CREATE TABLE AimSchemaMigrations(
 Version INTEGER PRIMARY KEY, AppliedUtc TEXT NOT NULL
) STRICT;
CREATE TABLE MatrixPolicy(
 TypeKey TEXT NOT NULL, PropertyKey TEXT NOT NULL,
 RequirementId TEXT REFERENCES InformationRequirements(Id),
 Applicability TEXT NOT NULL CHECK(Applicability IN ('Required','Optional','NA')),
 Owner TEXT NOT NULL CHECK(Owner IN ('Type','Instance','Scope','Event')),
 Revision INTEGER NOT NULL CHECK(Revision>=1),
 PRIMARY KEY(TypeKey,PropertyKey),
 FOREIGN KEY(TypeKey,PropertyKey) REFERENCES ClassPropertyRules(TypeKey,PropertyKey)
) STRICT;
CREATE VIEW AimMatrixRules AS
 SELECT r.TypeKey,r.PropertyKey,d.Stage,d.ValueType,d.Unit,
 coalesce(m.Applicability,CASE WHEN x.PropertyKey IS NULL THEN 'Optional' ELSE 'Required' END) Applicability,
 coalesce(m.Owner,CASE p.Mode WHEN 'EVENT' THEN 'Event' WHEN 'TYPE' THEN 'Type' ELSE 'Instance' END) Owner,
 coalesce(p.Mode,'READ_ONLY') EditMode
 FROM ClassPropertyRules r JOIN PropertyDefinitions d USING(PropertyKey)
 LEFT JOIN MatrixPolicy m USING(TypeKey,PropertyKey)
 LEFT JOIN ClassMinimums x USING(TypeKey,PropertyKey)
 LEFT JOIN PropertyEditPolicy p USING(PropertyKey) WHERE d.Retired=0;
CREATE TABLE ScopePropertyValues(
 Scope TEXT NOT NULL REFERENCES WorkScopes(Id), PropertyKey TEXT NOT NULL,
 ValueType TEXT NOT NULL, Value TEXT NOT NULL CHECK(json_valid(Value)),
 State TEXT NOT NULL CHECK(State IN ('Known','Unknown')),
 Revision INTEGER NOT NULL CHECK(Revision>=0), Provenance TEXT NOT NULL,
 PRIMARY KEY(Scope,PropertyKey),
 FOREIGN KEY(PropertyKey,ValueType) REFERENCES PropertyDefinitions(PropertyKey,ValueType),
 CHECK((State='Unknown' AND json_type(Value)='null') OR
   (State='Known' AND CASE ValueType
       WHEN 'Number' THEN json_type(Value) IN ('integer','real')
       WHEN 'Boolean' THEN json_type(Value) IN ('true','false')
       ELSE json_type(Value)='text' END))
) STRICT;
CREATE TABLE AssetPropertyTombstones(
 AssetKey TEXT NOT NULL REFERENCES Assets(AssetKey),
 PropertyKey TEXT NOT NULL REFERENCES PropertyDefinitions(PropertyKey),
 Actor TEXT NOT NULL REFERENCES Users(Id), Revision INTEGER NOT NULL CHECK(Revision>=1),
 CreatedUtc TEXT NOT NULL, PRIMARY KEY(AssetKey,PropertyKey)
) STRICT;
CREATE VIEW LifecycleCurrent AS
 SELECT Asset,Stage,Id AS SourceEventId,Date,Subject
 FROM (SELECT *,row_number() OVER(PARTITION BY Asset,Stage ORDER BY Date DESC,Id DESC) AS Position FROM LifecycleEvents)
 WHERE Position=1;
CREATE TABLE ExchangePreviewJobs(
 JobId TEXT PRIMARY KEY, Actor TEXT NOT NULL REFERENCES Users(Id)
) STRICT;
CREATE TABLE ExchangeStage(
 JobId TEXT NOT NULL REFERENCES ExchangePreviewJobs(JobId) ON DELETE CASCADE,
 PartId TEXT NOT NULL CHECK(length(PartId)>0), Sheet TEXT NOT NULL, RowNo INTEGER NOT NULL CHECK(RowNo>0), ColumnId TEXT NOT NULL,
 B TEXT CHECK(json_valid(B)), C TEXT CHECK(json_valid(C)), I TEXT CHECK(json_valid(I)),
 CapturedRevision INTEGER, Decision TEXT NOT NULL CHECK(Decision IN ('Skip','Take','Blocked','Pending')),
 ErrorCode TEXT, PRIMARY KEY(JobId,PartId,Sheet,RowNo,ColumnId)
) STRICT;
CREATE INDEX ExchangeStageDecision ON ExchangeStage(JobId,Decision,PartId,Sheet,RowNo,ColumnId);

