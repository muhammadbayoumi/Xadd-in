"""Draws concept v26's Issues screen at the sizes #1438's captures use, for the concept check (#1644).

Copies v26.html (docs/rebarx/pages/2026-12-16-piles-module-concept-v26/) and adds, at the end of its body, a script
that opens the module on Pile types with the side pane on Issues (the page's own controls, clicked), turns its review
markers off, and makes the window fill the viewport, so the window is drawn at exactly the viewport's size. Then headless
Edge draws it at 150 %.

    python -I make.py <v26.html> <out folder> [state ...]

States: issues (the list), empty (no checks found: every check's list emptied), status (the pane closed, as the status
line shows it before its press).
"""
import pathlib
import subprocess
import sys
import time

EDGE = r'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
SIZES = [(1100, 640), (600, 400)]
SCHEMES = [('light', 1), ('dark', 0)]  # Blink's preferredColorScheme: 0 dark, 1 light
OPEN = """
<style>.page>*:not(#stage),#stage>*:not(#win){display:none!important}
html,body,.page,#stage{margin:0!important;padding:0!important;overflow:hidden!important}
#win{width:100vw!important;height:100vh!important;max-width:none!important;margin:0!important}</style>
<script>
(function () {
  var rv = document.getElementById('rvshow');
  if (rv && rv.checked) { rv.checked = false; rv.dispatchEvent(new Event('change')); }
  document.querySelector('[data-ord="types"]').click();
  STATE
  window.scrollTo(0, 0);
})();
</script>
"""
STATES = {
    'issues': "document.querySelector('#ptabs [data-tab=\"issues\"]').click();",
    # v26 with no checks found: the list as v26 draws it, from a copy whose checks are emptied (SOURCE below).
    'empty': "document.querySelector('#ptabs [data-tab=\"issues\"]').click();",
    'status': "document.querySelector('#ptabs [data-tab=\"issues\"]').click(); var w = document.getElementById('win');"
              " w.dataset.pane = 'closed'; if (typeof layout === 'function') layout();",
}


# Edits a state makes in its copy of v26 before it is drawn, so v26's own code draws it. "empty": each pile's checks
# (calc(p).chk, which allChecks and the badges read), the split warning (kinds26) and the table rows' checks (found24) come
# back empty, so the pane, the tab and the status line take v26's own words for none: "No issues." (v26.html:698) and the
# good dot with "No errors" (:362). v26's code runs in its own scope, so a script added after it cannot replace them.
# #1438 round 9, review A should 4.
SOURCE = {
    'empty': [('function calc(p){', 'function calc(p){const r=calc0(p);r.chk=[];return r}\nfunction calc0(p){'),
              ('function kinds26(){', 'function kinds26(){return [];'),
              ('function found24(){', 'function found24(){return [];')],
}


def main():
    source, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    out.mkdir(parents=True, exist_ok=True)
    html = source.read_text(encoding='utf-8')
    assert html.count('</body>') == 1
    for state in sys.argv[3:] or ['issues']:
        page = out / ('v26-' + state + '.html')
        copy = html
        for was, now in SOURCE.get(state, []):
            assert copy.count(was) == 1, (state, was)
            copy = copy.replace(was, now)
        page.write_text(copy.replace('</body>', OPEN.replace('STATE', STATES[state]) + '</body>'), encoding='utf-8')
        for (w, h), (scheme, code) in [(s, c) for s in SIZES for c in SCHEMES]:
            png = out / ('v26-%s-%s-%dx%d.png' % (state, scheme, w, h))
            if png.exists():
                png.unlink()
            subprocess.run([EDGE, '--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1.5',
                            '--window-size=%d,%d' % (w, h), '--virtual-time-budget=4000', '--allow-file-access-from-files', '--blink-settings=preferredColorScheme=%d' % code, '--user-data-dir=' + str((out / 'edge-profile').resolve()),
                            '--screenshot=' + str(png.resolve()), page.resolve().as_uri()], check=True, timeout=120,
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            # Edge's launcher can return before the browser has written the picture: wait for it, a minute at most.
            for _ in range(240):
                if png.exists() and png.stat().st_size > 0:
                    break
                time.sleep(0.25)
            time.sleep(0.5)
            assert png.exists() and png.stat().st_size > 0, png
            print(png.name)


main()
