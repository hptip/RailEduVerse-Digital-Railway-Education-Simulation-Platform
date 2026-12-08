"""Offline native XLSX interchange for CP03 fields explicitly marked editable."""
import datetime as dt
import hashlib
import io
import json
import math
import sqlite3
import uuid
import zipfile

import openpyxl

from aim2_workflow import actual_date, require_role


LIMIT=8*1024*1024
MAX_ROWS=5000
MAX_COLS=24


def json_text(value):
    return json.dumps(value,ensure_ascii=False,allow_nan=False,separators=(",",":"))


def load_cells(db,key,field):
    row=db.execute("SELECT State,TextValue,NumberValue,BoolValue,Revision,ValueType "
                   "FROM PropertyValues WHERE OwnerKey=? AND PropertyKey=?",(key,field)).fetchone()
    if row is None:
        return "Unknown",None,-1
    state,text,num,boolean,revision,kind=row
    return state, bool(boolean) if kind=="Boolean" and boolean is not None else num if kind=="Number" else text,revision


def set_field(db,actor,date,*,field=None,action="add",code=None,label="",kind="Text",unit=None,stage="Technical"):
    actual_date(db,date)
    require_role(db,actor,"D00","Publisher")
    if action in ("rename","add") and (not 1<=len(label.strip())<=120 or label.startswith("=")):
        raise ValueError("Tên thuộc tính không hợp lệ")
    db.execute("BEGIN IMMEDIATE")
    with db:
        if action=="add":
            field="USR-"+uuid.uuid4().hex
            db.execute("""INSERT INTO PropertyDefinitions(PropertyKey,Label,Stage,ValueType,Unit)
                          VALUES(?,?,?,?,?)""",(field,label,stage,kind,unit))
            db.execute("INSERT INTO WorkbookFieldRules VALUES(?,?,?,0)",(field,code,unit))
            db.execute("INSERT INTO ClassPropertyRules VALUES(?,?)",(code,field))
            db.execute("INSERT INTO PropertySources VALUES(?,?,'Cấu kiện')",(field,"Nhập liệu đào tạo"))
        else:
            rule=db.execute("SELECT TypeKey FROM WorkbookFieldRules WHERE PropertyKey=?",(field,)).fetchone()
            if rule is None or action not in ("rename","retire","restore","scope"):
                raise ValueError("Thuộc tính không thuộc nhóm chỉnh sửa")
            if action=="rename":
                db.execute("UPDATE PropertyDefinitions SET Label=?,Revision=Revision+1 WHERE PropertyKey=?",(label,field))
            elif action=="scope":
                if db.execute("SELECT 1 FROM PropertyValues WHERE PropertyKey=? LIMIT 1",(field,)).fetchone():
                    raise ValueError("Có giá trị hiện hành; cần quyết định chuyển dữ liệu trước khi đổi loại")
                db.execute("DELETE FROM ClassPropertyRules WHERE TypeKey=? AND PropertyKey=?",(rule[0],field))
                db.execute("INSERT INTO ClassPropertyRules VALUES(?,?)",(code,field))
                db.execute("UPDATE WorkbookFieldRules SET TypeKey=? WHERE PropertyKey=?",(code,field))
                db.execute("UPDATE PropertyDefinitions SET Revision=Revision+1 WHERE PropertyKey=?",(field,))
            else:
                db.execute("UPDATE PropertyDefinitions SET Retired=?,Revision=Revision+1 WHERE PropertyKey=?",
                           (int(action=="retire"),field))
        db.execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,?,'','',?)",
                   (actor,field,"field-"+action,date))
    return field


def field_impact(db,field):
    return db.execute("""SELECT r.TypeKey,(SELECT count(*) FROM Assets a WHERE a.TypeKey=r.TypeKey),
        (SELECT count(*) FROM PropertyValues p WHERE p.PropertyKey=r.PropertyKey)
        FROM WorkbookFieldRules r WHERE r.PropertyKey=?""",(field,)).fetchone()


