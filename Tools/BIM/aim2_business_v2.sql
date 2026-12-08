PRAGMA user_version = 2;
CREATE TABLE SimulationScenarios(
 Id TEXT PRIMARY KEY, Seed INTEGER NOT NULL, RuleVersion TEXT NOT NULL,
 AsOf TEXT NOT NULL, Config TEXT NOT NULL CHECK(json_valid(Config))
) STRICT;
CREATE TABLE GenerationRules(
 Id TEXT PRIMARY KEY, Scenario TEXT NOT NULL REFERENCES SimulationScenarios,
 Source TEXT NOT NULL, Description TEXT NOT NULL
) STRICT;
CREATE TABLE Organizations(Id TEXT PRIMARY KEY, Name TEXT NOT NULL) STRICT;
CREATE TABLE Projects(
 Id TEXT PRIMARY KEY, Name TEXT NOT NULL, Root TEXT UNIQUE NOT NULL REFERENCES Assets,
 Scenario TEXT NOT NULL REFERENCES SimulationScenarios
) STRICT;
CREATE TABLE Sections(
 Id TEXT PRIMARY KEY, Project TEXT NOT NULL REFERENCES Projects, Asset TEXT UNIQUE REFERENCES Assets
) STRICT;
CREATE TABLE Users(Id TEXT PRIMARY KEY, Organization TEXT NOT NULL REFERENCES Organizations) STRICT;
CREATE TABLE Responsibilities(
 UserId TEXT NOT NULL REFERENCES Users, Section TEXT NOT NULL REFERENCES Sections,
 Role TEXT NOT NULL CHECK(Role IN ('Author','Reviewer','Publisher','Operator')),
 PRIMARY KEY(UserId,Section,Role)
) WITHOUT ROWID, STRICT;
CREATE TABLE PropertySources(
 PropertyKey TEXT PRIMARY KEY REFERENCES PropertyDefinitions, Reference TEXT NOT NULL,
 ManagementLevel TEXT NOT NULL
) STRICT;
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
CREATE TABLE TypeEvidence(
 AssetTypeKey TEXT PRIMARY KEY REFERENCES AssetTypes, Family TEXT NOT NULL, Basis TEXT NOT NULL,
 Rule TEXT NOT NULL REFERENCES GenerationRules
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
CREATE TABLE WorkScopes(
 Id TEXT PRIMARY KEY, Section TEXT NOT NULL REFERENCES Sections, System TEXT NOT NULL,
 Asset TEXT NOT NULL REFERENCES Assets, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE ScopeAssets(
 Scope TEXT NOT NULL REFERENCES WorkScopes, Asset TEXT PRIMARY KEY REFERENCES Assets
) STRICT;
CREATE INDEX ScopeAssetsByScope ON ScopeAssets(Scope);
CREATE TABLE PlanningRecords(
 Scope TEXT PRIMARY KEY REFERENCES WorkScopes, Approved TEXT NOT NULL,
 Objective TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE DesignPackages(
 Id TEXT PRIMARY KEY, Scope TEXT UNIQUE NOT NULL REFERENCES WorkScopes, Approved TEXT NOT NULL,
 Revision INTEGER NOT NULL, Description TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE Materials(
 Id TEXT PRIMARY KEY, AssetTypeKey TEXT UNIQUE NOT NULL REFERENCES AssetTypes,
 Description TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE MaterialBatches(
 Id TEXT PRIMARY KEY, Material TEXT NOT NULL REFERENCES Materials,
 Supplier TEXT NOT NULL REFERENCES Organizations, Scope TEXT NOT NULL REFERENCES WorkScopes,
 Available TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules,
 UNIQUE(Material,Scope)
) STRICT;
CREATE TABLE WorkPackages(
 Id TEXT PRIMARY KEY, Design TEXT UNIQUE NOT NULL REFERENCES DesignPackages,
 Started TEXT NOT NULL, Completed TEXT NOT NULL CHECK(Completed >= Started)
) STRICT;
CREATE TABLE InstallationRecords(
 Id TEXT PRIMARY KEY, Work TEXT NOT NULL REFERENCES WorkPackages, Batch TEXT NOT NULL REFERENCES MaterialBatches,
 Installed TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules, UNIQUE(Work,Batch)
) STRICT;
CREATE TABLE InstallationAssets(
 Asset TEXT PRIMARY KEY REFERENCES Assets, Installation TEXT NOT NULL REFERENCES InstallationRecords
) STRICT;
CREATE INDEX InstallationAssetsByInstall ON InstallationAssets(Installation);
CREATE TABLE QualityChecks(
 Work TEXT PRIMARY KEY REFERENCES WorkPackages, Checked TEXT NOT NULL, Method TEXT NOT NULL,
 Result TEXT NOT NULL CHECK(Result IN ('AcceptedForTraining','Rework'))
) STRICT;
CREATE TABLE AcceptanceRecords(
 Work TEXT PRIMARY KEY REFERENCES QualityChecks(Work), Accepted TEXT NOT NULL,
 Reviewer TEXT NOT NULL REFERENCES Users
) STRICT;
CREATE TABLE HandoverPackages(
 Work TEXT PRIMARY KEY REFERENCES AcceptanceRecords(Work), HandedOver TEXT NOT NULL,
 Operator TEXT NOT NULL REFERENCES Users
) STRICT;
CREATE TABLE OperationalRecords(
 Work TEXT PRIMARY KEY REFERENCES HandoverPackages(Work), Commissioned TEXT NOT NULL
) STRICT;
CREATE TABLE InspectionMethods(
 Id TEXT PRIMARY KEY, TypeKey TEXT NOT NULL REFERENCES AssetClasses, Subject TEXT NOT NULL,
 ValueType TEXT NOT NULL CHECK(ValueType IN ('Number','Boolean','Text')), Unit TEXT,
 Technique TEXT NOT NULL, Reference TEXT NOT NULL
) STRICT;
CREATE TABLE DefectTypes(
 Method TEXT PRIMARY KEY REFERENCES InspectionMethods, Label TEXT NOT NULL, Diagnosis TEXT NOT NULL
) STRICT;
CREATE TABLE MaintenanceTasks(
 Method TEXT PRIMARY KEY REFERENCES DefectTypes, Task TEXT NOT NULL, Acceptance TEXT NOT NULL
) STRICT;
CREATE TABLE InspectionPlans(
 Id TEXT PRIMARY KEY, Asset TEXT NOT NULL REFERENCES Assets, Method TEXT NOT NULL REFERENCES InspectionMethods,
 Scope TEXT NOT NULL REFERENCES WorkScopes, Due TEXT NOT NULL
) STRICT;
CREATE INDEX InspectionPlansByScope ON InspectionPlans(Scope,Method,Asset);
CREATE TABLE Inspections(
 Id TEXT PRIMARY KEY, Plan TEXT NOT NULL REFERENCES InspectionPlans,
 Performed TEXT NOT NULL, Operator TEXT NOT NULL REFERENCES Users,
 Assessment TEXT NOT NULL CHECK(Assessment IN ('Normal','Watch','Defect')),
 Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE UNIQUE INDEX InspectionPerVisit ON Inspections(Plan,Performed);
CREATE TABLE Measurements(
 Inspection TEXT PRIMARY KEY REFERENCES Inspections,
 NumericValue REAL, BoolValue INTEGER CHECK(BoolValue IN (0,1)), TextValue TEXT,
 Rule TEXT NOT NULL REFERENCES GenerationRules,
 CHECK((NumericValue IS NOT NULL)+(BoolValue IS NOT NULL)+(TextValue IS NOT NULL)=1)
) STRICT;
CREATE TABLE AssetPropertyEvidence(
 Asset TEXT NOT NULL, Property TEXT NOT NULL, Inspection TEXT NOT NULL REFERENCES Inspections,
 PRIMARY KEY(Asset,Property), FOREIGN KEY(Asset,Property) REFERENCES PropertyValues(OwnerKey,PropertyKey)
) WITHOUT ROWID, STRICT;
CREATE TABLE Defects(
 Id TEXT PRIMARY KEY, Inspection TEXT UNIQUE NOT NULL REFERENCES Inspections,
 Method TEXT NOT NULL REFERENCES DefectTypes, Status TEXT NOT NULL CHECK(Status IN ('Open','Resolved'))
) STRICT;
CREATE TABLE MaintenancePlans(
 Id TEXT PRIMARY KEY, Defect TEXT UNIQUE NOT NULL REFERENCES Defects, Target TEXT NOT NULL
) STRICT;
CREATE TABLE WorkOrders(
 Id TEXT PRIMARY KEY, Plan TEXT UNIQUE NOT NULL REFERENCES MaintenancePlans,
 AssignedTo TEXT REFERENCES Users, Status TEXT NOT NULL CHECK(Status IN ('Unassigned','InProgress','AwaitingReview','Completed')),
 Opened TEXT NOT NULL, Revision INTEGER NOT NULL DEFAULT 0 CHECK(Revision>=0),
 CHECK((AssignedTo IS NULL)=(Status='Unassigned'))
) STRICT;
CREATE TABLE MaintenanceResults(
 WorkOrder TEXT PRIMARY KEY REFERENCES WorkOrders, Performed TEXT NOT NULL, Result TEXT NOT NULL,
 VerifiedBy TEXT REFERENCES Users
) STRICT;
CREATE TABLE Budgets(
 Scope TEXT PRIMARY KEY REFERENCES WorkScopes, Currency TEXT NOT NULL, Amount INTEGER NOT NULL CHECK(Amount>=0)
) STRICT;
CREATE TABLE CostRecords(
 WorkOrder TEXT PRIMARY KEY REFERENCES WorkOrders, Scope TEXT NOT NULL REFERENCES Budgets,
 Amount INTEGER NOT NULL CHECK(Amount>=0)
) STRICT;
CREATE TABLE UpgradeProjects(
 Id TEXT PRIMARY KEY, Scope TEXT NOT NULL REFERENCES WorkScopes, Planned TEXT NOT NULL,
 Objective TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE ReplacementStock(
 Id TEXT PRIMARY KEY, TypeKey TEXT NOT NULL REFERENCES AssetClasses,
 Available TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE ReplacementRecords(
 Id TEXT PRIMARY KEY, Upgrade TEXT NOT NULL REFERENCES UpgradeProjects,
 OldAsset TEXT NOT NULL UNIQUE REFERENCES Assets, NewStockRef TEXT NOT NULL UNIQUE REFERENCES ReplacementStock,
 State TEXT NOT NULL CHECK(State IN ('Planned','Executed')), Executed TEXT,
 CHECK((Executed IS NULL)=(State='Planned'))
) STRICT;
CREATE VIEW OperationalAssets AS
 SELECT a.AssetKey,a.AssetId,CASE WHEN a.Retired=1 OR r.State='Executed' THEN 1 ELSE 0 END AS Retired,
 r.NewStockRef FROM Assets a LEFT JOIN ReplacementRecords r ON r.OldAsset=a.AssetKey;
CREATE TABLE Risks(
 Id TEXT PRIMARY KEY, Scope TEXT NOT NULL REFERENCES WorkScopes, Hazard TEXT NOT NULL, Control TEXT NOT NULL
) STRICT;
CREATE TABLE Incidents(
 Id TEXT PRIMARY KEY, Risk TEXT NOT NULL REFERENCES Risks, Occurred TEXT NOT NULL, Description TEXT NOT NULL
) STRICT;
CREATE TABLE Documents(
 Id TEXT PRIMARY KEY, Scope TEXT NOT NULL REFERENCES WorkScopes, Name TEXT NOT NULL,
 Stage TEXT NOT NULL, Issued TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE TABLE DocumentLinks(
 Document TEXT NOT NULL REFERENCES Documents, Asset TEXT NOT NULL REFERENCES Assets,
 PRIMARY KEY(Document,Asset)
) WITHOUT ROWID, STRICT;
CREATE TABLE InformationContainers(
 Id TEXT PRIMARY KEY, Document TEXT UNIQUE NOT NULL REFERENCES Documents
) STRICT;
CREATE TABLE ContainerRevisions(
 Container TEXT NOT NULL REFERENCES InformationContainers, Revision INTEGER NOT NULL CHECK(Revision>0),
 Author TEXT NOT NULL REFERENCES Users, Digest TEXT NOT NULL, State TEXT NOT NULL
 CHECK(State IN ('WIP','Shared','Published','Archive')), Updated TEXT NOT NULL,
 PRIMARY KEY(Container,Revision)
) WITHOUT ROWID, STRICT;
CREATE TABLE Approvals(
 Container TEXT NOT NULL, Revision INTEGER NOT NULL, Action TEXT NOT NULL CHECK(Action IN ('Share','Return','Publish','Archive')),
 Actor TEXT NOT NULL REFERENCES Users, Date TEXT NOT NULL, Reason TEXT NOT NULL,
 Id INTEGER PRIMARY KEY, FOREIGN KEY(Container,Revision) REFERENCES ContainerRevisions(Container,Revision)
) STRICT;
CREATE TABLE LifecycleEvents(
 Id TEXT PRIMARY KEY, Asset TEXT NOT NULL REFERENCES Assets, Date TEXT NOT NULL, Stage TEXT NOT NULL,
 Subject TEXT NOT NULL, Rule TEXT NOT NULL REFERENCES GenerationRules
) STRICT;
CREATE INDEX EventsByAsset ON LifecycleEvents(Asset,Date);
CREATE TABLE AuditLogs(
 Id INTEGER PRIMARY KEY, Actor TEXT NOT NULL REFERENCES Users, Entity TEXT NOT NULL, Action TEXT NOT NULL,
 OldState TEXT NOT NULL, NewState TEXT NOT NULL, Date TEXT NOT NULL
) STRICT;
CREATE TRIGGER CdeImmutableRevision BEFORE UPDATE OF Container,Revision,Author,Digest ON ContainerRevisions
 BEGIN SELECT RAISE(ABORT,'Revision identity and digest are immutable'); END;
CREATE TRIGGER CdePreserveRevision BEFORE DELETE ON ContainerRevisions
 BEGIN SELECT RAISE(ABORT,'Archive the revision instead'); END;
CREATE TRIGGER ApprovalPreserve BEFORE DELETE ON Approvals
 BEGIN SELECT RAISE(ABORT,'Approvals are append only'); END;
CREATE TRIGGER ApprovalImmutable BEFORE UPDATE ON Approvals
 BEGIN SELECT RAISE(ABORT,'Approvals are append only'); END;
CREATE TRIGGER AuditPreserve BEFORE DELETE ON AuditLogs
 BEGIN SELECT RAISE(ABORT,'Audit log is append only'); END;
CREATE TRIGGER AuditImmutable BEFORE UPDATE ON AuditLogs
 BEGIN SELECT RAISE(ABORT,'Audit log is append only'); END;
CREATE TABLE ExportSnapshots(
 Id TEXT PRIMARY KEY, RegistryHash TEXT NOT NULL, Revision INTEGER NOT NULL,
 Actor TEXT NOT NULL REFERENCES Users, Scope TEXT NOT NULL REFERENCES WorkScopes
) STRICT;
CREATE TABLE ImportJobs(
 Id TEXT PRIMARY KEY, Snapshot TEXT NOT NULL REFERENCES ExportSnapshots, Digest TEXT NOT NULL,
 Status TEXT NOT NULL CHECK(Status IN ('Preview','Rejected','Applied')), UNIQUE(Snapshot,Digest)
) STRICT;
CREATE TABLE ImportChanges(
 ImportId TEXT NOT NULL REFERENCES ImportJobs, Asset TEXT NOT NULL REFERENCES Assets,
 Property TEXT NOT NULL REFERENCES PropertyDefinitions, BaseRevision INTEGER NOT NULL,
 Proposal TEXT NOT NULL CHECK(json_valid(Proposal)), PRIMARY KEY(ImportId,Asset,Property)
) WITHOUT ROWID, STRICT;
