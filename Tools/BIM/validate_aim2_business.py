"""Validate business coverage against the v1 registry and immutable input checkpoint."""
import sqlite3
from contextlib import closing
from pathlib import Path

from audit_aim2_registry import integrity, read_db
from build_aim2_business import V1
from build_aim2_shadow import IDENTITY


CHECKS = {
    "Asset type is applicable": """SELECT count(*) FROM AssetTypeAssignments x JOIN Assets a ON a.AssetKey=x.AssetKey
        JOIN AssetTypes t USING(AssetTypeKey) WHERE t.TypeKey<>a.TypeKey""",
    "Scope corresponds to section and system": """SELECT count(*) FROM ScopeAssets x JOIN Assets a ON a.AssetKey=x.Asset
        JOIN WorkScopes s ON s.Id=x.Scope WHERE a.Section<>s.Section OR a.System<>s.System""",
    "Installation follows availability and belongs to design scope": """SELECT count(*) FROM InstallationRecords i
        JOIN MaterialBatches b ON b.Id=i.Batch JOIN WorkPackages w ON w.Id=i.Work JOIN DesignPackages d ON d.Id=w.Design
        WHERE i.Installed<b.Available OR i.Installed<w.Started OR i.Installed>w.Completed OR b.Scope<>d.Scope""",
    "Installation asset and batch type agree": """SELECT count(*) FROM InstallationAssets x
        JOIN InstallationRecords i ON i.Id=x.Installation JOIN MaterialBatches b ON b.Id=i.Batch
        JOIN Materials m ON m.Id=b.Material JOIN AssetTypeAssignments t ON t.AssetKey=x.Asset
        WHERE m.AssetTypeKey<>t.AssetTypeKey""",
    "Design precedes work": """SELECT count(*) FROM WorkPackages w JOIN DesignPackages d ON d.Id=w.Design
        JOIN PlanningRecords p ON p.Scope=d.Scope WHERE p.Approved>d.Approved OR d.Approved>w.Started""",
    "Quality then acceptance then handover then service": """SELECT count(*) FROM WorkPackages w
        JOIN QualityChecks q ON q.Work=w.Id JOIN AcceptanceRecords a ON a.Work=w.Id
        JOIN HandoverPackages h ON h.Work=w.Id JOIN OperationalRecords o ON o.Work=w.Id
        WHERE w.Completed>q.Checked OR q.Checked>a.Accepted OR a.Accepted>h.HandedOver OR h.HandedOver>o.Commissioned""",
    "Inspection matches an applicable method and operating period": """SELECT count(*) FROM Inspections i
        JOIN InspectionPlans p ON p.Id=i.Plan JOIN InspectionMethods m ON m.Id=p.Method JOIN Assets a ON a.AssetKey=p.Asset
        JOIN OperationalRecords o ON o.Work=p.Scope JOIN SimulationScenarios sc
        WHERE a.TypeKey<>m.TypeKey OR i.Performed<o.Commissioned OR i.Performed>sc.AsOf""",
    "Inspection has only one measurement with correct units/type and attribution": """SELECT count(*) FROM Inspections i
        JOIN InspectionPlans p ON p.Id=i.Plan JOIN InspectionMethods m ON m.Id=p.Method
        LEFT JOIN Measurements v ON v.Inspection=i.Id WHERE v.Inspection IS NULL OR
        (m.ValueType='Number' AND (v.NumericValue IS NULL OR length(m.Unit)=0 OR m.Unit IS NULL)) OR
        (m.ValueType='Boolean' AND v.BoolValue IS NULL) OR (m.ValueType='Text' AND v.TextValue IS NULL)""",
    "Defects use the inspection method": """SELECT count(*) FROM Defects d JOIN Inspections i ON i.Id=d.Inspection
        JOIN InspectionPlans p ON p.Id=i.Plan WHERE p.Method<>d.Method OR i.Assessment<>'Defect'""",
    "Completed maintenance has independent verification": """SELECT count(*) FROM WorkOrders w
        JOIN MaintenancePlans p ON p.Id=w.Plan JOIN Defects d ON d.Id=p.Defect
        LEFT JOIN MaintenanceResults r ON r.WorkOrder=w.Id WHERE w.Status='Completed'
        AND (r.VerifiedBy IS NULL OR r.VerifiedBy=w.AssignedTo OR d.Status<>'Resolved' OR r.Performed<w.Opened)""",
    "Costs occur once at the work order scope": """SELECT count(*) FROM CostRecords c JOIN WorkOrders w ON w.Id=c.WorkOrder
        JOIN MaintenancePlans mp ON mp.Id=w.Plan JOIN Defects d ON d.Id=mp.Defect
        JOIN Inspections i ON i.Id=d.Inspection JOIN InspectionPlans p ON p.Id=i.Plan
        WHERE w.Status<>'Completed' OR c.Scope<>p.Scope""",
    "Approval actor and scope are valid": """SELECT count(*) FROM Approvals a JOIN ContainerRevisions r USING(Container,Revision)
        JOIN InformationContainers c ON c.Id=r.Container JOIN Documents d ON d.Id=c.Document JOIN WorkScopes s ON s.Id=d.Scope
        LEFT JOIN Responsibilities x ON x.UserId=a.Actor AND x.Section=s.Section
         AND x.Role=CASE WHEN a.Action IN ('Share','Return') THEN 'Reviewer' ELSE 'Publisher' END
        WHERE a.Actor=r.Author OR x.UserId IS NULL""",
    "Published or archived revisions have approval": """SELECT count(*) FROM ContainerRevisions r
        WHERE State IN ('Published','Archive') AND NOT EXISTS(SELECT 1 FROM Approvals a
        WHERE a.Container=r.Container AND a.Revision=r.Revision AND a.Action='Publish')""",
    "Every simulated property traces to its source measurement": """SELECT count(*) FROM PropertyValues v
        LEFT JOIN AssetPropertyEvidence f ON f.Asset=v.OwnerKey AND f.Property=v.PropertyKey
        LEFT JOIN Measurements m ON m.Inspection=f.Inspection
        WHERE v.Provenance='SIMULATED' AND (m.Inspection IS NULL OR m.NumericValue IS NOT v.NumberValue
           OR m.BoolValue IS NOT v.BoolValue OR m.TextValue IS NOT v.TextValue)""",
}


