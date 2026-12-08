"""Golden contract fixtures, generated from SELECTs. No writes to SQLite."""
from pathlib import Path
import json,sqlite3
from openpyxl import Workbook,load_workbook
from openpyxl.styles import Font,PatternFill
from openpyxl.worksheet.datavalidation import DataValidation
out=Path(__file__).parent
db=sqlite3.connect((out.parents[2]/'Temp/AIM2_Handoff_PlayProbe.sqlite').resolve().as_uri()+'?mode=ro',uri=True)
def q(sql,*p):return db.execute(sql,p).fetchall()
fixtures={}
def make(stem,sheet,columns,data,key,mode,expected,base=None,choice=None):
 w=Workbook();s=w.active;s.title=sheet;s.append(columns)
 for row in data:s.append(row)
 s.freeze_panes='B2';s.auto_filter.ref=s.dimensions
 for col in s.columns:
  h=col[0];h.font=Font(bold=True,color='FFFFFF');h.fill=PatternFill('solid',fgColor='144366');s.column_dimensions[h.column_letter].width=min(58,max(15,max(len(str(c.value or '')) for c in col)+2))
 if choice:
  d=DataValidation(type='list',formula1='"'+','.join(choice[1])+'"');s.add_data_validation(d);d.add(choice[0]+'2:'+choice[0]+'100')
 meta=w.create_sheet('_AIM');meta.sheet_state='veryHidden'
 for a,b in [('Contract','AIM-design-1'),('Mode',mode),('Snapshot','fixture-'+stem),('Key',key),('Registry',q('select RegistryHash from RegistrySnapshot')[0][0])]:meta.append([a,b])
 w.save(out/(stem+'.xlsx'))
 check=load_workbook(out/(stem+'.xlsx'),read_only=True);assert list(check[sheet].values)[1:]==[tuple(r) for r in data];check.close()
 fixtures[stem]=dict(mode=mode,key=key,baseline=base,expected=expected,rows=len(data))
make('01_Catalog','01_TaiSan',['AssetID','Tên','Đoạn','Hệ thống'],q('select AssetId,DisplayName,Section,System from Assets order by AssetId limit 8'),'AssetID','View','READ_ONLY, 0 writes')
for idx,name,sys,typ in [(2,'ThanhRay','TRK','RAI'),(3,'Cau','BRG',None)]:
 data=q("""select a.AssetId,d.PropertyKey,d.Label,coalesce(v.NumberValue,v.BoolValue,v.TextValue,'?'),coalesce(d.Unit,''),v.Rule from Assets a join AssetTypeAssignments x using(AssetKey) join TypeProperties v using(AssetTypeKey) join PropertyDefinitions d using(PropertyKey) where a.System=? and (? is null or a.TypeCode=?) and d.Stage='Technical' order by a.AssetId,d.PropertyKey limit 12""",sys,typ,typ)
 data=[tuple(None if x=='' else x for x in r) for r in data]
 assert data
 make('0'+str(idx)+'_'+name,'03_HoSo',['AssetID','FieldKey','Thuộc tính','Giá trị','Đơn vị','Nguồn mẫu'],data,'AssetID+FieldKey','View','Inherited values preserved, 0 writes')
data=q("""select Scope,'Quy hoạch','Mục tiêu',Objective,Approved from PlanningRecords where Scope='D06-TRK'
union all select Scope,'Thiết kế','Gói thiết kế',Description,Approved from DesignPackages where Scope='D06-TRK'
union all select d.Scope,'Thi công','Bàn giao',h.Work,h.HandedOver from HandoverPackages h join WorkPackages w on w.Id=h.Work join DesignPackages d on d.Id=w.Design where d.Scope='D06-TRK'
union all select d.Scope,'Vận hành','Đưa vào khai thác',o.Work,o.Commissioned from OperationalRecords o join WorkPackages w on w.Id=o.Work join DesignPackages d on d.Id=w.Design where d.Scope='D06-TRK'
union all select p.Scope,'Bảo trì','Hạn xử lý',m.Id,m.Target from MaintenancePlans m join Defects f on f.Id=m.Defect join Inspections i on i.Id=f.Inspection join InspectionPlans p on p.Id=i.Plan where p.Scope='D06-TRK'
union all select Scope,'Nâng cấp','Mục tiêu',Objective,Planned from UpgradeProjects where Scope='D06-TRK'""")
make('04_NhieuGiaiDoan','03_HoSo',['Phạm vi','Giai đoạn','Trường','Giá trị','Ngày'],data,'Phạm vi+Giai đoạn+Trường+Giá trị','View','Training scenario records read-only, 0 writes')
for stem,table,headers,sql in [('05_KiemTra','04_KiemTra',['EventID','AssetID','Ngày','Kết luận'],"select i.Id,a.AssetId,i.Performed,i.Assessment from Inspections i join InspectionPlans p on p.Id=i.Plan join Assets a on a.AssetKey=p.Asset limit 3"),('06_BaoTri','05_BaoTri',['Mã công việc','Ngày','Kết quả'],"select WorkOrder,Performed,Result from MaintenanceResults limit 3")]:
 data=q(sql);assert data;make(stem,table,headers,data,headers[0],'Bulk','Replay existing events = 0 inserts',data)
data=q('select GroupName,Namespace,Code,Label,Revision from CodeCatalogEdits order by 1,2,3 limit 6')
make('07_Ma','06_DanhMucMa',['Nhóm','Namespace','Mã','Tên Việt','Revision'],data,'Nhóm+Namespace+Mã','Master','No changes on replay',data)
data=q('select r.TypeKey,r.PropertyKey,d.Stage,d.ValueType,d.Label from ClassPropertyRules r join PropertyDefinitions d using(PropertyKey) order by 1,2 limit 12')
make('08_MaTran','08_MaTran',['Loại','FieldKey','Giai đoạn','Kiểu','Thuộc tính'],data,'Loại+FieldKey','Master','Existing pairs preserved',data)
aid=q("select AssetId from Assets where TypeCode='RAI' order by AssetId limit 1")[0][0]
key='QA.Clearance'; label='Khoảng kiểm thử'
make('09_ThemThuocTinh','07_ThuocTinh',['Tên','Kiểu','Đơn vị','Giai đoạn','Loại'],[(label,'Number','mm','Design','TRK/Rail')],'client column UUID in preview','Master','After explicit mapping create 1 definition and 1 class rule; replay 0',[],('B',['Number','Text','Boolean','Date']))
for stem,inp,expected in [('10_Conflict',13,'B=10 C=12 I=13: default skip leaves 12; choose proposed writes 13, undo restores 12'),('11_Loi','mười ba','INVALID_NUMBER; zero writes even when confirmed')]:
 make(stem,'03_HoSo',['AssetID',label],[(aid,inp)],'AssetID+QA.Clearance','Bulk',expected,{'setup':'Synthetic sandbox only. Create numeric field QA.Clearance, unit mm, applicable to TRK/Rail.', 'asset':aid,'snapshot':10,'current':12,'incoming':inp})
(out/'EXPECTED.json').write_text(json.dumps(fixtures,ensure_ascii=False,indent=2),encoding='utf8')
