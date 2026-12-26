"""Drives TwoScreens.exe with the real mouse and keyboard, and checks the window after every step.

    python -X utf8 drive.py <folder for results and captures> [reopen | scale | old]

"reopen" runs only the last part: closing and opening again. "scale" leaves the window on the second screen and waits for
a person to change that screen's scale in Windows' settings, then change it back. "old" shows the way that does not work.

Needs two screens of different scaling, side by side, and nobody else at the PC for about five minutes. It stops by itself
when somebody moves the mouse. It captures the inside of the test window only. All coordinates are the screens' own pixels.
"""
import base64, ctypes as C, ctypes.wintypes as W, json, math, os, socket, struct, subprocess, sys, time, urllib.request
from PIL import ImageGrab

HERE = os.path.dirname(os.path.abspath(__file__))
EXE = os.path.join(HERE, 'bin', 'TwoScreens.exe')
OUT = os.path.abspath(sys.argv[1])
PORT = 9347
u = C.WinDLL('user32', use_last_error=True)
u.SetProcessDpiAwarenessContext.argtypes = [C.c_void_p]
assert u.SetProcessDpiAwarenessContext(C.c_void_p(-4)), 'not Per Monitor v2'
u.WindowFromPoint.argtypes = [W.POINT]; u.WindowFromPoint.restype = W.HWND
u.GetAncestor.argtypes = [W.HWND, W.UINT]; u.GetAncestor.restype = W.HWND
u.MonitorFromWindow.argtypes = [W.HWND, W.DWORD]; u.MonitorFromWindow.restype = C.c_void_p
u.GetForegroundWindow.restype = W.HWND
u.PostMessageW.argtypes = [W.HWND, W.UINT, W.WPARAM, W.LPARAM]


class Stop(Exception):
    pass


# ---- Real input
class MI(C.Structure):
    _fields_ = [('dx', W.LONG), ('dy', W.LONG), ('data', W.DWORD), ('flags', W.DWORD), ('time', W.DWORD), ('extra', C.c_size_t)]
class KI(C.Structure):
    _fields_ = [('vk', W.WORD), ('scan', W.WORD), ('flags', W.DWORD), ('time', W.DWORD), ('extra', C.c_size_t)]
class UN(C.Union):
    _fields_ = [('mi', MI), ('ki', KI)]
class IN(C.Structure):
    _fields_ = [('type', W.DWORD), ('u', UN)]

def send(*items):
    a = (IN * len(items))(*items)
    if u.SendInput(len(items), a, C.sizeof(IN)) != len(items): raise Stop('Windows refused the input')
def mouse(flags, data=0): send(IN(0, UN(mi=MI(0, 0, data & 0xFFFFFFFF, flags, 0, 0))))
def key(vk, up=False, ext=False): send(IN(1, UN(ki=KI(vk, 0, (2 if up else 0) | (1 if ext else 0), 0, 0))))
def press(*vks):
    mine()
    for v in vks: key(v, ext=v in (0x25, 0x26, 0x27, 0x28, 0x5B))
    for v in reversed(vks): key(v, True, v in (0x25, 0x26, 0x27, 0x28, 0x5B))
    time.sleep(.12)
def text(s):
    mine()
    for ch in s:
        send(IN(1, UN(ki=KI(0, ord(ch), 4, 0, 0))), IN(1, UN(ki=KI(0, ord(ch), 6, 0, 0))))
        time.sleep(.02)

last = None
def pos():
    p = W.POINT(); u.GetCursorPos(C.byref(p)); return p.x, p.y
def alone():
    if last and math.dist(pos(), last) > 6: raise Stop(f'somebody moved the mouse: it is at {pos()}, this program left it at {last}')
def to(x, y):
    global last
    alone(); u.SetCursorPos(round(x), round(y)); mouse(1); last = pos()
def glide(x, y, seconds):
    x0, y0 = pos(); n = max(2, int(seconds / .012))
    for i in range(1, n + 1):
        to(x0 + (x - x0) * i / n, y0 + (y - y0) * i / n); time.sleep(.012)
def click(x, y, right=False):
    to(x, y); time.sleep(.08)
    top = u.GetAncestor(u.WindowFromPoint(W.POINT(round(x), round(y))), 2)
    if top != win: raise Stop(f'another window covers the point {round(x)},{round(y)}')
    mouse(8 if right else 2); time.sleep(.04); mouse(16 if right else 4); time.sleep(.25)