def safe(cell,text):
    cell.value=text
    if isinstance(text,str):
        cell.data_type="s"


def export(db,actor,scope,code,stage,model=None,asset_id=None):
    db.execute("BEGIN IMMEDIATE")
    with db:
        section,=db.execute("SELECT Section FROM WorkScopes WHERE Id=?",(scope,)).fetchone()
        require_role(db,actor,section,"Operator")
        fields=db.execute("""SELECT p.PropertyKey,p.Label,p.Unit,p.Revision FROM WorkbookFieldRules f
           JOIN PropertyDefinitions p USING(PropertyKey)
           WHERE f.TypeKey=? AND p.Stage=? AND p.Retired=0 ORDER BY p.Label,p.PropertyKey LIMIT ?""",
           (code,stage,MAX_COLS+1)).fetchall()
        if not 0<len(fields)<=MAX_COLS:
            raise ValueError("Cần chọn phạm vi từ 1 đến 24 thuộc tính có thể sửa")
        rows=db.execute("""SELECT a.AssetKey,a.AssetId FROM ScopeAssets s JOIN Assets a ON a.AssetKey=s.Asset
             JOIN AssetTypeAssignments x ON x.AssetKey=a.AssetKey
             WHERE s.Scope=? AND a.TypeKey=? AND (? IS NULL OR x.AssetTypeKey=?) AND (? IS NULL OR a.AssetId=?)
             ORDER BY a.AssetId LIMIT ?""",(scope,code,model,model,asset_id,asset_id,MAX_ROWS+1)).fetchall()
        if not 0<len(rows)<=MAX_ROWS:
            raise ValueError("Chọn phạm vi từ 1 đến 5000 hồ sơ")
        token=uuid.uuid4().hex
        fingerprint,=db.execute("SELECT RegistryHash FROM RegistrySnapshot").fetchone()
        db.execute("INSERT INTO ExportSnapshots VALUES(?,?,3,?,?)",(token,fingerprint,actor,scope))
        book=openpyxl.Workbook()
        sheet=book.active
        sheet.title="Cấu kiện"
        meta=book.create_sheet("_AIM3")
        meta.sheet_state="veryHidden"
        meta.append([token,fingerprint])
        sheet.append(["Mã tài sản"])
        sheet.append(["Mã tài sản"])
        sheet.row_dimensions[1].hidden=True
        for j,(field,label,unit,rev) in enumerate(fields,2):
            db.execute("INSERT INTO WorkbookBaselineColumns VALUES(?,?,?)",(token,field,rev))
            safe(sheet.cell(1,j),field)
            safe(sheet.cell(2,j),label+(" ("+unit+")" if unit else ""))
            meta.append([field,rev])
        for i,(key,identity) in enumerate(rows,3):
            safe(sheet.cell(i,1),identity)
            for j,(field,*_) in enumerate(fields,2):
                state,value,rev=load_cells(db,key,field)
                db.execute("INSERT INTO WorkbookBaseline VALUES(?,?,?,?,?,?)",(token,key,field,state,json_text(value),rev))
                safe(sheet.cell(i,j),value if state=="Known" else "?")
        sheet.freeze_panes="B3"
        sheet.auto_filter.ref=f"A2:{sheet.cell(len(rows)+2,len(fields)+1).coordinate}"
        buffer=io.BytesIO()
        book.save(buffer)
    return buffer.getvalue()


