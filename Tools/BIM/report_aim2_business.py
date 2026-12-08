"""Export CP02 evidence from the tested pilot and full database."""
import csv
import datetime as dt
import json
from contextlib import closing

from audit_aim2_registry import BACKUP, REPORT, read_db, sha256
from build_aim2_business import HERE, RULES
from validate_aim2_business import validate


PILOT=BACKUP/"AIM2_BusinessPilot_v2.sqlite"
FULL=BACKUP/"AIM2_BusinessShadow_v2.sqlite"


def data(db, sql, *args):
    return [dict(row) for row in db.execute(sql,args)]


def emit(name,value):
    (REPORT/name).write_text(json.dumps(value,indent=2,ensure_ascii=False)+"\n",encoding="utf-8")


def csv_rows(name,rows):
    rows=list(rows)
    with (REPORT/name).open("w",newline="",encoding="utf-8-sig") as f:
        writer=csv.DictWriter(f,list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)


def table_counts(db):
    return {name:db.execute(f"SELECT count(*) FROM {name}").fetchone()[0] for name, in db.execute(
        "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name")}


def profile(db,key):
    group=data(db,"SELECT a.*,s.Scope,t.Name AS AssignedType FROM Assets a JOIN ScopeAssets s ON s.Asset=a.AssetKey "
               "JOIN AssetTypeAssignments x USING(AssetKey) JOIN AssetTypes t USING(AssetTypeKey) WHERE AssetKey=?",key)[0]
    scope=group["Scope"]
    return {
        "asset":group,
        "binding":data(db,"SELECT * FROM ModelBinding WHERE AssetKey=?",key),
        "geometry":data(db,"SELECT Axis,ExtentMm,Method FROM GeometryMeasurements WHERE AssetKey=? ORDER BY Axis",key),
        "typeProperties":data(db,"SELECT d.Label,t.ValueType,t.State,t.TextValue,t.NumberValue,t.BoolValue,t.Rule "
                              "FROM TypeProperties t JOIN PropertyDefinitions d USING(PropertyKey) "
                              "JOIN AssetTypeAssignments x USING(AssetTypeKey) WHERE x.AssetKey=?",key),
        "assetProperties":data(db,"SELECT d.Label,v.State,v.NumberValue,v.BoolValue,v.TextValue,v.Provenance,v.Revision "
                               "FROM PropertyValues v JOIN PropertyDefinitions d USING(PropertyKey) WHERE OwnerKey=?",key),
        "inheritedScope":data(db,"SELECT s.Id,p.Objective,d.Approved,w.Completed,q.Checked,a.Accepted,h.HandedOver,"
                             "o.Commissioned FROM WorkScopes s JOIN PlanningRecords p ON p.Scope=s.Id "
                             "JOIN DesignPackages d ON d.Scope=s.Id JOIN WorkPackages w ON w.Design=d.Id "
                             "JOIN QualityChecks q ON q.Work=w.Id JOIN AcceptanceRecords a ON a.Work=w.Id "
                             "JOIN HandoverPackages h ON h.Work=w.Id JOIN OperationalRecords o ON o.Work=w.Id WHERE s.Id=?",scope),
        "installation":data(db,"SELECT b.Id AS Batch,b.Available,i.Installed,i.Rule FROM InstallationAssets x "
                           "JOIN InstallationRecords i ON i.Id=x.Installation JOIN MaterialBatches b ON b.Id=i.Batch "
                           "WHERE x.Asset=?",key),
        "inspections":data(db,"SELECT p.Due,i.Performed,i.Assessment,d.Subject,d.Unit,m.NumericValue,m.BoolValue,"
                          "m.TextValue,i.Rule FROM InspectionPlans p JOIN InspectionMethods d ON d.Id=p.Method "
                          "LEFT JOIN Inspections i ON i.Plan=p.Id LEFT JOIN Measurements m ON m.Inspection=i.Id WHERE p.Asset=?",key),
        "workOrders":data(db,"SELECT d.Status AS Defect,w.Status AS Work,w.Opened,w.Revision,r.Result "
                          "FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id JOIN Defects d ON d.Inspection=i.Id "
                          "JOIN MaintenancePlans mp ON mp.Defect=d.Id JOIN WorkOrders w ON w.Plan=mp.Id "
                          "LEFT JOIN MaintenanceResults r ON r.WorkOrder=w.Id WHERE p.Asset=?",key),
        "documents":data(db,"SELECT d.Id,d.Name,d.Stage,d.Issued,r.State,r.Revision,d.Rule FROM Documents d "
                         "JOIN InformationContainers c ON c.Document=d.Id JOIN ContainerRevisions r ON r.Container=c.Id "
                         "WHERE d.Scope=?",scope),
        "upgrade":data(db,"SELECT Id,Planned,Objective,Rule FROM UpgradeProjects WHERE Scope=?",scope),
    }