def mine():
    alone()
    if u.GetForegroundWindow() != win: raise Stop('another window is in front')


# ---- The page, through the browser's own debugging port
class Page:
    def __init__(self, seconds=25):
        end = time.time() + seconds
        while True:
            try:
                t = [t for t in json.load(urllib.request.urlopen(f'http://127.0.0.1:{PORT}/json', timeout=2)) if t['type'] == 'page' and 'two-screens' in t['url']][0]
                break
            except Exception:
                if time.time() > end: raise Stop('the page did not open')
                time.sleep(.2)
        self.s = socket.create_connection(('127.0.0.1', PORT), 10)
        path = t['webSocketDebuggerUrl'].split(str(PORT), 1)[1]
        self.s.sendall(f'GET {path} HTTP/1.1\r\nHost: 127.0.0.1:{PORT}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: {base64.b64encode(os.urandom(16)).decode()}\r\n\r\n'.encode())
        self.b, self.n = b'', 0
        while b'\r\n\r\n' not in self.b: self.b += self.s.recv(4096)
        self.b = self.b.split(b'\r\n\r\n', 1)[1]
        while self("document.readyState === 'complete' && typeof $ === 'function' && typeof place === 'function'") is not True: time.sleep(.1)
    def take(self, n):
        while len(self.b) < n:
            d = self.s.recv(65536)
            if not d: raise ConnectionError('the browser closed')
            self.b += d
        r, self.b = self.b[:n], self.b[n:]
        return r
    def __call__(self, js):
        self.n += 1
        d = json.dumps({'id': self.n, 'method': 'Runtime.evaluate', 'params': {'expression': js, 'returnByValue': True}}).encode()
        m = os.urandom(4)
        self.s.sendall(b'\x81' + (bytes([0x80 | len(d)]) if len(d) < 126 else b'\xfe' + struct.pack('>H', len(d))) + m + bytes(c ^ m[i % 4] for i, c in enumerate(d)))
        while True:
            h = self.take(2); n = h[1] & 127
            if n == 126: n = struct.unpack('>H', self.take(2))[0]
            elif n == 127: n = struct.unpack('>Q', self.take(8))[0]
            r = json.loads(self.take(n))
            if r.get('id') == self.n:
                if 'exceptionDetails' in r['result']: raise RuntimeError(r['result']['exceptionDetails'])
                return r['result']['result'].get('value')


# ---- The window
def rect():
    r = W.RECT(); u.GetWindowRect(win, C.byref(r)); return r.left, r.top, r.right, r.bottom
def inside():
    r, p = W.RECT(), W.POINT(); u.GetClientRect(win, C.byref(r)); u.ClientToScreen(win, C.byref(p))
    return p.x, p.y, r.right, r.bottom
def size():
    a = rect(); return a[2] - a[0], a[3] - a[1]
def screen_dpi():
    x, y = C.c_uint(), C.c_uint(); C.WinDLL('shcore').GetDpiForMonitor(C.c_void_p(u.MonitorFromWindow(win, 2)), 0, C.byref(x), C.byref(y)); return x.value
def find_window(pid):
    found = []
    @C.WINFUNCTYPE(C.c_bool, W.HWND, W.LPARAM)
    def each(h, _):
        p = W.DWORD(); u.GetWindowThreadProcessId(h, C.byref(p))
        if p.value == pid and u.IsWindowVisible(h) and u.GetWindowTextLengthW(h): found.append(h)
        return True
    u.EnumWindows(each, 0)
    return found[0] if found else None
def popups():
    found = {}
    @C.WINFUNCTYPE(C.c_bool, W.HWND, W.LPARAM)
    def each(h, _):
        if u.IsWindowVisible(h) and h != win:
            c = C.create_unicode_buffer(80); u.GetClassNameW(h, c, 80)
            r = W.RECT(); u.GetWindowRect(h, C.byref(r))
            if r.right > r.left: found[h] = (c.value, r.left, r.top, r.right, r.bottom)
        return True
    u.EnumWindows(each, 0)
    return found
