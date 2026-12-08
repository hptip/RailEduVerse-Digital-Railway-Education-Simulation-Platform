"""Export CP04 design assumptions, data quality and profile evidence."""
import csv
import json
from contextlib import closing

from audit_aim2_registry import REPORT, read_db
from build_aim2_v4 import V4
from report_aim2_business import extract_profiles,table_counts
from report_aim2_v3 import coverage_metrics


OUT=REPORT/"CP04"


def emit(name,value):
    (OUT/name).write_text(json.dumps(value,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")


def table(db,name,q):
    with (OUT/name).open("w",encoding="utf-8-sig",newline="") as stream:
        cur=db.execute(q)
        writer=csv.writer(stream)
        writer.writerow([col[0] for col in cur.description]); writer.writerows(cur)


def main():
    with closing(read_db(V4)) as db:
        cfg=json.loads(db.execute("SELECT Config FROM SimulationScenarios").fetchone()[0])
        emit("SCENARIO_CONFIG.json",cfg)
        counts=table_counts(db)
        emit("DATABASE_TABLE_COUNTS.json",counts)
        metrics=coverage_metrics(db)
        denom=db.execute("SELECT count(*) FROM TypeProperties WHERE Rule IN ('TECH3','DESIGN4')").fetchone()[0]
        supplied=db.execute("SELECT count(*) FROM TypeFactProvenance WHERE Source<>'' AND Basis<>''").fetchone()[0]
        assert 0<supplied<=denom
        metrics["technicalProvenance"]=dict(count=supplied,total=denom,percent=round(100*supplied/denom,2))
        emit("COVERAGE_METRICS.json",metrics)
        table(db,"TECHNICAL_ASSUMPTION_REGISTER.csv","""SELECT t.TypeKey,a.AssetTypeKey,d.Label,d.Unit,
          coalesce(v.TextValue,v.NumberValue,v.BoolValue) AS Adopted,'DESIGN_ASSUMPTION' AS Category,
          a.Reference,a.EvidenceLocation,a.Basis FROM DesignAssumptions a
          JOIN AssetTypes t USING(AssetTypeKey) JOIN PropertyDefinitions d USING(PropertyKey)
          JOIN TypeProperties v ON v.AssetTypeKey=a.AssetTypeKey AND v.PropertyKey=a.PropertyKey ORDER BY 1,2,3""")
        table(db,"UPDATED_ASSET_TYPE_LIBRARY.csv","""SELECT t.AssetTypeKey,t.TypeKey,t.Name,count(p.PropertyKey) AS Fields,
          sum(p.State='Known') AS Known,sum(p.State='Unknown') AS Unknown,
          count(s.PropertyKey) AS DesignAssumptions FROM AssetTypes t JOIN TypeProperties p USING(AssetTypeKey)
          LEFT JOIN DesignAssumptions s ON s.AssetTypeKey=t.AssetTypeKey AND s.PropertyKey=p.PropertyKey GROUP BY 1 ORDER BY 2,1""")
        table(db,"WORKBOOK_EDIT_MATRIX.csv","""SELECT r.TypeKey,d.PropertyKey,d.Label,d.Stage,d.ValueType,d.Unit,p.Mode
            FROM ClassPropertyRules r JOIN PropertyDefinitions d USING(PropertyKey) JOIN PropertyEditPolicy p USING(PropertyKey)
            ORDER BY 1,4,3""")
        profiles=extract_profiles(db)
        for group in profiles.values():
            for profile in group.values():
                key=profile["asset"]["AssetKey"]
                profile["effectiveTechnical"]=[dict(p) for p in db.execute("""SELECT Label,Unit,State,Category,Source,Basis,
                   coalesce(TextValue,NumberValue,BoolValue) AS Value FROM EffectiveTypeProperties WHERE AssetKey=? ORDER BY Label""",(key,))]
        assert len(profiles["TypeKey"])==57 and len(profiles["Section"])==6
        emit("SAMPLE_ASSET_PROFILES.json",profiles)
        summary={k:counts[k] for k in ("Assets","AssetTypes","TypeProperties","PropertyValues","Inspections",
            "InspectionMethods","WorkPlanBaselines","QualityFollowups","WorkbookFieldRules","DocumentRevisionBodies")}
        summary.update(railHorizontal=db.execute("""SELECT count(DISTINCT p.Asset) FROM InspectionPlans p JOIN Inspections i ON i.Plan=p.Id
            WHERE p.Method='TRK/Rail/Horizontal'""").fetchone()[0])
        print(json.dumps(summary,ensure_ascii=False))


if __name__=="__main__":
    main()
