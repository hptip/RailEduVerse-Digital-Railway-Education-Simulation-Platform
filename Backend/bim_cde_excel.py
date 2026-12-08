"""Bounded XLSX exchange with server-side baselines."""
import datetime
import io
import json
import math
import zipfile

import openpyxl
from openpyxl.utils.datetime import from_excel

from bim_cde import CdeError, applicable, asset, canonical, cell_change, current, field, permits

LIMIT = 8 * 1024 * 1024
MAX_ROWS = 5000
MAX_COLUMNS = 32
STAGES = dict(Technical='Thông số', Planning='Quy hoạch', Design='Thiết kế',
              Construction='Thi công', Operation='Vận hành', Maintenance='Bảo trì', Upgrade='Nâng cấp')
SECTIONS = tuple('D%02d' % i for i in range(7))


def scope_rows(db, principal, scope):
    section = scope.get('section')
    if section not in (*SECTIONS, '*') or section != '*' and not permits(principal, section):
        raise CdeError('Phạm vi không hợp lệ hoặc không có quyền.')
    sections = [s for s in SECTIONS if permits(principal, s) and section in (s, '*')]
    sql = 'SELECT a.*,p.AssetId AS ParentID FROM Assets a LEFT JOIN Assets p ON a.ParentKey=p.AssetKey '
    sql += 'WHERE a.Retired=0 AND a.Section IN (%s)' % ','.join('?' for _ in sections)
    args = sections
    for name, column in [('type','TypeKey'), ('system','System')]:
        if scope.get(name):
            sql += ' AND a.' + column + '=?'
            args.append(scope[name])
    if scope.get('search'):
        sql += ' AND (instr(a.AssetId,?)>0 OR instr(a.DisplayName,?)>0)'
        args.extend([scope['search']] * 2)
    return sql, args


def definitions(db, row, stage=None):
    params = [row['TypeKey']]
    sql = 'SELECT d.* FROM Definitions d JOIN Applicability ap USING(FieldKey) WHERE ap.TypeKey=?'
    if stage:
        sql += ' AND Stage=?'
        params.append(stage)
    return [r for r in db.execute(sql+' ORDER BY Stage,Label,FieldKey', params)
            if applicable(db,row,r['FieldKey'])]


def safe_string(cell, value):
    cell.value = value
    if isinstance(value, str):
        cell.data_type = 's'


def export(db, principal, scope, export_id):
    if not scope.get('type') or scope.get('stage') not in STAGES:
        raise CdeError('Chọn loại cấu kiện và nhóm thuộc tính trước khi xuất.')
    sql, params = scope_rows(db, principal, scope)
    rows = db.execute(sql+' ORDER BY a.AssetId LIMIT ?', [*params, MAX_ROWS+1]).fetchall()
    if not rows or len(rows) > MAX_ROWS:
        raise CdeError('Phạm vi phải có từ 1 đến 5.000 tài sản. Hãy lọc thêm theo đoạn hoặc hệ thống.')
    fields = {}
    for section in sorted({r['Section'] for r in rows}):
        sample = next(r for r in rows if r['Section'] == section)
        for definition in definitions(db, sample, scope['stage']):
            fields[definition['FieldKey']] = definition
    if scope.get('fields'):
        keys = list(dict.fromkeys(scope['fields']))
        if any(k not in fields for k in keys):
            raise CdeError('Có cột không thuộc phạm vi đã chọn.')
        fields = {key:fields[key] for key in keys}
    if not 0 < len(fields) <= MAX_COLUMNS:
        raise CdeError('Chọn từ 1 đến 32 thuộc tính.')
    book = openpyxl.Workbook()
    sheet = book.active
    sheet.title = 'Dữ liệu BIM'
    reserved = ['Mã tài sản', 'Mã cấp cha', 'Tên cấu kiện']
    labels = {}
    for key, d in fields.items():
        title = d['Label'] + (' ('+d['Unit']+')' if d['Unit'] else '')
        label = title
        i = 2
        while label in reserved or label in labels:
            label = '%s [%d]' % (title, i)
            i += 1
        labels[label] = key
    for column, value in enumerate([*reserved,*labels],1):
        safe_string(sheet.cell(1,column),value)
    baseline = {}
    revisions = {key:field(db,key)['Revision'] for key in fields}
    for i,row in enumerate(rows,2):
        for column,value in enumerate([row['AssetId'],row['ParentID'],row['DisplayName']],1):
            safe_string(sheet.cell(i,column),value)
        cells = {}
        for column,key in enumerate(fields,4):
            if not applicable(db,row,key):
                continue
            cells[key] = before = current(db,row['AssetKey'],key)
            state,value,_ = before
            if state == 2 and fields[key]['ValueType'] == 'Boolean':
                value = bool(value)
            safe_string(sheet.cell(i,column), '?' if state==1 else value)
        baseline[row['AssetId']] = cells
    sheet.freeze_panes = 'D2'
    sheet.auto_filter.ref = sheet.dimensions
    manifest = book.create_sheet('_CDE')
    manifest.sheet_state = 'veryHidden'
    manifest['A1'] = export_id
    db.execute('INSERT INTO CdeExport(Id,Actor,Scope,Baseline) VALUES(?,?,?,?)',
               (export_id,principal['id'],canonical(scope),canonical(dict(labels=labels,rows=baseline,revisions=revisions))))
    target = io.BytesIO()
    book.save(target)
    return target.getvalue()