def open_checked(blob):
    if not blob or len(blob)>LIMIT:
        raise ValueError("Workbook vượt giới hạn 8 MiB hoặc bị thiếu")
    with zipfile.ZipFile(io.BytesIO(blob)) as z:
        items=z.infolist()
        if len(items)>80 or len({m.filename for m in items})!=len(items) or sum(x.file_size for x in items)>40*1024**2:
            raise ValueError("Workbook nén vượt giới hạn")
        for item in items:
            name=item.filename.lower()
            if any(term in name for term in ("vbaproject","externallink","embeddings","activex")):
                raise ValueError("Workbook chứa macro hoặc liên kết ngoài")
            if name.endswith((".xml",".rels")):
                xml=z.read(item).lower()
                if any(term in xml for term in (b"<!doctype",b"<!entity",b'targetmode="external"',b"macroenabled")):
                    raise ValueError("Workbook chứa mục XML không được phép")
    return openpyxl.load_workbook(io.BytesIO(blob),read_only=True,keep_links=False)


def parse(value,kind):
    if value=="?":
        return "Unknown",None
    if kind=="Number" and type(value) in (int,float) and math.isfinite(value):
        return "Known",value
    if kind=="Boolean" and type(value) is bool:
        return "Known",value
    if kind=="Date":
        if isinstance(value,dt.datetime) and value.time()==dt.time():
            return "Known",value.date().isoformat()
        if isinstance(value,str) and dt.date.fromisoformat(value).isoformat()==value:
            return "Known",value
    if kind=="Text" and isinstance(value,str) and len(value)<=4000:
        return "Known",value
    raise ValueError("Giá trị sai kiểu")


def preview(db,actor,blob):
    book=open_checked(blob)
    try:
        return _preview(db,actor,book)
    finally:
        book.close()


def _preview(db,actor,book):
    if set(book.sheetnames)!={"Cấu kiện","_AIM3"}:
        raise ValueError("Không đúng workbook AIM3")
    meta=book["_AIM3"]
    if not meta.max_row or meta.max_row>MAX_COLS+1 or not meta.max_column or meta.max_column>2:
        raise ValueError("Metadata vượt giới hạn")
    token,stamp=meta["A1"].value,meta["B1"].value
    record=db.execute("""SELECT e.Scope,a.Section FROM ExportSnapshots e JOIN WorkScopes a ON a.Id=e.Scope
      JOIN RegistrySnapshot r ON r.RegistryHash=e.RegistryHash WHERE e.Id=? AND e.Actor=? AND e.RegistryHash=?""",
      (token,actor,stamp)).fetchone()
    if record is None:
        raise ValueError("Snapshot không thuộc người dùng hoặc registry hiện hành")
    require_role(db,actor,record[1],"Operator")
    base={(r[0],r[1]):(r[2],json.loads(r[3]),r[4]) for r in db.execute(
        "SELECT Asset,Property,State,Value,Revision FROM WorkbookBaseline WHERE ExportId=?",(token,))}
    fields={k[1] for k in base}
    meta_revisions=dict(meta.iter_rows(min_row=2,max_col=2,values_only=True))
    trusted=dict(db.execute("SELECT Property,DefinitionRevision FROM WorkbookBaselineColumns WHERE ExportId=?",(token,)))
    sheet=book["Cấu kiện"]
    if not sheet.max_row or sheet.max_row>MAX_ROWS+2 or not sheet.max_column or sheet.max_column>MAX_COLS+1:
        raise ValueError("Vượt giới hạn workbook")
    rows=sheet.iter_rows()
    header=[c.value for c in next(rows)]
    labels=[c.value for c in next(rows)]
    if "Mã tài sản" not in header or len(set(header))!=len(header) or any(
        f not in fields and f!="Mã tài sản" for f in header):
        raise ValueError("Cột định danh hoặc cột thuộc tính đã thay đổi")
    schema={}
    for field in set(header)-{"Mã tài sản"}:
        d=db.execute("SELECT Label,Unit,ValueType,Revision FROM PropertyDefinitions WHERE PropertyKey=? AND Retired=0",
                     (field,)).fetchone()
        if (d is None or d[3]!=meta_revisions.get(field) or d[3]!=trusted.get(field)
            or labels[header.index(field)]!=d[0]+(" ("+d[1]+")" if d[1] else "")):
            raise ValueError("Định nghĩa thuộc tính đã thay đổi; cần xuất lại")
        schema[field]=(d[2],d[3])
    changed=[]
    errors=[]
    seen=set()
    for i,row in enumerate(rows,3):
        if any(c.data_type in ("f","e") for c in row):
            errors.append(f"Dòng {i}: có công thức hoặc lỗi ô")
            continue
        values=dict(zip(header,(c.value for c in row)))
        identity=values.pop("Mã tài sản",None)
        if identity is None and all(x is None for x in values.values()):
            continue
        a=db.execute("""SELECT a.AssetKey FROM Assets a JOIN ScopeAssets s ON s.Asset=a.AssetKey
            WHERE a.AssetId=? AND s.Scope=?""",(identity,record[0])).fetchone()
        if a is None or identity in seen or not any((a[0],f) in base for f in schema):
            errors.append(f"Dòng {i}: trùng hoặc sai mã tài sản trong snapshot")
            continue
        seen.add(identity)
        for field,value in values.items():
            if value in (None,""):
                continue
            key=a[0]
            if (key,field) not in base:
                errors.append(f"Dòng {i}: thuộc tính ngoài phạm vi")
                continue
            before=base[key,field]
            current=load_cells(db,key,field)
            kind,definition=schema[field]
            try:
                proposed=parse(value,kind)
            except ValueError:
                errors.append(f"Dòng {i}: giá trị sai kiểu")
                continue
            if before[:2]==proposed or current[:2]==proposed:
                continue
            if before!=current:
                errors.append(f"Dòng {i}: dữ liệu đã thay đổi từ khi xuất")
                continue
            changed.append((key,field,kind,definition,current[2],*proposed))
    return token,changed,errors


