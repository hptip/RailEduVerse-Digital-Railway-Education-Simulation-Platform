-- Prototype for new domains. Test on a clone at version 4 only.
CREATE TABLE MatrixPolicy(
 TypeKey TEXT NOT NULL, PropertyKey TEXT NOT NULL,
 RequirementId TEXT REFERENCES InformationRequirements(Id),
 Tier TEXT NOT NULL CHECK(Tier IN ('Common','Discipline','Class')),
 Applicability TEXT NOT NULL CHECK(Applicability IN ('Required','Optional','NA')),
 Owner TEXT NOT NULL CHECK(Owner IN ('Type','Instance','Scope','Event')),
 ValidationSpec TEXT NOT NULL CHECK(json_valid(ValidationSpec)),
 Revision INTEGER NOT NULL CHECK(Revision>=1),
 PRIMARY KEY(TypeKey,PropertyKey),
 FOREIGN KEY(TypeKey,PropertyKey) REFERENCES ClassPropertyRules(TypeKey,PropertyKey)
) STRICT;
CREATE INDEX MatrixByProperty ON MatrixPolicy(PropertyKey,TypeKey);
CREATE TABLE AllowedValues(
 PropertyKey TEXT NOT NULL REFERENCES PropertyDefinitions(PropertyKey),
 ValueCode TEXT NOT NULL, Label TEXT NOT NULL,
 Retired INTEGER NOT NULL CHECK(Retired IN (0,1)),PRIMARY KEY(PropertyKey,ValueCode)
) STRICT;
CREATE TABLE SavedViews(
 ViewId TEXT PRIMARY KEY, Owner TEXT NOT NULL REFERENCES Users(Id),
 Name TEXT NOT NULL, Version INTEGER NOT NULL CHECK(Version>=1),
 Spec TEXT NOT NULL CHECK(json_valid(Spec)), UNIQUE(Owner,Name)
) STRICT;
CREATE TABLE ExchangePreviewJobs(
 JobId TEXT PRIMARY KEY, Actor TEXT NOT NULL REFERENCES Users(Id),
 RegistryHash TEXT NOT NULL, SpecHash TEXT NOT NULL, CreatedUtc TEXT NOT NULL,
 State TEXT NOT NULL CHECK(State IN ('Parsing','Mapping','Preview','Applying','Committed','Cancelled','Expired'))
) STRICT;
CREATE TABLE ExchangeStage(
 JobId TEXT NOT NULL REFERENCES ExchangePreviewJobs(JobId) ON DELETE CASCADE,
 Sheet TEXT NOT NULL, RowNo INTEGER NOT NULL CHECK(RowNo>0),ColumnId TEXT NOT NULL,
 B TEXT CHECK(json_valid(B)),C TEXT CHECK(json_valid(C)),I TEXT CHECK(json_valid(I)),
 Decision TEXT NOT NULL CHECK(Decision IN ('Skip','Take','Blocked','Pending')),
 ErrorCode TEXT,CapturedRevision INTEGER,ClientEventId TEXT,
 PRIMARY KEY(JobId,Sheet,RowNo,ColumnId)
) STRICT;
CREATE INDEX PreviewSelection ON ExchangeStage(JobId,Decision,Sheet,RowNo,ColumnId);