def typed(value, definition, epoch):
    if value == '?':
        return [1,None]
    kind = definition['ValueType']
    if kind == 'Boolean' and isinstance(value,bool):
        return [2,int(value)]
    if kind == 'Number' and isinstance(value,(int,float)) and not isinstance(value,bool) and math.isfinite(value):
        return [2,value]
    if kind == 'Date':
        try:
            if isinstance(value,datetime.datetime) and value.time() == datetime.time():
                value = value.date()
            if isinstance(value,datetime.date) and not isinstance(value,datetime.datetime):
                return [2,value.isoformat()]
            if isinstance(value,str) and len(value)==10:
                return [2,datetime.date.fromisoformat(value).isoformat()]
        except ValueError:
            pass
    if kind == 'Text' and isinstance(value,str) and len(value)<=4000:
        return [2,value]
    if kind == 'Enum' and value in (definition['Choices'] or '').split('|'):
        return [2,value]
    raise CdeError('Giá trị sai kiểu hoặc ngoài danh sách được phép.')


def open_workbook(content):
    if not content or len(content)>LIMIT:
        raise CdeError('File XLSX vượt giới hạn 8 MiB hoặc rỗng.')
    try:
        with zipfile.ZipFile(io.BytesIO(content)) as archive:
            members = archive.infolist()
            if len(members)>80 or sum(m.file_size for m in members)>45*1024*1024:
                raise CdeError('Nội dung XLSX sau giải nén quá lớn.')
            if len({m.filename for m in members}) != len(members):
                raise CdeError('XLSX có mục ZIP trùng tên.')
            for m in members:
                name = m.filename.lower()
                if 'externallink' in name or 'vbaproject' in name or 'embeddings/' in name:
                    raise CdeError('XLSX chứa nội dung nhúng, macro hoặc liên kết ngoài.')
                if name.endswith(('.xml','.rels')):
                    raw = archive.read(m).lower()
                    if b'<!doctype' in raw or b'<!entity' in raw or b'external' in raw and name.endswith('.rels'):
                        raise CdeError('XLSX có khai báo XML hoặc liên kết ngoài chưa được hỗ trợ.')
        return openpyxl.load_workbook(io.BytesIO(content),read_only=True,keep_links=False)
    except CdeError:
        raise
    except Exception as exc:
        raise CdeError('Không thể đọc workbook XLSX.') from exc


def preview(db, principal, content):
    book = open_workbook(content)
    try:
        return preview_book(db,principal,book)
    finally:
        book.close()


def preview_book(db, principal, book):
    if set(book.sheetnames) != {'Dữ liệu BIM','_CDE'}:
        raise CdeError('Workbook thiếu sheet dữ liệu hoặc định danh.')
    token = book['_CDE']['A1'].value
    if not isinstance(token,str) or len(token)!=32:
        raise CdeError('Định danh workbook không hợp lệ.')
    record = db.execute('SELECT Baseline FROM CdeExport WHERE Id=? AND Actor=?',
                        (token,principal['id'])).fetchone()
    if record is None:
        raise CdeError('Workbook không thuộc phiên xuất của tài khoản này.')
    baseline = json.loads(record[0])
    sheet = book['Dữ liệu BIM']
    if not sheet.max_row or not sheet.max_column or sheet.max_row>MAX_ROWS+1 or sheet.max_column>MAX_COLUMNS+3:
        raise CdeError('Phạm vi ô vượt giới hạn.')
    errors, changes, seen = [], [], set()
    entries = sheet.iter_rows()
    head = [c.value for c in next(entries)]
    if 'Mã tài sản' not in head or len(head)!=len(set(head)):
        raise CdeError('Thiếu cột mã tài sản hoặc có tiêu đề trùng.')
    columns = baseline['labels']
    reserved = {'Mã tài sản','Mã cấp cha','Tên cấu kiện'}
    extra = [name for name in head if name not in columns and name not in reserved]
    missing = sorted(set(columns)-set(head))
    if extra:
        errors.append('Có cột mới hoặc đổi tên. Tạo yêu cầu thuộc tính và xuất lại: '+', '.join(map(str,extra)))
    for i,cells in enumerate(entries,2):
        data = dict(zip(head,cells))
        if any(c.data_type in ('f','e') for c in cells):
            errors.append(f'Dòng {i}: công thức hoặc lỗi Excel.')
            continue
        if all(c.value is None for c in cells):
            continue
        asset_id = data['Mã tài sản'].value
        if not isinstance(asset_id,str) or asset_id in seen or asset_id not in baseline['rows']:
            errors.append(f'Dòng {i}: mã tài sản trùng hoặc không thuộc workbook.')
            continue
        seen.add(asset_id)
        row = asset(db,asset_id)
        if not permits(principal,row['Section']):
            errors.append(f'Dòng {i}: ngoài phạm vi quyền.')
            continue
        for identity,expected in [('Mã cấp cha',row['ParentID']),('Tên cấu kiện',row['DisplayName'])]:
            if identity in data and data[identity].value not in (None,expected):
                errors.append(f'Dòng {i}: cột định danh {identity} đã bị sửa.')
        for label,key in columns.items():
            if label not in data or data[label].value in (None,''):
                continue
            before = baseline['rows'][asset_id].get(key)
            try:
                if before is None:
                    raise CdeError('Thuộc tính không áp dụng.')
                d = field(db,key)
                after = typed(data[label].value,d,book.epoch)
                if after == before[:2]:
                    continue
                if current(db,row['AssetKey'],key) != before or d['Revision'] != baseline['revisions'][key]:
                    raise CdeError('Dữ liệu đã thay đổi sau khi xuất.')
                changes.append(cell_change(db,row,d,before,after))
            except CdeError as exc:
                errors.append(f'Dòng {i}, {label}: {exc}')
    return dict(changes=changes, errors=errors, missing=missing, missingRows=len(baseline['rows'])-len(seen))