def apply(db,actor,date,blob,expected_digest=None):
    actual_date(db,date)
    workbook_digest=hashlib.sha256(blob).hexdigest()
    if expected_digest!=workbook_digest:
        raise ValueError("Workbook thay đổi sau lần xem trước")
    db.execute("BEGIN IMMEDIATE")
    with db:
        token,changes,errors=preview(db,actor,blob)
        if errors:
            raise ValueError("; ".join(errors[:5]))
        old=db.execute("SELECT Id FROM ImportJobs WHERE Snapshot=? AND Digest=? AND Status='Applied'",
                       (token,workbook_digest)).fetchone()
        if old:
            return 0
        batch=uuid.uuid4().hex
        db.execute("INSERT INTO ImportJobs VALUES(?,?,?,'Applied')",(batch,token,workbook_digest))
        for key,field,kind,_,revision,state,value in changes:
            db.execute("INSERT INTO ImportChanges VALUES(?,?,?,?,?)",(batch,key,field,revision,json_text([state,value])))
            write_value(db,key,field,kind,state,value)
        db.execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,'excel','','Applied',?)",
                   (actor,batch,date))
    return len(changes)


def write_value(db,key,field,kind,state,value):
    text=value if kind in ("Text","Date") else None
    number=value if kind=="Number" else None
    boolean=int(value) if kind=="Boolean" and value is not None else None
    db.execute("""INSERT INTO PropertyValues VALUES(?,?,?,?,?,?,?,'SIMULATED',0)
      ON CONFLICT(OwnerKey,PropertyKey) DO UPDATE SET State=excluded.State,TextValue=excluded.TextValue,
      NumberValue=excluded.NumberValue,BoolValue=excluded.BoolValue,Revision=PropertyValues.Revision+1""",
      (key,field,kind,state,text,number,boolean))