def extract_profiles(db):
    result={}
    for field in ("TypeKey","System","Section"):
        keys=data(db,f"""WITH ranked AS (
          SELECT a.{field} AS Category,a.AssetKey,row_number() OVER (PARTITION BY a.{field}
          ORDER BY EXISTS(SELECT 1 FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id
           WHERE p.Asset=a.AssetKey AND i.Assessment='Defect') DESC,
           EXISTS(SELECT 1 FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id WHERE p.Asset=a.AssetKey) DESC,
           a.AssetId) AS rank
          FROM Assets a JOIN ScopeAssets s ON s.Asset=a.AssetKey
          WHERE (?<>'Section' OR a.Section<>'D00'))
          SELECT Category,AssetKey FROM ranked WHERE rank=1 ORDER BY Category""",field)
        result[field]={r["Category"]:profile(db,r["AssetKey"]) for r in keys}
    assert len(result["TypeKey"])==57 and len(result["Section"])==6
    return result


COVERAGE = """
WITH evidence AS (
 SELECT a.AssetKey,a.Section,a.Level,a.TypeKey,r.Stage,r.Id,r.Required,
 CASE r.Evidence
 WHEN 'Type' THEN EXISTS(SELECT 1 FROM AssetTypeAssignments x JOIN TypeProperties p USING(AssetTypeKey)
                         WHERE x.AssetKey=a.AssetKey AND p.PropertyKey=r.PropertyKey AND p.State='Known')
 WHEN 'Planning' THEN EXISTS(SELECT 1 FROM PlanningRecords p WHERE p.Scope=s.Scope)
 WHEN 'Design' THEN EXISTS(SELECT 1 FROM DesignPackages d WHERE d.Scope=s.Scope)
 WHEN 'Handover' THEN EXISTS(SELECT 1 FROM HandoverPackages h WHERE h.Work=s.Scope)
 WHEN 'CDE' THEN EXISTS(SELECT 1 FROM Approvals x WHERE x.Container=s.Scope AND x.Action='Publish')
 WHEN 'Inspection' THEN EXISTS(SELECT 1 FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id
   JOIN Assets inspected ON inspected.AssetKey=p.Asset
   WHERE p.Scope=s.Scope AND inspected.TypeKey=a.TypeKey)
 ELSE EXISTS(SELECT 1 FROM PropertyValues v WHERE v.OwnerKey=a.AssetKey AND v.PropertyKey=r.PropertyKey AND v.State='Known')
 END AS Met
 FROM ScopeAssets s JOIN Assets a ON a.AssetKey=s.Asset
 JOIN InformationRequirements r ON r.TypeKey IS NULL OR a.TypeKey=r.TypeKey
)
SELECT Section,Level,TypeKey,Stage,sum(Required) AS Required,
       sum(Required*Met) AS RequiredMet,count(*)-sum(Required) AS Optional,sum((1-Required)*Met) AS OptionalMet
FROM evidence GROUP BY Section,Level,TypeKey,Stage ORDER BY 1,2,3,4
"""


