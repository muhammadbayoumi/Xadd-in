"""usage: python -P runcase.py <export of main> <exe> <workbook> <out> [Column=value ...]   a case, with Settings' columns changed"""
import importlib.util, json, pathlib, subprocess, sys
main, exe, book, out, *change = sys.argv[1:]
s = importlib.util.spec_from_file_location('run', pathlib.Path(main) / 'docs/rebarx/cases/run.py'); run = importlib.util.module_from_spec(s); s.loader.exec_module(run)
t = run.tables_of(book)
for c in change:
    k, val = c.split('=', 1); n = 0
    for x in t.values():
        if k in x['headers']:
            for r in x['rows']: r[x['headers'].index(k)] = json.loads(val); n += 1
    assert n, k
p = pathlib.Path(out); p.mkdir(parents=True, exist_ok=True); (p / 'tables.json').write_text(json.dumps(t), encoding='utf-8')
subprocess.run([str(pathlib.Path(exe).resolve()), 'run', str(p / 'tables.json'), out], check=True)