def rollback(db,actor,date,batch):
    actual_date(db,date)
    db.execute("BEGIN IMMEDIATE")
    with db:
        data=db.execute("""SELECT e.Id,w.Section FROM ImportJobs j JOIN ExportSnapshots e ON e.Id=j.Snapshot
            JOIN WorkScopes w ON w.Id=e.Scope WHERE j.Id=? AND j.Status='Applied' AND e.Actor=?""",
            (batch,actor)).fetchone()
        if data is None or db.execute("SELECT 1 FROM WorkbookRollbacks WHERE ImportId=?",(batch,)).fetchone():
            raise ValueError("Phiên nhập không hợp lệ hoặc đã được hoàn tác")
        require_role(db,actor,data[1],"Operator")
        edits=db.execute("""SELECT c.Asset,c.Property,c.BaseRevision,c.Proposal,b.State,b.Value,d.ValueType
          FROM ImportChanges c JOIN WorkbookBaseline b ON b.ExportId=? AND b.Asset=c.Asset AND b.Property=c.Property
          JOIN PropertyDefinitions d ON d.PropertyKey=c.Property AND d.Retired=0 WHERE c.ImportId=?""",(data[0],batch)).fetchall()
        if len(edits)!=db.execute("SELECT count(*) FROM ImportChanges WHERE ImportId=?",(batch,)).fetchone()[0]:
            raise ValueError("Schema đã thay đổi")
        for asset,field,rev,proposal,state,value,kind in edits:
            if load_cells(db,asset,field)!=(*json.loads(proposal),rev+1):
                raise ValueError("Phát hiện thay đổi về sau; hoàn tác đã bị chặn")
            write_value(db,asset,field,kind,state,json.loads(value))
        db.execute("INSERT INTO WorkbookRollbacks VALUES(?,?,?)",(batch,actor,date))
        db.execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,'excel','Applied','RolledBack',?)",
                   (actor,batch,date))
    return len(edits)


if __name__=="__main__":
    import argparse
    from contextlib import closing
    from pathlib import Path

    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("database",type=Path,help="Independent copy of the v3 training database")
    p.add_argument("action",choices=("add","impact","export","preview","apply","rollback"))
    p.add_argument("--actor",default="operator")
    p.add_argument("--scope")
    p.add_argument("--type")
    p.add_argument("--stage",default="Technical")
    p.add_argument("--label")
    p.add_argument("--kind",choices=("Number","Text","Boolean","Date"),default="Text")
    p.add_argument("--unit")
    p.add_argument("--model")
    p.add_argument("--asset")
    p.add_argument("--field")
    p.add_argument("--file",type=Path)
    p.add_argument("--digest")
    p.add_argument("--batch")
    a=p.parse_args()
    with closing(sqlite3.connect(a.database.resolve().as_uri()+"?mode=rw",uri=True)) as db:
        db.execute("PRAGMA foreign_keys=ON")
        if db.execute("PRAGMA user_version").fetchone()[0]!=3:
            p.error("Only an AIM 2.0 v3 training database is supported")
        today,=db.execute("SELECT AsOf FROM SimulationScenarios").fetchone()
        if a.action=="add":
            result=set_field(db,a.actor,today,code=a.type,label=a.label or "",kind=a.kind,unit=a.unit,stage=a.stage)
        elif a.action=="impact":
            result=field_impact(db,a.field)
        elif a.action=="export":
            if a.file is None or a.file.exists():
                p.error("Specify a new --file")
            workbook=export(db,a.actor,a.scope,a.type,a.stage,a.model,a.asset)
            with a.file.open("xb") as output:
                output.write(workbook)
            result=dict(file=str(a.file),sha256=hashlib.sha256(workbook).hexdigest())
        elif a.action in ("preview","apply"):
            if a.file is None or a.file.stat().st_size>LIMIT:
                p.error("Specify an XLSX file of at most 8 MiB")
            workbook=a.file.read_bytes()
            if a.action=="preview":
                token,changes,errors=preview(db,a.actor,workbook)
                result=dict(snapshot=token,sha256=hashlib.sha256(workbook).hexdigest(),
                            changeCount=len(changes),errors=errors,diff=changes[:50])
            else:
                result=dict(applied=apply(db,a.actor,today,workbook,a.digest))
        else:
            result=dict(rolledBack=rollback(db,a.actor,today,a.batch))
        print(json_text(result))
