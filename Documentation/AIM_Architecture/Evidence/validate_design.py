from pathlib import Path
import json,csv,sqlite3,zipfile
from openpyxl import load_workbook
root=Path(__file__).resolve().parents[1]
db=sqlite3.connect((root.parents[1]/'Temp/AIM2_Handoff_PlayProbe.sqlite').as_uri()+'?mode=ro',uri=True)
mem=sqlite3.connect(':memory:');db.backup(mem);mem.execute('pragma foreign_keys=on')
sql=(root/'Evidence/proposed_delta.sql').read_text('utf8')
mem.executescript('BEGIN;\n'+sql)
k,p=mem.execute('select TypeKey,PropertyKey from ClassPropertyRules limit 1').fetchone()
mem.execute("insert into MatrixPolicy values(?,?,null,'Class','Optional','Instance','{}',1)",(k,p))
try:mem.execute("insert into MatrixPolicy values(?,? ,null,'Class','Optional','Instance','{}',1)",(k,'absent'))
except sqlite3.IntegrityError:pass
else:raise AssertionError('FK missing')
assert not list(mem.execute('pragma foreign_key_check'))
mem.rollback()
assert not mem.execute("select 1 from sqlite_master where name='MatrixPolicy'").fetchone()
assert mem.execute('select count(*) from Assets').fetchone()==(49208,)
tests=list(csv.DictReader((root/'10_ACCEPTANCE_TESTS.csv').open(encoding='utf-8-sig')))
tasks=json.loads((root/'TASKS.json').read_text('utf8'))
assert len(tests)==len(set(x['TestID'] for x in tests))==20
assert set(t['TestID'] for t in tests)==set(i for w in tasks for i in w['AcceptanceTestIDs'])
seen=set()
for w in tasks:
 assert set(w['Dependencies'])<=seen
 seen.add(w['TaskID'])
 for p in w['FilesToRead']+w['FilesToModify']:assert (root.parents[1]/p).is_file(),p
expected=json.loads((root/'Excel_Samples/EXPECTED.json').read_text('utf8'))
assert len(expected)==11
for name,truth in expected.items():
 path=root/'Excel_Samples'/(name+'.xlsx')
 with zipfile.ZipFile(path) as z:assert z.testzip() is None
 w=load_workbook(path,read_only=True)
 assert w['_AIM'].sheet_state=='veryHidden' and w.worksheets[0].max_row-1==truth['rows'] and truth['expected']
 w.close()
print('11 XLSX package/metadata/row checks; 10 work packages; 20 tests linked; additive trial + negative FK + rollback passed on in-memory database clone.')
