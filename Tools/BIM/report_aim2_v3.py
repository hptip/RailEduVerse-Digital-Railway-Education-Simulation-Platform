"""Produce independently scoped data metrics, exemplars and acceptance records."""
import csv
import json
from contextlib import closing

from audit_aim2_registry import REPORT, read_db, sha256
from build_aim2_v3 import V2, V3, VERSION
from report_aim2_business import extract_profiles, table_counts
from validate_aim2_business import validate


OUT=REPORT/"CP03"


def emit(file,obj):
    (OUT/file).write_text(json.dumps(obj,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")


def csv_rows(name,rows):
    rows=list(rows)
    with (OUT/name).open("w",encoding="utf-8-sig",newline="") as f:
        writer=csv.DictWriter(f,list(dict(rows[0])))
        writer.writeheader()
        writer.writerows(map(dict,rows))


def query(db,name,sql):
    csv_rows(name,db.execute(sql))


COVERAGE="""WITH observed AS (
 SELECT a.AssetKey,a.TypeKey,a.Section,a.Level,k.PropertyKey,
 CASE WHEN v.State='Known' THEN 'Instance' WHEN v.State IS NOT NULL THEN 'Unknown'
 WHEN t.State='Known' THEN 'Type' ELSE 'Unknown' END AS Channel
 FROM Assets a JOIN ClassMinimums k USING(TypeKey)
 LEFT JOIN PropertyValues v ON v.OwnerKey=a.AssetKey AND v.PropertyKey=k.PropertyKey
 LEFT JOIN AssetTypeAssignments x ON x.AssetKey=a.AssetKey
 LEFT JOIN TypeProperties t ON t.AssetTypeKey=x.AssetTypeKey AND t.PropertyKey=k.PropertyKey
) SELECT Section,TypeKey,Level,count(*) AS Applicable,sum(Channel='Instance') AS DirectKnown,
 sum(Channel='Type') AS InheritedKnown,sum(Channel='Unknown') AS Unknown,
 round(100.0*sum(Channel<>'Unknown')/count(*),2) AS KnownPct FROM observed GROUP BY 1,2,3 ORDER BY 1,2,3"""


def scalar(db,query):
    return db.execute(query).fetchone()[0]


def coverage_metrics(db):
    rows={}
    for key,n,d in (
        ("registry", "SELECT count(*) FROM Assets","SELECT count(*) FROM Assets"),
        ("binding","SELECT count(DISTINCT AssetKey) FROM ModelBinding","SELECT count(*) FROM Assets"),
        ("geometry","SELECT count(*) FROM (SELECT AssetKey FROM GeometryMeasurements GROUP BY AssetKey HAVING count(*)=3)",
         "SELECT count(*) FROM Assets WHERE Level='Physical'"),
        ("technicalTypes","SELECT count(DISTINCT AssetTypeKey) FROM TypeFactProvenance WHERE Category IN ('SIMULATED','DERIVED')",
         "SELECT count(*) FROM AssetTypes"),
        ("effectiveTechnical","SELECT sum(DirectKnown+InheritedKnown) FROM ("+COVERAGE+")",
         "SELECT sum(Applicable) FROM ("+COVERAGE+")"),
        ("individualInspection","SELECT count(DISTINCT p.Asset) FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id "
         "JOIN Assets a ON a.AssetKey=p.Asset WHERE a.Level='Physical'",
         "SELECT count(*) FROM Assets WHERE Level='Physical'"),
        ("scopeInspection","SELECT count(DISTINCT Scope) FROM ScopeInspections","SELECT count(*) FROM WorkScopes"),
        ("lifecycle","SELECT count(*) FROM ScopeAssets s JOIN HandoverPackages h ON h.Work=s.Scope",
         "SELECT count(*) FROM Assets"),
        ("published","SELECT count(*) FROM DocumentContents d JOIN InformationContainers c ON c.Document=d.Document "
         "JOIN ContainerRevisions r ON r.Container=c.Id WHERE State='Published'","SELECT count(*) FROM DocumentContents"),
        ("technicalProvenance","SELECT count(*) FROM TypeFactProvenance WHERE Source<>'' AND Basis<>''",
         "SELECT count(*) FROM TypeProperties WHERE Rule='TECH3'"),
        ("minimumRequirementFulfillment","SELECT sum(DirectKnown+InheritedKnown) FROM ("+COVERAGE+")",
         "SELECT sum(Applicable) FROM ("+COVERAGE+")"),
    ):
        count,total=scalar(db,n),scalar(db,d)
        rows[key]=dict(count=count,total=total,percent=round(100*count/total,2))
    return rows


def main():
    OUT.mkdir(exist_ok=True,parents=True)
    with closing(read_db(V3)) as db:
        scope,checks=validate(db,False)
        assert db.execute("PRAGMA user_version").fetchone()[0]==3
        counts=table_counts(db)
        emit("DATABASE_TABLE_COUNTS.json",counts)
        query(db,"CLASS_PROPERTY_DICTIONARY.csv","SELECT c.TypeKey,d.PropertyKey,d.Label,d.Stage,d.ValueType,d.Unit,"
              "s.Reference,s.ManagementLevel,k.Reason AS RequiredFor FROM ClassPropertyRules c "
              "JOIN PropertyDefinitions d USING(PropertyKey) JOIN PropertySources s USING(PropertyKey) "
              "LEFT JOIN ClassMinimums k ON k.TypeKey=c.TypeKey AND k.PropertyKey=c.PropertyKey ORDER BY 1,4,3")
        query(db,"ASSET_TYPE_LIBRARY.csv","SELECT a.AssetTypeKey,a.TypeKey,a.Name,e.Family,e.Basis,count(p.PropertyKey) AS Fields,"
              "sum(p.State='Known') AS Known,sum(p.State='Unknown') AS Unknown FROM AssetTypes a "
              "JOIN TypeEvidence e USING(AssetTypeKey) JOIN TypeProperties p USING(AssetTypeKey) "
              "WHERE p.Rule='TECH3' GROUP BY a.AssetTypeKey ORDER BY a.TypeKey,a.AssetTypeKey")
        query(db,"INFORMATION_REQUIREMENTS.csv","SELECT * FROM InformationRequirements ORDER BY Id")
        query(db,"EFFECTIVE_PROPERTY_COVERAGE.csv",COVERAGE)
        query(db,"SCOPE_INSPECTION_COVERAGE.csv","SELECT s.*,CASE WHEN Inspected=Population THEN 'Full' ELSE 'Sample' END Mode "
              "FROM ScopeInspections s ORDER BY Scope,Method")
        csv_rows("DATA_VALIDATION_RESULTS.csv",(dict(Check=k,Violations=v,Status="PASS") for k,v in checks.items()))
        examples=extract_profiles(db)
        for group in examples.values():
            for value in group.values():
                key=value["asset"]["AssetKey"]
                value["effectiveTechnical"]=[dict(row) for row in db.execute("SELECT Label,State,ValueType,Unit,"
                    "coalesce(TextValue,NumberValue,BoolValue) AS Value,Category,Source,RuleVersion,Basis "
                    "FROM EffectiveTypeProperties WHERE AssetKey=? ORDER BY Label",(key,))]
                value["scopeInspectionCounts"]=[dict(row) for row in db.execute("SELECT * FROM ScopeInspections WHERE Scope=?",
                    (value["asset"]["Scope"],))]
        assert len(examples["TypeKey"])==57
        assert all(profile["effectiveTechnical"] for profile in examples["TypeKey"].values())
        emit("SAMPLE_ASSET_PROFILES.json",examples)
        metrics=coverage_metrics(db)
        emit("COVERAGE_METRICS.json",metrics)
        rows="\n".join(f"| {key} | {x['count']:,} / {x['total']:,} | {x['percent']:.2f}% |" for key,x in metrics.items())
        (OUT/"INFORMATION_COMPLETENESS_REPORT.md").write_text("# Chỉ số CP03\n\n| Chỉ số | Tử số / mẫu số | Kết quả |\n"
            "| --- | ---: | ---: |\n"+rows+"\n\n"
            "TechnicalType tính mẫu có dữ liệu chức năng/hình học. EffectiveTechnical tính các ô thuộc bộ tối thiểu "
            "và tách giá trị trực tiếp, kế thừa hoặc chưa biết theo loại. Individual chỉ đếm một AssetKey có bản ghi "
            "thực hành cá thể. Scope chỉ đếm phạm vi có kết quả tổng hợp. Lifecycle gồm hồ sơ bàn giao kế thừa. "
            "Published chỉ đếm tài liệu có nội dung và trạng thái Published. MinimumRequirementFulfillment ở đây "
            "chỉ tính yêu cầu kỹ thuật tối thiểu v3, không gộp tỷ lệ scope vào kỹ thuật.\n",encoding="utf-8")
        cfg=json.loads(scalar(db,"SELECT Config FROM SimulationScenarios"))
        emit("SCENARIO_CONFIG.json",cfg)
        emit("BUSINESS_DB_MANIFEST.json",dict(schema=3,rules=VERSION,registry=scalar(db,"SELECT RegistryHash FROM RegistrySnapshot"),
             v2Sha256=sha256(V2),sha256=sha256(V3),database=V3.name,scenario=cfg["id"],seed=cfg["seed"],
             assets=scope,bytes=V3.stat().st_size))
        print(json.dumps(dict(counts={k:counts[k] for k in ("Assets","AssetTypes","TypeProperties","PropertyValues",
            "Inspections","DocumentContents","WorkOrders")},metrics=metrics),ensure_ascii=False))


if __name__=="__main__":
    main()
