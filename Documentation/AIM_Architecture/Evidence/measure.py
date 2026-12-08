"""Chạy từ gốc repository, dùng SQLite read-only. File kết quả nằm cạnh script."""
import hashlib, json, platform, re, sqlite3, statistics, time
from pathlib import Path
root=Path(__file__).resolve().parents[3]
dbfile=root/'Temp/AIM2_Handoff_PlayProbe.sqlite'
db=sqlite3.connect(dbfile.as_uri()+'?mode=ro',uri=True)
def rows(q,*args): return db.execute(q,args).fetchall()
def scalar(q): return rows(q)[0][0]
schema=[x[0] for x in rows("select sql from sqlite_master where sql is not null order by type,name")]
out=Path(__file__).parent
(out/'schema_v4.sql').write_text(';\n'.join(schema)+';\n',encoding='utf8')
tables=[x[0] for x in rows("select name from sqlite_master where type='table' order by name")]
st=time.perf_counter()
codes=rows('select distinct AssetId,Section,System,Location,TypeCode from Assets')
prefix=dict(rows('select Prefix,IssuedSequence from AssetCounters'))
proj={r[0] for r in rows('select Id from Projects')}
bad=[]
for aid,section,system,loc,typ in codes:
 p=aid.split('-')
 if len(p)!=6 or p[0] not in proj or p[1:5]!=[section,system,loc,typ] or not re.fullmatch('[0-9]{6}',p[-1]) or not 0<int(p[-1])<=prefix.get('-'.join(p[:-1]),0):bad.append(aid)
parent=scalar("select ParentKey from Assets where ParentKey is not null group by ParentKey order by count(*) desc limit 1")
key=scalar("select AssetKey from Assets where AssetId='YTHL-D06-TRK-TL-RAI-000020'")
queries={'profile':('select * from Assets where AssetKey=?',(key,)), 'children':('select AssetKey,DisplayName from Assets where ParentKey=? order by AssetId limit 51',(parent,)), 'keyset':('select AssetId from Assets where AssetId>? order by AssetId limit 51',('YTHL-D06',)), 'contains':("select AssetId from Assets where DisplayName like ? order by AssetId limit 51",('%thanh ray%',)), 'type_values':('select v.* from AssetTypeAssignments a join TypeProperties v using(AssetTypeKey) where a.AssetKey=?',(key,)), 'inspection':('select i.* from InspectionPlans p join Inspections i on i.Plan=p.Id where p.Asset=? order by i.Performed desc limit 51',(key,))}
metrics={}
for name,(sql,args) in queries.items():
 elapsed=[]
 for i in range(31):
  t=time.perf_counter_ns(); n=len(db.execute(sql,args).fetchall()); elapsed.append((time.perf_counter_ns()-t)/1e6)
 times=sorted(elapsed[1:]);metrics[name]=dict(sql=sql,params=args,rows=n,median_ms=round(statistics.median(times),3),p95_ms=round(times[28],3),statements=1,plan=db.execute('explain query plan '+sql,args).fetchall())
scene=(root/'Assets/ProjectLopHoc/Scenes/YenTuHaLongXanh.unity').read_text('utf-8-sig')
result=dict(database=str(dbfile.relative_to(root)),sha256=hashlib.sha256(dbfile.read_bytes()).hexdigest(),registry=scalar('select RegistryHash from RegistrySnapshot'),user_version=scalar('pragma user_version'),sqlite=sqlite3.sqlite_version,host=platform.platform(),cpu=platform.processor(),tables={t:scalar('select count(*) from "'+t+'"') for t in tables},levels=rows('select Level,count(*) from Assets group by Level'),stations=rows("select AssetId,DisplayName,Level from Assets where System='STA'"),sections=rows('select Id from Sections'),zones=sorted(set(re.findall(r'^  - zoneId: (Zone_\d+)',scene,re.M))),token_mismatches=bad,code_tokens={col:rows('select distinct '+col+' from Assets order by 1') for col in ['Section','System','Location','TypeCode','Level']},fk_errors=rows('pragma foreign_key_check'),integrity=scalar('pragma quick_check'),measurements=metrics)
(out/'baseline.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf8')
print(result['user_version'],len(codes),len(result['zones']),len(bad),[(k,v['p95_ms']) for k,v in metrics.items()])