def finish():
    with closing(read_db(PILOT)) as pilot, closing(read_db(FULL)) as full:
        n_p,p_checks=validate(pilot,True)
        n_f,f_checks=validate(full,False)
        counts={"pilot":table_counts(pilot),"full":table_counts(full)}
        emit("DATABASE_TABLE_COUNTS.json",counts)
        csv_rows("DATA_VALIDATION_RESULTS.csv",(
            dict(Check=name,PilotViolations=p_checks[name],FullViolations=f_checks[name],Status="PASS") for name in f_checks))
        csv_rows("CLASS_PROPERTY_DICTIONARY.csv",data(full,
            "SELECT r.TypeKey,d.PropertyKey,d.Stage,d.Label,d.ValueType,d.Unit,s.ManagementLevel,s.Reference "
            "FROM ClassPropertyRules r JOIN PropertyDefinitions d USING(PropertyKey) "
            "JOIN PropertySources s USING(PropertyKey) ORDER BY 1,3,4"))
        csv_rows("CLASS_STAGE_COVERAGE.csv",data(full,COVERAGE))
        csv_rows("ASSET_TYPE_LIBRARY.csv",data(full,"SELECT t.*,e.Family,e.Basis,e.Rule,count(x.AssetKey) AS Assignments "
                 "FROM AssetTypes t JOIN TypeEvidence e USING(AssetTypeKey) "
                 "JOIN AssetTypeAssignments x USING(AssetTypeKey) GROUP BY t.AssetTypeKey ORDER BY t.TypeKey,t.AssetTypeKey"))
        for table,name in (("InspectionMethods","INSPECTION_MEASUREMENT_LIBRARY"),("DefectTypes","DEFECT_TYPE_LIBRARY"),
                           ("MaintenanceTasks","MAINTENANCE_TASK_LIBRARY"),("InformationRequirements","INFORMATION_REQUIREMENTS")):
            csv_rows(name+".csv",data(full,f"SELECT * FROM {table} ORDER BY 1"))
        emit("SAMPLE_ASSET_PROFILES.json",extract_profiles(full))
        csv_rows("PROVENANCE_SAMPLES.csv",data(full,"SELECT a.AssetId,p.Label,v.Provenance,e.Inspection,m.Rule,d.Reference "
                 "FROM AssetPropertyEvidence e JOIN PropertyValues v ON v.OwnerKey=e.Asset AND v.PropertyKey=e.Property "
                 "JOIN Assets a ON a.AssetKey=e.Asset JOIN PropertyDefinitions p ON p.PropertyKey=e.Property "
                 "JOIN Measurements m ON m.Inspection=e.Inspection JOIN Inspections i ON i.Id=m.Inspection "
                 "JOIN InspectionPlans q ON q.Id=i.Plan JOIN InspectionMethods d ON d.Id=q.Method ORDER BY a.AssetId"))
        emit("GENERATION_RULES.json",RULES)
        emit("TECHNICAL_RULES.json",json.loads((HERE/"aim2_technical_v2.json").read_text(encoding="utf-8")))
        cfg=json.loads((HERE/"aim2_scenario_v2.json").read_text(encoding="utf-8"))
        emit("SCENARIO_CONFIG.json",cfg)
        fingerprint=full.execute("SELECT RegistryHash FROM RegistrySnapshot").fetchone()[0]
        emit("BUSINESS_DB_MANIFEST.json",dict(schema=2,registry=fingerprint,scenario=cfg["id"],seed=cfg["seed"],
             database=FULL.name,sha256=sha256(FULL),generatedUtc=dt.datetime.fromtimestamp(FULL.stat().st_mtime,dt.timezone.utc).isoformat(),
             bytes=FULL.stat().st_size,pilotAssets=n_p,fullAssets=n_f))
    print(json.dumps({k:counts["full"][k] for k in (
        "Assets","AssetTypes","AssetTypeAssignments","PropertyDefinitions","PropertyValues","InformationRequirements",
        "Inspections","WorkOrders","MaterialBatches","InstallationRecords","LifecycleEvents")},ensure_ascii=False))


if __name__=="__main__":
    finish()
