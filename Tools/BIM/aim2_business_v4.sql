PRAGMA user_version=4;
CREATE TABLE DesignAssumptions(
 AssetTypeKey TEXT NOT NULL, PropertyKey TEXT NOT NULL,
 Reference TEXT NOT NULL, EvidenceLocation TEXT NOT NULL, Basis TEXT NOT NULL,
 PRIMARY KEY(AssetTypeKey,PropertyKey),
 FOREIGN KEY(AssetTypeKey,PropertyKey) REFERENCES TypeProperties(AssetTypeKey,PropertyKey)
) WITHOUT ROWID, STRICT;
CREATE TABLE PropertyEditPolicy(
 PropertyKey TEXT PRIMARY KEY REFERENCES PropertyDefinitions,
 Mode TEXT NOT NULL CHECK(Mode IN ('READ_ONLY','INSTANCE','TYPE','EVENT','CDE','SYSTEM'))
) STRICT;
CREATE TRIGGER ProtectWorkbookField BEFORE INSERT ON WorkbookFieldRules
 WHEN EXISTS(SELECT 1 FROM PropertyEditPolicy p WHERE p.PropertyKey=NEW.PropertyKey AND p.Mode<>'INSTANCE')
 BEGIN SELECT RAISE(ABORT,'Field is protected by business policy'); END;
CREATE TRIGGER ProtectWorkbookFieldUpdate BEFORE UPDATE ON WorkbookFieldRules
 WHEN EXISTS(SELECT 1 FROM PropertyEditPolicy p WHERE p.PropertyKey=NEW.PropertyKey AND p.Mode<>'INSTANCE')
 BEGIN SELECT RAISE(ABORT,'Field is protected by business policy'); END;
CREATE TABLE WorkPlanBaselines(
 Work TEXT PRIMARY KEY REFERENCES WorkPackages, PlannedStart TEXT NOT NULL, PlannedEnd TEXT NOT NULL,
 EnvironmentalConstraint TEXT, CHECK(PlannedEnd>=PlannedStart)
) STRICT;
CREATE TABLE QualityFollowups(
 Work TEXT NOT NULL REFERENCES WorkPackages, Sequence INTEGER NOT NULL CHECK(Sequence>0),
 Performed TEXT NOT NULL, Outcome TEXT NOT NULL CHECK(Outcome IN ('Rework','AcceptedForTraining')),
 Finding TEXT NOT NULL, Inspector TEXT NOT NULL REFERENCES Users,
 PRIMARY KEY(Work,Sequence)
) WITHOUT ROWID, STRICT;
CREATE TABLE DocumentRevisionBodies(
 Container TEXT NOT NULL, Revision INTEGER NOT NULL, Body TEXT NOT NULL, BodySha256 TEXT NOT NULL CHECK(length(BodySha256)=64),
 PRIMARY KEY(Container,Revision), FOREIGN KEY(Container,Revision) REFERENCES ContainerRevisions(Container,Revision)
) WITHOUT ROWID, STRICT;
CREATE TRIGGER PreserveRevisionBodyUpdate BEFORE UPDATE ON DocumentRevisionBodies
 BEGIN SELECT RAISE(ABORT,'Create a new revision; previous content is immutable'); END;
CREATE TRIGGER PreserveRevisionBodyDelete BEFORE DELETE ON DocumentRevisionBodies
 BEGIN SELECT RAISE(ABORT,'Document revision body is immutable'); END;
CREATE TABLE WorkbookImportReceipts(
 Snapshot TEXT NOT NULL REFERENCES ExportSnapshots, WorkbookDigest TEXT NOT NULL,
 SelectionDigest TEXT NOT NULL, ImportId TEXT NOT NULL UNIQUE REFERENCES ImportJobs,
 PRIMARY KEY(Snapshot,WorkbookDigest,SelectionDigest)
) WITHOUT ROWID, STRICT;
CREATE TABLE WorkOrderReports(
 Work TEXT PRIMARY KEY REFERENCES WorkOrders, Notes TEXT NOT NULL,
 Actor TEXT NOT NULL REFERENCES Users, Date TEXT NOT NULL
) STRICT;
