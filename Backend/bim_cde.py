"""CDE workflow over a migrated copy of the existing unified BIM database."""
import hashlib
import json
import sqlite3
import uuid
from contextlib import contextmanager
from pathlib import Path


class CdeError(ValueError):
    pass


SCHEMA = """
CREATE TABLE IF NOT EXISTS CdeMigration (
  Version INTEGER PRIMARY KEY CHECK(Version = 1), CreatedUtc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
CREATE TABLE IF NOT EXISTS CdeRelease (
  Id TEXT PRIMARY KEY, Author TEXT NOT NULL, State TEXT NOT NULL
    CHECK(State IN ('WIP','Shared','Published','Archive')), Payload TEXT NOT NULL,
  Digest TEXT NOT NULL, Revision INTEGER UNIQUE, Restores TEXT REFERENCES CdeRelease,
  CreatedUtc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
CREATE TABLE IF NOT EXISTS CdeAudit (
  Id INTEGER PRIMARY KEY, ReleaseId TEXT NOT NULL REFERENCES CdeRelease,
  Actor TEXT NOT NULL, Action TEXT NOT NULL, Note TEXT NOT NULL,
  CreatedUtc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
CREATE TABLE IF NOT EXISTS CdeExport (
  Id TEXT PRIMARY KEY, Actor TEXT NOT NULL, Scope TEXT NOT NULL, Baseline TEXT NOT NULL,
  CreatedUtc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
CREATE TABLE IF NOT EXISTS CdeField (
  FieldKey TEXT NOT NULL REFERENCES Definitions, Section TEXT NOT NULL,
  TypeKey TEXT NOT NULL, Active INTEGER NOT NULL CHECK(Active IN (0,1)),
  Revision INTEGER NOT NULL, PRIMARY KEY(FieldKey,Section,TypeKey));
CREATE TABLE IF NOT EXISTS CdeFieldRevision (
  FieldKey TEXT PRIMARY KEY REFERENCES Definitions, Revision INTEGER NOT NULL);
CREATE TABLE IF NOT EXISTS CdeRequirement (
  Id TEXT PRIMARY KEY, Kind TEXT NOT NULL CHECK(Kind IN ('OIR','AIR','PIR','EIR')),
  Scope TEXT NOT NULL, Statement TEXT NOT NULL, Revision INTEGER NOT NULL);
CREATE TRIGGER IF NOT EXISTS CdeReleasePayloadImmutable
BEFORE UPDATE OF Payload,Digest,Author,Restores ON CdeRelease
BEGIN SELECT RAISE(ABORT, 'immutable release payload'); END;
INSERT OR IGNORE INTO CdeMigration(Version) VALUES (1);
"""


def canonical(value):
    return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(',', ':'), allow_nan=False)


def connect(path):
    db = sqlite3.connect(Path(path).resolve().as_uri() + '?mode=rw', uri=True, timeout=15)
    db.row_factory = sqlite3.Row
    db.execute('PRAGMA foreign_keys=ON')
    return db


def migrate(path):
    with contextmanager_close(connect(path)) as db:
        if db.execute('SELECT SchemaVersion FROM Dataset WHERE Id=1').fetchone()[0] != 3:
            raise CdeError('Phiên bản schema BIM không được hỗ trợ.')
        db.executescript('BEGIN IMMEDIATE;\n' + SCHEMA + '\nCOMMIT;')


@contextmanager
def contextmanager_close(db):
    try:
        yield db
    finally:
        db.close()


@contextmanager
def write(db):
    db.execute('BEGIN IMMEDIATE')
    with db:
        yield


def audit(db, release, actor, action, note=''):
    db.execute('INSERT INTO CdeAudit(ReleaseId,Actor,Action,Note) VALUES(?,?,?,?)',
               (release, actor, action, note))


def asset(db, asset_id):
    row = db.execute('SELECT a.*,p.AssetId AS ParentID FROM Assets a LEFT JOIN Assets p '
                     'ON a.ParentKey=p.AssetKey WHERE a.AssetId=? AND a.Retired=0', (asset_id,)).fetchone()
    if row is None:
        raise CdeError('Không tìm thấy tài sản.')
    return row


def field(db, field_key):
    row = db.execute('SELECT d.*,coalesce(r.Revision,0) AS Revision FROM Definitions d '
                     'LEFT JOIN CdeFieldRevision r USING(FieldKey) WHERE FieldKey=?', (field_key,)).fetchone()
    if row is None:
        raise CdeError('Không tìm thấy thuộc tính.')
    return row


def current(db, key, field_key):
    row = db.execute('SELECT State,TextValue,NumberValue,BoolValue,UpdatedRevision FROM AssetValues '
                     'WHERE AssetKey=? AND FieldKey=?', (key, field_key)).fetchone()
    if row is None:
        return [1, None, 0]
    state, string, number, boolean, revision = row
    value = string if string is not None else number if number is not None else boolean
    return [state, value, revision]


def applicable(db, row, field_key):
    return db.execute('SELECT 1 FROM Applicability ap WHERE ap.TypeKey=? AND ap.FieldKey=? AND '
                      'coalesce((SELECT Active FROM CdeField WHERE FieldKey=ap.FieldKey AND '
                      "TypeKey=ap.TypeKey AND Section=?), CASE WHEN ap.FieldKey LIKE 'cde.%' THEN 0 ELSE 1 END)=1",
                      (row['TypeKey'], field_key, row['Section'])).fetchone() is not None


def permits(principal, section):
    return '*' in principal['sections'] or section in principal['sections']


def cell_change(db, row, definition, before, after):
    if definition['ReadOnly'] or not applicable(db, row, definition['FieldKey']):
        raise CdeError('Thuộc tính được bảo vệ hoặc không áp dụng.')
    return dict(kind='cell', asset=row['AssetId'], field=definition['FieldKey'], section=row['Section'],
                definition=definition['Revision'], before=before, after=after)