def validate(db, pilot):
    integrity(db)
    db.execute("ATTACH DATABASE ? AS v1",(V1.resolve().as_uri()+"?mode=ro",))
    for table in (*IDENTITY,"GeometryMeasurements","RegistrySnapshot"):
        for first,second in (("main","v1"),("v1","main")):
            if db.execute(f"SELECT * FROM {first}.{table} EXCEPT SELECT * FROM {second}.{table} LIMIT 1").fetchone():
                raise AssertionError(f"{table} differs from v1")
    db.execute("DETACH DATABASE v1")
    result={name:db.execute(query).fetchone()[0] for name,query in CHECKS.items()}
    if any(result.values()):
        raise AssertionError(result)
    scope_count=db.execute("SELECT count(*) FROM ScopeAssets").fetchone()[0]
    counts=dict(db.execute("SELECT Level,count(*) FROM Assets a JOIN ScopeAssets s ON s.Asset=a.AssetKey GROUP BY Level"))
    assert all(counts.get(level,0)>0 for level in ("Route","Section","Facility","System","Assembly","Physical"))
    assert db.execute("SELECT count(DISTINCT TypeKey) FROM Assets JOIN AssetTypeAssignments USING(AssetKey)").fetchone()[0]==57
    assert db.execute("SELECT count(*) FROM AssetTypeAssignments").fetchone()[0]==scope_count
    assert db.execute("SELECT count(*) FROM Assets a JOIN ScopeAssets s ON s.Asset=a.AssetKey "
                      "WHERE a.TypeKey='STA/Station'").fetchone()[0]==2
    assert db.execute("SELECT count(DISTINCT a.Section) FROM Assets a JOIN ScopeAssets s ON s.Asset=a.AssetKey").fetchone()[0]==7
    assert (scope_count<49208 if pilot else scope_count==49208)
    return scope_count,result


if __name__=="__main__":
    import argparse
    import json
    parser=argparse.ArgumentParser()
    parser.add_argument("database",type=Path)
    parser.add_argument("--pilot",action="store_true")
    args=parser.parse_args()
    with closing(read_db(args.database)) as connection:
        print(json.dumps(validate(connection,args.pilot),ensure_ascii=False))
