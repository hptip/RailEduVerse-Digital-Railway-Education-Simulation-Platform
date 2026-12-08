import csv,sqlite3
from pathlib import Path
p=Path(__file__).resolve();db=sqlite3.connect((p.parents[3]/'Temp/AIM2_Handoff_PlayProbe.sqlite').as_uri()+'?mode=ro',uri=True)
queries={
'Project':"select '',p.Id,p.Name,'Projects',count(distinct a.AssetKey) from Projects p join Sections s on s.Project=p.Id join Assets a on a.Section=s.Id group by p.Id",
'Section':"select s.Project,s.Id,n.DisplayName,'Sections',count(distinct a.AssetKey) from Sections s join Assets n on n.AssetKey=s.Asset left join Assets a on a.Section=s.Id group by s.Project,s.Id",
'System':"select '',System,null,'Assets',count(*) from Assets group by System",
'Location':"select '',Location,null,'Assets',count(*) from Assets group by Location",
'Class':"select System,TypeCode,null,'AssetClasses / Assets',count(*) from Assets group by System,TypeCode",
'Level':"select '',Level,null,'Assets',count(*) from Assets group by Level",
'Type':"select t.TypeKey,t.AssetTypeKey,t.Name,'AssetTypes',count(a.AssetKey) from AssetTypes t left join AssetTypeAssignments a using(AssetTypeKey) group by t.AssetTypeKey",
'InspectionMethod':"select m.TypeKey,m.Id,m.Subject,'InspectionMethods',count(distinct p.Asset) from InspectionMethods m left join InspectionPlans p on p.Method=m.Id group by m.Id",
'Legacy':"select Namespace,Alias,null,'AssetAlias',count(distinct AssetKey) from AssetAlias group by Namespace,Alias",
'BindingSource':"select Representation,Source,null,'ModelBinding',count(distinct AssetKey) from ModelBinding group by Representation,Source",
'CodeOverride':"select GroupName||'/'||Namespace,Code,Label,Source,null from CodeCatalogEdits",
'Prefix':"select '',Prefix,cast(IssuedSequence as text),'AssetCounters',null from AssetCounters",
'WorkStatus':"select '',w.Status,null,'WorkOrders',count(distinct p.Asset) from WorkOrders w left join MaintenancePlans m on m.Id=w.Plan left join Defects d on d.Id=m.Defect left join Inspections i on i.Id=d.Inspection left join InspectionPlans p on p.Id=i.Plan group by w.Status"}
with (p.parent/'codes.csv').open('w',newline='',encoding='utf-8-sig') as f:
 o=csv.writer(f);o.writerow(['Domain','Namespace','Token','SourceLabelOrCounter','Source','LinkedAssetCount'])
 for k,sql in queries.items():
  for row in db.execute(sql):o.writerow([k,*row])