def create_release(db, principal, changes, restores=None):
    if principal['role'] != 'editor' or not changes or any(not permits(principal, c['section']) for c in changes):
        raise CdeError('Không có dữ liệu thay đổi hoặc không có quyền trong phạm vi này.')
    payload = canonical(changes)
    release_id = uuid.uuid4().hex
    db.execute('INSERT INTO CdeRelease(Id,Author,State,Payload,Digest,Restores) VALUES(?,?,?,?,?,?)',
               (release_id, principal['id'], 'WIP', payload, hashlib.sha256(payload.encode()).hexdigest(), restores))
    audit(db, release_id, principal['id'], 'create')
    return release_id


def visible_release(db, principal, release_id):
    row = db.execute('SELECT * FROM CdeRelease WHERE Id=?', (release_id,)).fetchone()
    if row is None:
        raise CdeError('Không tìm thấy hồ sơ.')
    data = dict(row)
    data['Payload'] = json.loads(data['Payload'])
    if not all(permits(principal, c['section']) for c in data['Payload']):
        raise CdeError('Hồ sơ nằm ngoài phạm vi.')
    if data['State'] == 'WIP' and data['Author'] != principal['id']:
        raise CdeError('Hồ sơ WIP chỉ hiển thị cho người lập.')
    if principal['role'] == 'reader' and data['State'] not in ('Published', 'Archive'):
        raise CdeError('Hồ sơ chưa phát hành.')
    return data


def apply_cell(db, change, revision):
    row = asset(db, change['asset'])
    definition = field(db, change['field'])
    key = row['AssetKey']
    actual = current(db, key, definition['FieldKey'])
    if actual != change['before'] or definition['Revision'] != change['definition']:
        raise CdeError('Xung đột phiên bản dữ liệu. Cần xem trước lại.')
    cell_change(db, row, definition, actual, change['after'])
    state, value = change['after']
    columns = {'Number': (None, value, None), 'Boolean': (None, None, value)}
    values = columns.get(definition['ValueType'], (value, None, None))
    db.execute('INSERT INTO AssetValues VALUES(?,?,?,NULL,?,?,?,?) '
               'ON CONFLICT(AssetKey,FieldKey) DO UPDATE SET State=excluded.State,'
               'TextValue=excluded.TextValue,NumberValue=excluded.NumberValue,'
               'BoolValue=excluded.BoolValue,UpdatedRevision=excluded.UpdatedRevision',
               (key, definition['FieldKey'], state, *values, revision))


def apply_field(db, c, revision):
    key = c['field']
    if c['action'] == 'add':
        db.execute('INSERT INTO Definitions VALUES(?,?,?,?,?,?,0,?)',
                   (key, c['stage'], c['label'], c['type'], c['unit'], c['source'], c['choices']))
        db.execute('INSERT INTO Applicability VALUES(?,?)', (c['typeKey'], key))
        db.execute('INSERT INTO CdeField VALUES(?,?,?,1,?)', (key,c['section'],c['typeKey'],revision))
    else:
        definition = field(db, key)
        if definition['ReadOnly'] or definition['Revision'] != c['revision']:
            raise CdeError('Thuộc tính đã đổi phiên bản hoặc được bảo vệ.')
        if c['action'] == 'rename':
            db.execute('UPDATE Definitions SET Label=? WHERE FieldKey=?', (c['label'],key))
        else:
            db.execute('INSERT INTO CdeField VALUES(?,?,?,?,?) ON CONFLICT(FieldKey,Section,TypeKey) '
                       'DO UPDATE SET Active=excluded.Active,Revision=excluded.Revision',
                       (key,c['section'],c['typeKey'],int(c['action']=='restore'),revision))
    db.execute('INSERT INTO CdeFieldRevision VALUES(?,?) ON CONFLICT(FieldKey) '
               'DO UPDATE SET Revision=excluded.Revision', (key,revision))


def transition(db, principal, release_id, action, note='', digest=''):
    release = visible_release(db, principal, release_id)
    actor = principal['id']
    own = release['Author'] == actor
    state = release['State']
    if action == 'submit' and state == 'WIP' and own and principal['role'] == 'editor':
        target = 'Shared'
    elif action in ('publish', 'reject') and state == 'Shared' and not own and principal['role'] == 'reviewer':
        if digest != release['Digest']:
            raise CdeError('Phiên bản hồ sơ không khớp với bản đã xem.')
        if action == 'reject' and not note.strip():
            raise CdeError('Cần lý do trả hồ sơ.')
        target = 'Published' if action == 'publish' else 'WIP'
    elif action == 'archive' and state == 'Published' and principal['role'] == 'reviewer':
        target = 'Archive'
    else:
        raise CdeError('Không thể thực hiện thao tác với vai trò hoặc trạng thái hiện tại.')
    if target == 'Published':
        revision = db.execute('UPDATE Dataset SET Revision=Revision+1 WHERE Id=1 RETURNING Revision').fetchone()[0]
        for change in release['Payload']:
            if change['kind'] == 'cell':
                apply_cell(db, change, revision)
            elif change['kind'] == 'field':
                apply_field(db, change, revision)
            else:
                db.execute('INSERT INTO CdeRequirement VALUES(?,?,?,?,?)',
                           (change['id'],change['requirement'],change['section'],change['statement'],revision))
        db.execute('UPDATE CdeRelease SET Revision=? WHERE Id=?', (revision,release_id))
    db.execute('UPDATE CdeRelease SET State=? WHERE Id=?', (target, release_id))
    audit(db, release_id, actor, action, note)
    return target
