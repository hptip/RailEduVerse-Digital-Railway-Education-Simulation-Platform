CREATE INDEX AssetParent ON Assets(ParentKey);
CREATE INDEX AssetScope ON Assets(Section,System,TypeKey,AssetId);
CREATE INDEX AssetZone ON AssetCoverage(Zone,AssetKey);
CREATE INDEX EventsByAsset ON LifecycleEvents(Asset,Date);
CREATE UNIQUE INDEX InspectionPerVisit ON Inspections(Plan,Performed);
CREATE INDEX InspectionPlansByScope ON InspectionPlans(Scope,Method,Asset);
CREATE INDEX InstallationAssetsByInstall ON InstallationAssets(Installation);
CREATE INDEX ScopeAssetsByScope ON ScopeAssets(Scope);
CREATE TABLE AcceptanceRecords(
 Work TEXT PRIMARY KEY REFERENCES QualityChecks(Work), Accepted TEXT NOT NULL,
 Reviewer TEXT NOT NULL REFERENCES Users
) STRICT;
CREATE TABLE Approvals(
 Container TEXT NOT NULL, Revision INTEGER NOT NULL, Action TEXT NOT NULL CHECK(Action IN ('Share','Return','Publish','Archive')),
 Actor TEXT NOT NULL REFERENCES Users, Date TEXT NOT NULL, Reason TEXT NOT NULL,
 Id INTEGER PRIMARY KEY, FOREIGN KEY(Container,Revision) REFERENCES ContainerRevisions(Container,Revision)
) STRICT;
CREATE TABLE AssetAlias (
    Namespace TEXT NOT NULL,
    Alias TEXT NOT NULL,
    AssetKey TEXT NOT NULL REFERENCES Assets,
    PRIMARY KEY(Namespace,Alias)
) WITHOUT ROWID, STRICT;
CREATE TABLE AssetClasses (
    TypeKey TEXT PRIMARY KEY,
    System TEXT NOT NULL,
    TypeCode TEXT NOT NULL
) STRICT;
CREATE TABLE AssetCounters (
    Prefix TEXT PRIMARY KEY,
    IssuedSequence INTEGER NOT NULL CHECK(IssuedSequence BETWEEN 1 AND 999999)
) STRICT;
CREATE TABLE AssetCoverage (
    AssetKey TEXT NOT NULL REFERENCES Assets,
    Zone TEXT NOT NULL,
    PRIMARY KEY(AssetKey,Zone)
) WITHOUT ROWID, STRICT;
CREATE TABLE AssetPropertyEvidence(
 Asset TEXT NOT NULL, Property TEXT NOT NULL, Inspection TEXT NOT NULL REFERENCES Inspections,
 PRIMARY KEY(Asset,Property), FOREIGN KEY(Asset,Property) REFERENCES PropertyValues(OwnerKey,PropertyKey)
) WITHOUT ROWID, STRICT;
CREATE TABLE AssetRelations (
    SubjectKey TEXT NOT NULL REFERENCES Assets,
    Relation TEXT NOT NULL,
    ObjectKey TEXT NOT NULL REFERENCES Assets,
    PRIMARY KEY(SubjectKey,Relation,ObjectKey)
) WITHOUT ROWID, STRICT;
CREATE TABLE AssetTypeAssignments (
    AssetKey TEXT PRIMARY KEY REFERENCES Assets,
    AssetTypeKey TEXT NOT NULL REFERENCES AssetTypes
) STRICT;
CREATE TABLE AssetTypes (
    AssetTypeKey TEXT PRIMARY KEY,
    TypeKey TEXT NOT NULL REFERENCES AssetClasses,
    Name TEXT NOT NULL,
    UNIQUE(TypeKey,Name)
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
CREATE TABLE AuditLogs(
 Id INTEGER PRIMARY KEY, Actor TEXT NOT NULL REFERENCES Users, Entity TEXT NOT NULL, Action TEXT NOT NULL,
 OldState TEXT NOT NULL, NewState TEXT NOT NULL, Date TEXT NOT NULL
) STRICT;
CREATE TABLE Budgets(
 Scope TEXT PRIMARY KEY REFERENCES WorkScopes, Currency TEXT NOT NULL, Amount INTEGER NOT NULL CHECK(Amount>=0)
) STRICT;
CREATE TABLE ClassMinimums(
 TypeKey TEXT NOT NULL REFERENCES AssetClasses, PropertyKey TEXT NOT NULL REFERENCES PropertyDefinitions,
 Reason TEXT NOT NULL, PRIMARY KEY(TypeKey,PropertyKey)
) WITHOUT ROWID, STRICT;
CREATE TABLE ClassPropertyRules (
    TypeKey TEXT NOT NULL REFERENCES AssetClasses,
    PropertyKey TEXT NOT NULL REFERENCES PropertyDefinitions,
    PRIMARY KEY(TypeKey,PropertyKey)
) WITHOUT ROWID, STRICT;
CREATE TABLE CodeCatalogEdits (
                GroupName TEXT NOT NULL,Namespace TEXT NOT NULL,Code TEXT NOT NULL,Label TEXT NOT NULL,
                Source TEXT NOT NULL,Retired INTEGER NOT NULL CHECK(Retired IN (0,1)),Revision INTEGER NOT NULL,
                PRIMARY KEY(GroupName,Namespace,Code));
CREATE TABLE CodeWorkbookBaseline(
                ExportId TEXT NOT NULL REFERENCES CodeWorkbookExports(Id),GroupName TEXT NOT NULL,
                Namespace TEXT NOT NULL,Code TEXT NOT NULL,Label TEXT NOT NULL,Retired INTEGER NOT NULL,
                Revision INTEGER NOT NULL,PRIMARY KEY(ExportId,GroupName,Namespace,Code));
CREATE TABLE CodeWorkbookExports(
                Id TEXT PRIMARY KEY,RegistryHash TEXT NOT NULL,Actor TEXT NOT NULL REFERENCES Users(Id));
CREATE TABLE CodeWorkbookImportRows(
                Batch TEXT NOT NULL REFERENCES CodeWorkbookImports(Id),GroupName TEXT NOT NULL,
                Namespace TEXT NOT NULL,Code TEXT NOT NULL,Label TEXT NOT NULL,Retired INTEGER NOT NULL,
                Revision INTEGER NOT NULL,PRIMARY KEY(Batch,GroupName,Namespace,Code));
CREATE TABLE CodeWorkbookImports(
                Id TEXT PRIMARY KEY,Actor TEXT NOT NULL REFERENCES Users(Id),
                Reverted INTEGER NOT NULL DEFAULT 0);
CREATE TABLE ContainerRevisions(
 Container TEXT NOT NULL REFERENCES InformationContainers, Revision INTEGER NOT NULL CHECK(Revision>0),
 Author TEXT NOT NULL REFERENCES Users, Digest TEXT NOT NULL, State TEXT NOT NULL
 CHECK(State IN ('WIP','Shared','Published','Archive')), Updated TEXT NOT NULL,
 PRIMARY KEY(Container,Revision)
) WITHOUT ROWID, STRICT;
CREATE TABLE CostRecords(
 WorkOrder TEXT PRIMARY KEY REFERENCES WorkOrders, Scope TEXT NOT NULL REFERENCES Budgets,
 Amount INTEGER NOT NULL CHECK(Amount>=0)
) STRICT;
CREATE TABLE DefectTypes(
 Method TEXT PRIMARY KEY REFERENCES InspectionMethods, Label TEXT NOT NULL, Diagnosis TEXT NOT NULL
) STRICT;
CREATE TABLE Defects(
 Id TEXT PRIMARY KEY, Inspection TEXT UNIQUE NOT NULL REFERENCES Inspections,
 Method TEXT NOT NULL REFERENCES DefectTypes, Status TEXT NOT NULL CHECK(Status IN ('Open','Resolved'))
) STRICT;
CREATE TABLE DesignAssumptions(
 AssetTypeKey TEXT NOT NULL, PropertyKey TEXT NOT NULL,
 Reference TEXT NOT NULL, EvidenceLocation TEXT NOT NULL, Basis TEXT NOT NULL,
 PRIMARY KEY(AssetTypeKey,PropertyKey),
 FOREIGN KEY(AssetTypeKey,PropertyKey) REFERENCES TypeProperties(AssetTypeKey,PropertyKey)
) WITHOUT ROWID, STRICT;
CREATE TABLE DesignPackages(
 Id TEXT PRIMARY KEY, Scope TEXT UNIQUE NOT NULL REFERENCES WorkScopes, Approved TEXT NOT NULL,
 Revision INTEGER NOT NULL, Description TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE DocumentContents(
 Document TEXT PRIMARY KEY REFERENCES Documents, Revision INTEGER NOT NULL,
 Responsible TEXT NOT NULL REFERENCES Users, Body TEXT NOT NULL,
 Provenance TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE DocumentLinks(
 Document TEXT NOT NULL REFERENCES Documents, Asset TEXT NOT NULL REFERENCES Assets,
 PRIMARY KEY(Document,Asset)
) WITHOUT ROWID, STRICT;
CREATE TABLE DocumentRevisionBodies(
 Container TEXT NOT NULL, Revision INTEGER NOT NULL, Body TEXT NOT NULL, BodySha256 TEXT NOT NULL CHECK(length(BodySha256)=64),
 PRIMARY KEY(Container,Revision), FOREIGN KEY(Container,Revision) REFERENCES ContainerRevisions(Container,Revision)
) WITHOUT ROWID, STRICT;
CREATE TABLE Documents(
 Id TEXT PRIMARY KEY, Scope TEXT NOT NULL REFERENCES WorkScopes, Name TEXT NOT NULL,
 Stage TEXT NOT NULL, Issued TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE ExportSnapshots(
 Id TEXT PRIMARY KEY, RegistryHash TEXT NOT NULL, Revision INTEGER NOT NULL,
 Actor TEXT NOT NULL REFERENCES Users, Scope TEXT NOT NULL REFERENCES WorkScopes
) STRICT;
CREATE TABLE GenerationRules(
 Id TEXT PRIMARY KEY, Scenario TEXT NOT NULL REFERENCES SimulationScenarios,
 Source TEXT NOT NULL, Description TEXT NOT NULL
) STRICT;
CREATE TABLE GeometryMeasurements (
    AssetKey TEXT NOT NULL REFERENCES Assets,
    Axis TEXT NOT NULL CHECK(Axis IN ('X','Y','Z')),
    ExtentMm REAL NOT NULL CHECK(ExtentMm >= 0),
    Method TEXT NOT NULL,
    PRIMARY KEY(AssetKey,Axis)
) WITHOUT ROWID, STRICT;
CREATE TABLE HandoverPackages(
 Work TEXT PRIMARY KEY REFERENCES AcceptanceRecords(Work), HandedOver TEXT NOT NULL,
 Operator TEXT NOT NULL REFERENCES Users
) STRICT;
CREATE TABLE ImportChanges(
 ImportId TEXT NOT NULL REFERENCES ImportJobs, Asset TEXT NOT NULL REFERENCES Assets,
 Property TEXT NOT NULL REFERENCES PropertyDefinitions, BaseRevision INTEGER NOT NULL,
 Proposal TEXT NOT NULL CHECK(json_valid(Proposal)), PRIMARY KEY(ImportId,Asset,Property)
) WITHOUT ROWID, STRICT;
CREATE TABLE ImportJobs(
 Id TEXT PRIMARY KEY, Snapshot TEXT NOT NULL REFERENCES ExportSnapshots, Digest TEXT NOT NULL,
 Status TEXT NOT NULL CHECK(Status IN ('Preview','Rejected','Applied')), UNIQUE(Snapshot,Digest)
) STRICT;
CREATE TABLE Incidents(
 Id TEXT PRIMARY KEY, Risk TEXT NOT NULL REFERENCES Risks, Occurred TEXT NOT NULL, Description TEXT NOT NULL
) STRICT;
CREATE TABLE InformationContainers(
 Id TEXT PRIMARY KEY, Document TEXT UNIQUE NOT NULL REFERENCES Documents
) STRICT;
CREATE TABLE InformationRequirements(
 Id TEXT PRIMARY KEY, Kind TEXT NOT NULL CHECK(Kind IN ('OIR','AIR','PIR','EIR')),
 TypeKey TEXT REFERENCES AssetClasses, Stage TEXT NOT NULL,
 Subject TEXT NOT NULL, Purpose TEXT NOT NULL, Responsible TEXT NOT NULL,
 Acceptance TEXT NOT NULL, Trigger TEXT NOT NULL, Due TEXT NOT NULL,
 Required INTEGER NOT NULL CHECK(Required IN (0,1)), Version INTEGER NOT NULL,
 State TEXT NOT NULL CHECK(State IN ('TrainingBaseline','Draft')),
 Evidence TEXT NOT NULL CHECK(Evidence IN ('Planning','Design','Handover','Inspection','Property','CDE','Type')),
 PropertyKey TEXT REFERENCES PropertyDefinitions
) STRICT;
CREATE TABLE InspectionAmendments(
 Id INTEGER PRIMARY KEY, Inspection TEXT NOT NULL REFERENCES Inspections,
 Actor TEXT NOT NULL REFERENCES Users, Date TEXT NOT NULL, Reason TEXT NOT NULL,
 Previous TEXT NOT NULL CHECK(json_valid(Previous))
) STRICT;
CREATE TABLE InspectionMethods(
 Id TEXT PRIMARY KEY, TypeKey TEXT NOT NULL REFERENCES AssetClasses, Subject TEXT NOT NULL,
 ValueType TEXT NOT NULL CHECK(ValueType IN ('Number','Boolean','Text')), Unit TEXT,
 Technique TEXT NOT NULL, Reference TEXT NOT NULL
) STRICT;
CREATE TABLE InspectionPlans(
 Id TEXT PRIMARY KEY, Asset TEXT NOT NULL REFERENCES Assets, Method TEXT NOT NULL REFERENCES InspectionMethods,
 Scope TEXT NOT NULL REFERENCES WorkScopes, Due TEXT NOT NULL
) STRICT;
CREATE TABLE InspectionReviews(
 Inspection TEXT PRIMARY KEY REFERENCES Inspections,
 State TEXT NOT NULL CHECK(State IN ('Pending','Accepted','Voided')),
 Reviewer TEXT REFERENCES Users, Updated TEXT NOT NULL, Revision INTEGER NOT NULL CHECK(Revision>=0),
 CHECK(State='Pending' OR Reviewer IS NOT NULL)
) STRICT;
CREATE TABLE Inspections(
 Id TEXT PRIMARY KEY, Plan TEXT NOT NULL REFERENCES InspectionPlans,
 Performed TEXT NOT NULL, Operator TEXT NOT NULL REFERENCES Users,
 Assessment TEXT NOT NULL CHECK(Assessment IN ('Normal','Watch','Defect')),
 Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE InstallationAssets(
 Asset TEXT PRIMARY KEY REFERENCES Assets, Installation TEXT NOT NULL REFERENCES InstallationRecords
) STRICT;
CREATE TABLE InstallationRecords(
 Id TEXT PRIMARY KEY, Work TEXT NOT NULL REFERENCES WorkPackages, Batch TEXT NOT NULL REFERENCES MaterialBatches,
 Installed TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules, UNIQUE(Work,Batch)
) STRICT;
CREATE TABLE LifecycleEvents(
 Id TEXT PRIMARY KEY, Asset TEXT NOT NULL REFERENCES Assets, Date TEXT NOT NULL, Stage TEXT NOT NULL,
 Subject TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE MaintenancePlans(
 Id TEXT PRIMARY KEY, Defect TEXT UNIQUE NOT NULL REFERENCES Defects, Target TEXT NOT NULL
) STRICT;
CREATE TABLE MaintenanceResults(
 WorkOrder TEXT PRIMARY KEY REFERENCES WorkOrders, Performed TEXT NOT NULL, Result TEXT NOT NULL,
 VerifiedBy TEXT REFERENCES Users
) STRICT;
CREATE TABLE MaintenanceTasks(
 Method TEXT PRIMARY KEY REFERENCES DefectTypes, Task TEXT NOT NULL, Acceptance TEXT NOT NULL
) STRICT;
CREATE TABLE MaterialBatches(
 Id TEXT PRIMARY KEY, Material TEXT NOT NULL REFERENCES Materials,
 Supplier TEXT NOT NULL REFERENCES Organizations, Scope TEXT NOT NULL REFERENCES WorkScopes,
 Available TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules,
 UNIQUE(Material,Scope)
) STRICT;
CREATE TABLE Materials(
 Id TEXT PRIMARY KEY, AssetTypeKey TEXT UNIQUE NOT NULL REFERENCES AssetTypes,
 Description TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE Measurements(
 Inspection TEXT PRIMARY KEY REFERENCES Inspections,
 NumericValue REAL, BoolValue INTEGER CHECK(BoolValue IN (0,1)), TextValue TEXT,
 Rule TEXT NOT NULL REFERENCES GenerationRules,
 CHECK((NumericValue IS NOT NULL)+(BoolValue IS NOT NULL)+(TextValue IS NOT NULL)=1)
) STRICT;
CREATE TABLE ModelBinding (
    AssetKey TEXT NOT NULL REFERENCES Assets,
    Representation TEXT NOT NULL,
    Binding TEXT NOT NULL,
    OwnerZone TEXT NOT NULL,
    VisualZone TEXT NOT NULL,
    Source TEXT NOT NULL,
    PRIMARY KEY(AssetKey,Representation,Binding)
) WITHOUT ROWID, STRICT;
CREATE TABLE OperationalRecords(
 Work TEXT PRIMARY KEY REFERENCES HandoverPackages(Work), Commissioned TEXT NOT NULL
) STRICT;
CREATE TABLE Organizations(Id TEXT PRIMARY KEY, Name TEXT NOT NULL) STRICT;
CREATE TABLE PlanningRecords(
 Scope TEXT PRIMARY KEY REFERENCES WorkScopes, Approved TEXT NOT NULL,
 Objective TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE Projects(
 Id TEXT PRIMARY KEY, Name TEXT NOT NULL, Root TEXT UNIQUE NOT NULL REFERENCES Assets,
 Scenario TEXT NOT NULL REFERENCES SimulationScenarios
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
CREATE TABLE PropertyEditPolicy(
 PropertyKey TEXT PRIMARY KEY REFERENCES PropertyDefinitions,
 Mode TEXT NOT NULL CHECK(Mode IN ('READ_ONLY','INSTANCE','TYPE','EVENT','CDE','SYSTEM'))
) STRICT;
CREATE TABLE PropertySources(
 PropertyKey TEXT PRIMARY KEY REFERENCES PropertyDefinitions, Reference TEXT NOT NULL,
 ManagementLevel TEXT NOT NULL
) STRICT;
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
CREATE TABLE QualityChecks(
 Work TEXT PRIMARY KEY REFERENCES WorkPackages, Checked TEXT NOT NULL, Method TEXT NOT NULL,
 Result TEXT NOT NULL CHECK(Result IN ('AcceptedForTraining','Rework'))
) STRICT;
CREATE TABLE QualityFollowups(
 Work TEXT NOT NULL REFERENCES WorkPackages, Sequence INTEGER NOT NULL CHECK(Sequence>0),
 Performed TEXT NOT NULL, Outcome TEXT NOT NULL CHECK(Outcome IN ('Rework','AcceptedForTraining')),
 Finding TEXT NOT NULL, Inspector TEXT NOT NULL REFERENCES Users,
 PRIMARY KEY(Work,Sequence)
) WITHOUT ROWID, STRICT;
CREATE TABLE RegistrySnapshot (
    Id INTEGER PRIMARY KEY CHECK (Id = 1),
    RegistryHash TEXT NOT NULL
) STRICT;
CREATE TABLE ReplacementRecords(
 Id TEXT PRIMARY KEY, Upgrade TEXT NOT NULL REFERENCES UpgradeProjects,
 OldAsset TEXT NOT NULL UNIQUE REFERENCES Assets, NewStockRef TEXT NOT NULL UNIQUE REFERENCES ReplacementStock,
 State TEXT NOT NULL CHECK(State IN ('Planned','Executed')), Executed TEXT,
 CHECK((Executed IS NULL)=(State='Planned'))
) STRICT;
CREATE TABLE ReplacementStock(
 Id TEXT PRIMARY KEY, TypeKey TEXT NOT NULL REFERENCES AssetClasses,
 Available TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE Responsibilities(
 UserId TEXT NOT NULL REFERENCES Users, Section TEXT NOT NULL REFERENCES Sections,
 Role TEXT NOT NULL CHECK(Role IN ('Author','Reviewer','Publisher','Operator')),
 PRIMARY KEY(UserId,Section,Role)
) WITHOUT ROWID, STRICT;
CREATE TABLE Risks(
 Id TEXT PRIMARY KEY, Scope TEXT NOT NULL REFERENCES WorkScopes, Hazard TEXT NOT NULL, Control TEXT NOT NULL
) STRICT;
CREATE TABLE ScopeAssets(
 Scope TEXT NOT NULL REFERENCES WorkScopes, Asset TEXT PRIMARY KEY REFERENCES Assets
) STRICT;
CREATE TABLE ScopeInspections(
 Scope TEXT NOT NULL REFERENCES WorkScopes, Method TEXT NOT NULL REFERENCES InspectionMethods,
 Recorded TEXT NOT NULL, Inspected INTEGER NOT NULL CHECK(Inspected>0),
 Population INTEGER NOT NULL CHECK(Population>=Inspected),
 PRIMARY KEY(Scope,Method)
) WITHOUT ROWID, STRICT;
CREATE TABLE Sections(
 Id TEXT PRIMARY KEY, Project TEXT NOT NULL REFERENCES Projects, Asset TEXT UNIQUE REFERENCES Assets
) STRICT;
CREATE TABLE SimulationScenarios(
 Id TEXT PRIMARY KEY, Seed INTEGER NOT NULL, RuleVersion TEXT NOT NULL,
 AsOf TEXT NOT NULL, Config TEXT NOT NULL CHECK(json_valid(Config))
) STRICT;
CREATE TABLE TypeEvidence(
 AssetTypeKey TEXT PRIMARY KEY REFERENCES AssetTypes, Family TEXT NOT NULL, Basis TEXT NOT NULL,
 Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE TypeFactProvenance(
 AssetTypeKey TEXT NOT NULL, PropertyKey TEXT NOT NULL, Category TEXT NOT NULL
 CHECK(Category IN ('MODEL_MEASURED','DERIVED','REFERENCE','SIMULATED','UNKNOWN')),
 Source TEXT NOT NULL, RuleVersion TEXT NOT NULL, Basis TEXT NOT NULL,
 PRIMARY KEY(AssetTypeKey,PropertyKey),
 FOREIGN KEY(AssetTypeKey,PropertyKey) REFERENCES TypeProperties(AssetTypeKey,PropertyKey)
) WITHOUT ROWID, STRICT;
CREATE TABLE TypeProperties(
 AssetTypeKey TEXT NOT NULL REFERENCES AssetTypes, PropertyKey TEXT NOT NULL,
 ValueType TEXT NOT NULL, State TEXT NOT NULL CHECK(State IN ('Known','Unknown','NotApplicable','NotYetDue')),
 TextValue TEXT, NumberValue REAL, BoolValue INTEGER CHECK(BoolValue IN (0,1)),
 Rule TEXT NOT NULL REFERENCES GenerationRules,
 PRIMARY KEY(AssetTypeKey,PropertyKey), FOREIGN KEY(PropertyKey,ValueType) REFERENCES PropertyDefinitions(PropertyKey,ValueType),
 CHECK((State<>'Known' AND TextValue IS NULL AND NumberValue IS NULL AND BoolValue IS NULL) OR
       (State='Known' AND ((ValueType IN ('Text','Enum','Date') AND TextValue IS NOT NULL AND NumberValue IS NULL AND BoolValue IS NULL)
                     OR (ValueType='Number' AND NumberValue IS NOT NULL AND TextValue IS NULL AND BoolValue IS NULL)
                     OR (ValueType='Boolean' AND BoolValue IS NOT NULL AND TextValue IS NULL AND NumberValue IS NULL))))
) WITHOUT ROWID, STRICT;
CREATE TABLE UpgradeProjects(
 Id TEXT PRIMARY KEY, Scope TEXT NOT NULL REFERENCES WorkScopes, Planned TEXT NOT NULL,
 Objective TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE Users(Id TEXT PRIMARY KEY, Organization TEXT NOT NULL REFERENCES Organizations) STRICT;
CREATE TABLE WorkOrderReports(
 Work TEXT PRIMARY KEY REFERENCES WorkOrders, Notes TEXT NOT NULL,
 Actor TEXT NOT NULL REFERENCES Users, Date TEXT NOT NULL
) STRICT;
CREATE TABLE WorkOrders(
 Id TEXT PRIMARY KEY, Plan TEXT UNIQUE NOT NULL REFERENCES MaintenancePlans,
 AssignedTo TEXT REFERENCES Users, Status TEXT NOT NULL CHECK(Status IN ('Unassigned','InProgress','AwaitingReview','Completed')),
 Opened TEXT NOT NULL, Revision INTEGER NOT NULL DEFAULT 0 CHECK(Revision>=0),
 CHECK((AssignedTo IS NULL)=(Status='Unassigned'))
) STRICT;
CREATE TABLE WorkPackages(
 Id TEXT PRIMARY KEY, Design TEXT UNIQUE NOT NULL REFERENCES DesignPackages,
 Started TEXT NOT NULL, Completed TEXT NOT NULL CHECK(Completed >= Started)
) STRICT;
CREATE TABLE WorkPlanBaselines(
 Work TEXT PRIMARY KEY REFERENCES WorkPackages, PlannedStart TEXT NOT NULL, PlannedEnd TEXT NOT NULL,
 EnvironmentalConstraint TEXT, CHECK(PlannedEnd>=PlannedStart)
) STRICT;
CREATE TABLE WorkScopes(
 Id TEXT PRIMARY KEY, Section TEXT NOT NULL REFERENCES Sections, System TEXT NOT NULL,
 Asset TEXT NOT NULL REFERENCES Assets, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE WorkbookBaseline(
 ExportId TEXT NOT NULL REFERENCES ExportSnapshots, Asset TEXT NOT NULL REFERENCES Assets,
 Property TEXT NOT NULL REFERENCES PropertyDefinitions, State TEXT NOT NULL,
 Value TEXT NOT NULL CHECK(json_valid(Value)), Revision INTEGER NOT NULL,
 PRIMARY KEY(ExportId,Asset,Property)
) WITHOUT ROWID, STRICT;
CREATE TABLE WorkbookBaselineColumns(
 ExportId TEXT NOT NULL REFERENCES ExportSnapshots, Property TEXT NOT NULL REFERENCES PropertyDefinitions,
 DefinitionRevision INTEGER NOT NULL, PRIMARY KEY(ExportId,Property)
) WITHOUT ROWID, STRICT;
CREATE TABLE WorkbookFieldRules(
 PropertyKey TEXT PRIMARY KEY REFERENCES PropertyDefinitions, TypeKey TEXT NOT NULL REFERENCES AssetClasses,
 Unit TEXT, Required INTEGER NOT NULL CHECK(Required IN (0,1))
) STRICT;
CREATE TABLE WorkbookImportReceipts(
 Snapshot TEXT NOT NULL REFERENCES ExportSnapshots, WorkbookDigest TEXT NOT NULL,
 SelectionDigest TEXT NOT NULL, ImportId TEXT NOT NULL UNIQUE REFERENCES ImportJobs,
 PRIMARY KEY(Snapshot,WorkbookDigest,SelectionDigest)
) WITHOUT ROWID, STRICT;
CREATE TABLE WorkbookRollbacks(
 ImportId TEXT PRIMARY KEY REFERENCES ImportJobs, Actor TEXT NOT NULL REFERENCES Users, Date TEXT NOT NULL
) STRICT;
CREATE TRIGGER ApprovalImmutable BEFORE UPDATE ON Approvals
 BEGIN SELECT RAISE(ABORT,'Approvals are append only'); END;
CREATE TRIGGER ApprovalPreserve BEFORE DELETE ON Approvals
 BEGIN SELECT RAISE(ABORT,'Approvals are append only'); END;
CREATE TRIGGER AuditImmutable BEFORE UPDATE ON AuditLogs
 BEGIN SELECT RAISE(ABORT,'Audit log is append only'); END;
CREATE TRIGGER AuditPreserve BEFORE DELETE ON AuditLogs
 BEGIN SELECT RAISE(ABORT,'Audit log is append only'); END;
CREATE TRIGGER CdeImmutableRevision BEFORE UPDATE OF Container,Revision,Author,Digest ON ContainerRevisions
 BEGIN SELECT RAISE(ABORT,'Revision identity and digest are immutable'); END;
CREATE TRIGGER CdePreserveRevision BEFORE DELETE ON ContainerRevisions
 BEGIN SELECT RAISE(ABORT,'Archive the revision instead'); END;
CREATE TRIGGER PreserveRevisionBodyDelete BEFORE DELETE ON DocumentRevisionBodies
 BEGIN SELECT RAISE(ABORT,'Document revision body is immutable'); END;
CREATE TRIGGER PreserveRevisionBodyUpdate BEFORE UPDATE ON DocumentRevisionBodies
 BEGIN SELECT RAISE(ABORT,'Create a new revision; previous content is immutable'); END;
CREATE TRIGGER ProtectWorkbookField BEFORE INSERT ON WorkbookFieldRules
 WHEN EXISTS(SELECT 1 FROM PropertyEditPolicy p WHERE p.PropertyKey=NEW.PropertyKey AND p.Mode<>'INSTANCE')
 BEGIN SELECT RAISE(ABORT,'Field is protected by business policy'); END;
CREATE TRIGGER ProtectWorkbookFieldUpdate BEFORE UPDATE ON WorkbookFieldRules
 WHEN EXISTS(SELECT 1 FROM PropertyEditPolicy p WHERE p.PropertyKey=NEW.PropertyKey AND p.Mode<>'INSTANCE')
 BEGIN SELECT RAISE(ABORT,'Field is protected by business policy'); END;
CREATE TRIGGER Protect_AssetAlias_DELETE BEFORE DELETE ON AssetAlias BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_AssetAlias_INSERT BEFORE INSERT ON AssetAlias BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_AssetAlias_UPDATE BEFORE UPDATE ON AssetAlias BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_AssetCounters_DELETE BEFORE DELETE ON AssetCounters BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_AssetCounters_INSERT BEFORE INSERT ON AssetCounters BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_AssetCounters_UPDATE BEFORE UPDATE ON AssetCounters BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_AssetCoverage_DELETE BEFORE DELETE ON AssetCoverage BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_AssetCoverage_INSERT BEFORE INSERT ON AssetCoverage BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_AssetCoverage_UPDATE BEFORE UPDATE ON AssetCoverage BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_AssetRelations_DELETE BEFORE DELETE ON AssetRelations BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_AssetRelations_INSERT BEFORE INSERT ON AssetRelations BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_AssetRelations_UPDATE BEFORE UPDATE ON AssetRelations BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_Assets_DELETE BEFORE DELETE ON Assets BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_Assets_INSERT BEFORE INSERT ON Assets BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_Assets_UPDATE BEFORE UPDATE ON Assets BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_GeometryMeasurements_DELETE BEFORE DELETE ON GeometryMeasurements BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_GeometryMeasurements_INSERT BEFORE INSERT ON GeometryMeasurements BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_GeometryMeasurements_UPDATE BEFORE UPDATE ON GeometryMeasurements BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_ModelBinding_DELETE BEFORE DELETE ON ModelBinding BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_ModelBinding_INSERT BEFORE INSERT ON ModelBinding BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_ModelBinding_UPDATE BEFORE UPDATE ON ModelBinding BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_RegistrySnapshot_DELETE BEFORE DELETE ON RegistrySnapshot BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_RegistrySnapshot_INSERT BEFORE INSERT ON RegistrySnapshot BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE TRIGGER Protect_RegistrySnapshot_UPDATE BEFORE UPDATE ON RegistrySnapshot BEGIN SELECT RAISE(ABORT,'Verified model registry is read-only'); END;
CREATE VIEW EffectiveTypeProperties AS
 SELECT a.AssetId,x.AssetKey,d.PropertyKey,d.Label,d.Stage,d.ValueType,d.Unit,
 tp.State,tp.TextValue,tp.NumberValue,tp.BoolValue,p.Category,p.Source,p.RuleVersion,p.Basis
 FROM AssetTypeAssignments x JOIN Assets a USING(AssetKey) JOIN TypeProperties tp USING(AssetTypeKey)
 JOIN PropertyDefinitions d ON d.PropertyKey=tp.PropertyKey
 JOIN TypeFactProvenance p ON p.AssetTypeKey=tp.AssetTypeKey AND p.PropertyKey=tp.PropertyKey
 WHERE d.Retired=0;
CREATE VIEW OperationalAssets AS
 SELECT a.AssetKey,a.AssetId,CASE WHEN a.Retired=1 OR r.State='Executed' THEN 1 ELSE 0 END AS Retired,
 r.NewStockRef FROM Assets a LEFT JOIN ReplacementRecords r ON r.OldAsset=a.AssetKey;