def still(seconds=8):
    """Waits until the window has not moved, and the page has not changed, for half a second."""
    end, was, since = time.time() + seconds, None, time.time()
    while time.time() < end:
        now = (rect(), page('innerWidth+"x"+innerHeight+"@"+devicePixelRatio'))
        if now != was: was, since = now, time.time()
        if time.time() - since > .5: return
        time.sleep(.05)
def spot(js):
    """The middle of an element of the page, as a point on the screen."""
    x, y, ratio = page(f'(()=>{{const b=({js}).getBoundingClientRect();return [b.x+b.width/2,b.y+b.height/2,devicePixelRatio]}})()')
    a = inside(); return a[0] + x * ratio, a[1] + y * ratio


results, shots = [], 0
def say(step, ok, detail=''):
    results.append({'step': step, 'ok': bool(ok), 'detail': str(detail)})
    print('PASS' if ok else 'FAIL', step, '|', detail, flush=True)
def capture(name):
    global shots
    shots += 1
    x, y, w, h = inside()
    im = ImageGrab.grab((x, y, x + w, y + h), all_screens=True).convert('RGB')
    im.save(os.path.join(OUT, f'{shots:02d}-{name}.png'.replace(' ', '-').replace('%', '')))
    return im

def look(step, edge=(0x1f, 0x6f, 0xeb), picture=True, resting=True):
    """The numbers agree, and the page is really painted, up to its four edges, in the screen's own pixels."""
    if resting: still()
    dpi, sd = u.GetDpiForWindow(win), screen_dpi()
    w, h, r = page('[innerWidth,innerHeight,devicePixelRatio]')
    x, y, cw, ch = inside()
    bad = []
    if resting and dpi != sd: bad.append(f'window DPI {dpi}, screen {sd}')
    if abs(r - dpi / 96) > .01: bad.append(f'ratio {r:.3f} at DPI {dpi}')
    if abs(w * r - cw) > r + 1 or abs(h * r - ch) > r + 1: bad.append(f'page {w}x{h} x {r}, window {cw}x{ch}')
    # Painting comes a moment after the numbers. The time it takes is kept.
    began = time.time()
    while True:
        im = capture(step.replace(' ', '-').replace(':', '')) if picture else ImageGrab.grab((x, y, x + cw, y + ch), all_screens=True).convert('RGB')
        near = lambda c: max(abs(a - b) for a, b in zip(c, edge)) < 40
        runs = []
        for start, dx, dy in (((0, ch // 2), 1, 0), ((cw - 1, ch // 2), -1, 0), ((cw // 3, 0), 0, 1), ((cw // 3, ch - 1), 0, -1)):
            n = 0
            while n < 12 and near(im.getpixel((start[0] + dx * n, start[1] + dy * n))): n += 1
            runs.append(n)
        paint = [f'the page\'s edge is {runs} pixels thick (left, right, top, bottom)'] if any(not 2 <= n <= math.ceil(3 * r) + 1 for n in runs) else []
        middle = im.crop((cw // 10, ch // 4, cw // 2, ch * 3 // 4)).convert('L')
        dark = sum(middle.histogram()[:90])
        if dark < 200: paint.append(f'the drawing is blank ({dark} dark pixels)')
        if not paint or time.time() - began > 3: break
        time.sleep(.1)
    bad += paint
    say(step, not bad, '; '.join(bad) or f'{sd * 100 // 96} %: page {w}x{h} at {r:g}, window {cw}x{ch}, edges {runs}, painted after {time.time() - began:.1f} s')

def use(where):
    """Clicks, types, zooms, opens a list and the small menu: everything must be where it is seen."""
    def off():
        x, y = page("[parseFloat($('cross').style.left)*devicePixelRatio, parseFloat($('cross').style.top)*devicePixelRatio]")
        a, p = inside(), pos()
        return math.dist((a[0] + x, a[1] + y), p)
    page("$('whole').textContent==='' || fit(SECTION)")
    far = []
    for cell, word in (('A3', 'TP7'), ('D5', '\u062e\u0627\u0632\u0648\u0642'), ('B4', '13 H32')):
        click(*spot(f"$('{cell}')"))
        far.append(off())
        press(0x11, 0x41); text(word)
        got = page(f"[document.activeElement.id,$('{cell}').value]")
        if got != [cell, word]: say(f'{where}: typing in {cell}', False, got)
    press(0x0D)
    say(f'{where}: typing in three cells, Enter goes down', page('document.activeElement.id') == 'B5', f'click against pointer: {max(far):.1f} px at most')
    # Shapes of the drawing: lines and words spread over the view, each clicked and compared with what was marked.
    n = page("""(()=>{const v=view.getBoundingClientRect(); window.T=[]; const all=[...paper.querySelectorAll('.text')].filter(e=>{const b=e.getBoundingClientRect(),
      x=b.x+b.width/2,y=b.y+b.height/2; return x>v.x+20&&x<v.right-20&&y>v.y+20&&y<v.bottom-20&&document.elementFromPoint(x,y)===e});
      for(let i=0;i<4&&all.length;i++) T.push(all[Math.floor(i*(all.length-1)/3)]); return T.length})()""")
    hit = 0; far = []
    for i in range(n):
        click(*spot(f'T[{i}]')); hit += page(f"T[{i}].classList.contains('on')"); far.append(off())
    say(f'{where}: clicks on the drawing', n and hit == n, f'{hit} of {n} marked the right word, {max(far or [99]):.1f} px at most')
    # The wheel keeps the point under the pointer. A drag moves the drawing by the same number of pixels.
    vx, vy = spot('view'); to(vx + 60, vy - 40)
    under = f"(()=>{{const v=view.getBoundingClientRect(),x={vx + 60 - inside()[0]}/devicePixelRatio-v.x,y={vy - 40 - inside()[1]}/devicePixelRatio-v.y;return [(x-x0)/k,(y-y0)/k,k]}})()"
    a = page(under)
    for _ in range(4): mouse(0x800, 120); time.sleep(.08)
    time.sleep(.25); b = page(under)
    say(f'{where}: wheel', b[2] > a[2] * 1.5 and math.dist(a[:2], b[:2]) * b[2] < 3, f'zoom {a[2]:.2f} to {b[2]:.2f}, the point moved {math.dist(a[:2], b[:2]) * b[2]:.1f} px')
    x, y = page('[x0,y0]'); p = pos(); mouse(2)
    try: glide(p[0] + 90, p[1] + 50, .3)
    finally: mouse(4)
    time.sleep(.2); x2, y2, r = page('[x0,y0,devicePixelRatio]')
    say(f'{where}: moving the drawing', abs((x2 - x) * r - 90) < 3 and abs((y2 - y) * r - 50) < 3, f'moved {(x2 - x) * r:.0f},{(y2 - y) * r:.0f} for a drag of 90,50')
    # The browser draws the list and the small menu in windows of their own.
    for name, right, js in (('list', False, "$('list')"), ('small menu', True, "$('C3')")):
        was = popups(); at = spot(js); click(*at, right=right)
        end = time.time() + 2; new = {}
        while time.time() < end and not new:
            new = {h: v for h, v in popups().items() if h not in was and v[0].startswith('Chrome')}; time.sleep(.05)
        v = next(iter(new.values()), None); r = page('devicePixelRatio')
        # It touches the place it belongs to, and is as large as this screen's scale asks for (a list is as wide as its box or wider).
        ok = v and v[1] - 40 * r <= at[0] <= v[3] + 40 * r and min(abs(v[2] - at[1]), abs(v[4] - at[1])) < 45 * r
        say(f'{where}: {name}', ok, f'opened at {v[1:]} for {round(at[0])},{round(at[1])}, {(v[3] - v[1]) / r:.0f}x{(v[4] - v[2]) / r:.0f} at 100 %' if v else 'did not open')
        if name == 'list':
            old = page("$('list').value"); press(0x28); press(0x0D); time.sleep(.2)
            say(f'{where}: choosing from the list', page("$('list').value") != old, f"{old} to {page(chr(36) + chr(40) + chr(39) + 'list' + chr(39) + ').value')}")
        else: press(0x1B)

def grab():
    """The pointer goes on the title bar, clear of the icon and of the buttons."""
    x, y, r, _ = rect(); s = u.GetDpiForWindow(win) / 96; top = inside()[1]
    to(x + 260 * s, (max(y, 0) + top) / 2 if y >= 0 else top - 12 * s)
def drag(x, y, seconds=.8, half=None):
    grab(); time.sleep(.1)
    if u.GetAncestor(u.WindowFromPoint(W.POINT(*pos())), 2) != win: raise Stop('another window covers the title bar')
    mouse(2)
    try:
        if half:
            glide(half[0], half[1], seconds); time.sleep(.7); look(half[2], resting=False)
        glide(x, y, seconds); time.sleep(.1)
    finally: mouse(4)
    time.sleep(.2)
def show(how):
    u.ShowWindowAsync(win, how); time.sleep(.7)

def start(*args):
    global win, page, proc
    env = dict(os.environ, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=f'--remote-debugging-port={PORT}')
    proc = subprocess.Popen([EXE, *args], env=env)
    end = time.time() + 20; win = None
    while not win and time.time() < end: win = find_window(proc.pid); time.sleep(.1)
    if not win: raise Stop('the window did not open')
    u.SetForegroundWindow(win)
    page = Page(60); still()
def close():
    u.PostMessageW(win, 0x10, 0, 0)
    try: return proc.wait(15)
    except subprocess.TimeoutExpired: return 'still open'

def everything(A, B, ax, bx, y, first, second):
    look(f'opens on {A}'); home = size(); use(A)
    page('x0=11.5,y0=-22.25,k=3.25,shown=null,place()'); kept = page("[x0,y0,k,$('A3').value]")
    drag(bx, y, 1.0, (second['x'] - 40, y, 'half on each screen'))
    look(f'dragged to {B}'); away = size()
    say(f'on {B}: the drawing keeps its place, the table its words', page("[x0,y0,k,$('A3').value]") == kept, kept)
    use(B)
    drag(ax, y); look(f'dragged back to {A}'); say('the size is the same after the way there and back', size() == home, f'{home}, then {size()}')
    use(f'{A} again')
    for i in range(1, 6):
        drag(bx, y, .25); look(f'quick drag {i} to {B}', picture=False)
        drag(ax, y, .25); look(f'quick drag {i} to {A}', picture=False)
    say('the size is the same after five quick rounds', size() == home, f'{home}, then {size()}')
    for i in range(1, 4):
        press(0x5B, 0x10, 0x27); time.sleep(.6); look(f'Win+Shift+Right {i}', picture=False); on = size()
        press(0x5B, 0x10, 0x25); time.sleep(.6); look(f'Win+Shift+Left {i}', picture=False)
    say('the size is the same after three rounds by keys', size() == home, f'{home}, there {on}, then {size()}')
    for name, x in ((A, ax), (B, bx)):
        drag(x, y)
        n = size()
        show(6); show(9); look(f'{name}: minimized and restored'); say(f'{name}: same size after minimize', size() == n, size())
        show(3); look(f'{name}: maximized'); use(f'{name} maximized')
        show(6); show(9); look(f'{name}: maximized, minimized, brought back'); say(f'{name}: still maximized', u.IsZoomed(win), size())
        press(0x5B, 0x10, 0x27 if x == ax else 0x25); time.sleep(.6); look(f'{name}: maximized, sent to the other screen by keys')
        press(0x5B, 0x10, 0x25 if x == ax else 0x27); time.sleep(.6); look(f'{name}: maximized, brought back by keys', picture=False)
        show(9); look(f'{name}: out of maximized'); say(f'{name}: same size after maximize', size() == n, f'{n}, then {size()}')
        a = rect(); to(a[2] - 5, a[3] - 4); mouse(2)
        try: glide(a[2] - 205, a[3] - 104, .5)
        finally: mouse(4)
        look(f'{name}: made smaller by its corner'); d = (n[0] - size()[0], n[1] - size()[1])
        say(f'{name}: the corner follows the pointer', abs(d[0] - 200) < 3 and abs(d[1] - 100) < 3, d)
        a = rect(); to(a[2] - 5, a[3] - 4); mouse(2)
        try: glide(a[2] + 195, a[3] + 96, .5)
        finally: mouse(4)
        look(f'{name}: made larger again', picture=False)
    # Minimized on one screen, asked for on the other: the page must wake at the right scale.
    for i, name in ((1, B), (2, A)):
        click(*spot("$('again')")); time.sleep(1.5); reopen(); look(f'{name}: the browser process ended and came back'); use(f'{name} after the browser came back')
        drag(ax if name == B else bx, y); look(f'{name}: and dragged across after that')

def old_way(A, B, bx, y):
    start('--old'); orange = (0xd9, 0x48, 0x0f)
    look(f'old way, opens on {A}', orange); drag(bx, y); look(f'old way, dragged to {B}', orange)
    print('WebView2 closes:', close())

def scale(B, bx, y, dpi):
    drag(bx, y); look(f'on {B}, before the change'); n = size()
    for turn in ('changed', 'changed back'):
        was = u.GetDpiForWindow(win); print(f'WAITING for a person: the screen is at {was * 100 // 96} %', flush=True)
        end = time.time() + 1500
        while u.GetDpiForWindow(win) == was:
            if time.time() > end: print('nobody changed the scale'); close(); return
            time.sleep(.2)
        now = u.GetDpiForWindow(win); time.sleep(3)
        u.SetWindowPos(win, -1, 0, 0, 0, 0, 0x13)  # above the settings window, and no mouse: the person is using it
        name = f'scale {turn} to {now * 100 // 96} % under the open window'
        look(name); say(f'{name}: the table keeps its words', page("$('A1').value") == 'TP1')
    say('the size is the same after the change and back', size() == n, f'{n}, then {size()}')
    say('closes', close() == 0, '')

def main():
    s = screens()
    first, second = s[0], s[1]
    print('screens', s)
    if first['dpi'] == second['dpi']: raise Stop('both screens have the same scaling')
    A, B = f"{first['dpi'] * 100 // 96} %", f"{second['dpi'] * 100 // 96} %"
    ax, bx, y = first['x'] + 480, second['x'] + 560, 90
    place = os.path.join(HERE, 'bin', 'place.txt')
    if os.path.exists(place): os.remove(place)
    global last
    last = pos()
    if 'old' in sys.argv: return old_way(A, B, bx, y)
    start()
    if max(first['dpi'], second['dpi']) >= 144:
        # The first size would not fit above the taskbar at 150 %.
        f = u.GetDpiForWindow(win) / 96; u.SetWindowPos(win, 0, ax - round(260 * f), y - 14, round(900 * f), round(560 * f), 0x14); still()
    if 'scale' in sys.argv: return scale(B, bx, y, second['dpi'])
    if 'reopen' not in sys.argv: everything(A, B, ax, bx, y, first, second)
    drag(bx, y); still(); where = rect()
    say('closes', close() == 0, f'on {B}')
    start(); look(f'opened again on {B}'); say('opens where it was closed', rect() == where, f'{where}, then {rect()}')
    show(3); say('closes maximized', close() == 0, '')
    start(); look(f'opened again maximized on {B}'); say('opens maximized on the same screen', u.IsZoomed(win) and screen_dpi() == second['dpi'], rect())
    use(f'{B} opened maximized'); show(9); look('and out of maximized'); say('with the size it had', size() == (where[2] - where[0], where[3] - where[1]), size())
    say('closes at the end', close() == 0, '')

def reopen():
    global page
    end = time.time() + 40
    while True:
        try: page = Page(5); return
        except (Stop, ConnectionError, OSError):
            if time.time() > end: raise Stop('the page did not come back')

def screens():
    found = []
    @C.WINFUNCTYPE(C.c_bool, C.c_void_p, C.c_void_p, C.POINTER(W.RECT), W.LPARAM)
    def each(m, dc, r, _):
        a, b = C.c_uint(), C.c_uint(); C.WinDLL('shcore').GetDpiForMonitor(C.c_void_p(m), 0, C.byref(a), C.byref(b))
        r = r.contents; found.append({'x': r.left, 'y': r.top, 'w': r.right - r.left, 'h': r.bottom - r.top, 'dpi': a.value}); return True
    u.EnumDisplayMonitors(None, None, each, 0)
    return sorted(found, key=lambda s: s['x'])

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    began, end = time.time(), 'finished'
    win = proc = None
    try: main()
    except Stop as e: end = f'STOPPED: {e}'
    except Exception as e: end = f'BROKE: {type(e).__name__}: {e}'; import traceback; traceback.print_exc()
    finally:
        mouse(4)
        if proc and proc.poll() is None and win: close()
    bad = [r for r in results if not r['ok']]
    print(f'{end}. {len(results) - len(bad)} of {len(results)} passed in {time.time() - began:.0f} s')
    json.dump({'end': end, 'screens': screens(), 'results': results}, open(os.path.join(OUT, 'results.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
