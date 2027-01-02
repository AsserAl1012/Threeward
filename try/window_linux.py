#!/usr/bin/env python3
# The settings screen in the real Linux app, a Debug build, on an X screen that nobody sees (Xvfb) and on a made-up vault.
# Everything is found by the name that a screen reader gets, and pressed with the real mouse or the keyboard.
import os, re, shutil, subprocess, sys, time, traceback
import gi
gi.require_version('Atspi', '2.0')
from gi.repository import Atspi
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(HERE)
OUT, WORK = HERE + '/out', os.environ['RUNNER_TEMP'] + '/play'
DATA, CONF, STICK, AWAY = WORK + '/data', WORK + '/config', WORK + '/stick', WORK + '/away'
FILE, LICENCE, LOG = CONF + '/threeward/config.toml', DATA + '/threeward/licence.txt', WORK + '/gui.log'
DEBUG = '/bin/Debug/net10.0/'
GUI, CLI = ROOT + '/src/PassVault.Linux' + DEBUG + 'threeward-gui.dll', ROOT + '/src/PassVault.Cli' + DEBUG + 'threeward.dll'
PIN = '482917'
for d in (OUT, DATA, CONF + '/threeward', STICK): os.makedirs(d, exist_ok=True)
read = lambda p: open(p, encoding='utf-8', newline='').read()
ENV = dict(os.environ, XDG_DATA_HOME=DATA, XDG_CONFIG_HOME=CONF, PASSVAULT_STICKS=STICK, PASSVAULT_LICENCE_KEY=read(HERE + '/test-public-key.txt').strip())
TEST_LICENCE = read(HERE + '/test-licence.txt')
# the paper each look has, out of Look.cs. "default" is the theme's own, on a desktop that is light.
PAPER = {'default': '#F3F3F3', 'paper': '#F3EDE1', 'contrast': '#000000', 'midnight': '#0B1020', 'forest': '#0A1A12', 'rose': '#1C0D17',
         'ocean': '#07161A', 'lavender': '#EFECF8', 'sand': '#F0DCC5', 'ember': '#1B0F08', 'mono': '#111111', 'your own': '#0F1D1B'}
FREE = ('default', 'paper', 'contrast')
failed, proc = [], None
ONLY = [o for o in os.environ.get('ONLY', '').split(';') if o]   # the first words of the steps to do, or nothing for all of them

def say(t): print(time.strftime('%H:%M:%S  ') + str(t), flush=True)
def sh(*a, **k): return subprocess.run([str(x) for x in a], capture_output=True, text=True, **k).stdout.strip()

# ---- the window ----
def window():
    ids = sh('xdotool', 'search', '--onlyvisible', '--name', '^Threeward').split()
    return ids[-1] if ids else None
def place():
    t = sh('xwininfo', '-id', window())
    return tuple(int(re.search(k + r':\s+(-?\d+)', t).group(1)) for k in ('Absolute upper-left X', 'Absolute upper-left Y', 'Width', 'Height'))
def screen(): sh('import', '-window', 'root', WORK + '/root.png'); return Image.open(WORK + '/root.png').convert('RGB')
def shoot(name):
    x, y, w, h = place(); im = screen().crop((x, y, x + w, y + h)); im.save(f'{OUT}/{name}.png'); return im
def dot(im, x, y): return '#%02X%02X%02X' % im.getpixel((int(x), int(y)))

# ---- what is on it, by name ----
def app():
    desk = Atspi.get_desktop(0)
    for i in range(desk.get_child_count()):
        a = desk.get_child_at_index(i)
        if a and 'threeward' in (a.get_name() or '').lower(): return a
def walk(n, depth=0):
    if n is None: return
    yield n, depth
    for i in range(n.get_child_count()): yield from walk(n.get_child_at_index(i), depth + 1)
def nodes(): return [n for n, _ in walk(app())]
def has(n, state): return n.get_state_set().contains(state)
def lit(n): return any(has(n, s) for s in (Atspi.StateType.CHECKED, Atspi.StateType.SELECTED, Atspi.StateType.PRESSED))
def named(name): return [n for n in nodes() if n.get_name() == name and has(n, Atspi.StateType.SHOWING)]
def find(name):
    hit = named(name)
    if not hit: raise Exception(f'nothing on screen is called "{name}". There is: ' + ' | '.join(texts()))
    return hit[0]
def by_id(i):
    for n in nodes():
        if n.get_accessible_id() == i: return n
def texts(): return list(dict.fromkeys(n.get_name() for n in nodes() if n.get_name() and has(n, Atspi.StateType.SHOWING)))
def content(n):
    t = n.get_text_iface()
    return Atspi.Text.get_text(t, 0, Atspi.Text.get_character_count(t)) if t else n.get_name()
def box(n): r = Atspi.Component.get_extents(n, Atspi.CoordType.SCREEN); return r.x + shift[0], r.y + shift[1], r.width, r.height
def on_keyboard():
    hit = [n for n in nodes() if has(n, Atspi.StateType.FOCUSED)]
    return hit[-1].get_name() if hit else '(nothing)'
def wait(what, seconds=30, why=''):
    end = time.time() + seconds
    while time.time() < end:
        try:
            got = what()
            if got: return got
        except Exception: pass
        time.sleep(.25)
    raise Exception(f'waited {seconds} seconds for nothing {why}. On screen: ' + ' | '.join(texts() if app() else ['no app']))

# ---- the mouse and the keyboard ----
def to(x, y): sh('xdotool', 'mousemove', int(x), int(y)); time.sleep(.12)
def press(x, y): to(x, y); sh('xdotool', 'click', 1); time.sleep(.35)
def key(*k):
    for each in k: sh('xdotool', 'key', '--clearmodifiers', each); time.sleep(.15)
def typed(text): sh('xdotool', 'type', '--delay', 30, '--', text); time.sleep(.3)
def pasted(text): subprocess.run(['xclip', '-selection', 'clipboard'], input=text.encode(), stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL); key('ctrl+v'); time.sleep(.4)   # as people do with a licence: typing it loses the line ends
def middle(n): x, y, w, h = box(n); return x + w / 2, y + h / 2
def reach(name):   # with large text the settings scroll: the wheel, until it is between the strip at the top and the buttons below
    n = find(name)
    ends = named('Back to default')
    if not ends or name in ('Back to default', 'Cancel', 'Save'): return n
    x, y, w, h = place(); top = y + 60; bottom = box(ends[0])[1] - 10
    pane = next((p for p in nodes() if p.get_accessible_id() == 'Scroller' and has(p, Atspi.StateType.SHOWING)), None)
    if pane: top = box(pane)[1]
    for _ in range(80):
        _, ny, _, nh = box(n)
        if ny >= top - 1 and ny + nh <= bottom + 1: break
        to(x + w / 2, (top + bottom) / 2); sh('xdotool', 'click', 5 if ny + nh > bottom else 4); time.sleep(.08)
    return n
def click(name): press(*middle(reach(name)))

# ---- checks. One that is wrong is remembered, and the step goes on ----
def must(what, is_, wanted):
    if is_ == wanted: say(f'  {what}: {is_}')
    else:
        failed.append(what); say(f"  WRONG  {what} is '{is_}', not '{wanted}'"); failed_shot()
def must_say(part):
    t = content(by_id('Message') or find(part))
    if part in t: say(f'  it says: {t}')
    else: must('what it says', t, '... ' + part + ' ...')
def conf(): return read(FILE) if os.path.lexists(FILE) else '(no file)'
def put_conf(text):
    if os.path.lexists(FILE): os.remove(FILE)
    with open(FILE, 'w', encoding='utf-8', newline='') as f: f.write('[look]\nbackend = "x11"\n' + text)
def in_file():
    t = conf(); return ' '.join((re.search(rf'(?m)^{k} = ([^\r\n]*)', t) or [0, '-'])[1] for k in ('scheme', 'font_size', 'list_side', 'rows', 'theme'))
def licence(there):
    if there: open(LICENCE, 'w').write(TEST_LICENCE)
    elif os.path.exists(LICENCE): os.remove(LICENCE)
def size(): p = find('Text size: smaller').get_parent(); return next(c.get_name() for c in (p.get_child_at_index(i) for i in range(p.get_child_count())) if (c.get_name() or '').isdigit())
def picks():
    on = [n.get_name() for n in nodes() if ': ' in (n.get_name() or '') and n.get_role() in (Atspi.Role.RADIO_BUTTON, Atspi.Role.TOGGLE_BUTTON) and has(n, Atspi.StateType.SHOWING) and lit(n)]
    return '; '.join(o.replace(', comes with the licence', '').replace('List of credentials', 'list') for o in on if not o.startswith(('Movement: ', 'While unlocking: '))) + '; size ' + size()
def size_to(want):
    now = int(size()); n = reach('Text size: ' + ('bigger' if want > now else 'smaller'))
    for _ in range(abs(want - now)): press(*middle(n)); n = reach('Text size: ' + ('bigger' if want > now else 'smaller'))
    must('text size', size(), str(want))
def card(name): return f'Colours: {name}' + ('' if name in FREE else ', comes with the licence')
def tried(im):   # the paper of the preview, near its lower left corner
    x, y, w, h = box(by_id('Preview')); wx, wy, _, _ = place(); return dot(im, x - wx + 7, y - wy + h - 7)
def paper(im): return dot(im, 8, im.height / 2)
def state():
    row = [n.get_name() for n in nodes() if n.get_role() == Atspi.Role.LIST_ITEM and has(n, Atspi.StateType.SHOWING) and lit(n)]
    crest = [n.get_name() for n in nodes() if (n.get_name() or '').startswith("This vault's crest")]
    return f"search '{content(find('Search'))}', lit {row}, open '{content(find('Website or app')) if named('Website or app') else ''}', {crest}"
def ready(search, name):
    click('Search'); typed(search); n = next(n for n in nodes() if n.get_role() == Atspi.Role.LIST_ITEM and (n.get_name() or '').startswith(name)); press(*middle(n)); return state()
def gear(): click('Settings'); wait(lambda: named('Back to default'), 10, 'the settings')
def vault_back(): wait(lambda: named('Search'), 10, 'the vault'); time.sleep(.3)
def save(wanted, back=True):
    click('Save'); time.sleep(.5); must('config.toml', in_file(), wanted)
    if back: vault_back()
def fits(what):   # every button and box inside the window, or in the part that scrolls
    x, y, w, h = place(); out = []
    for n in nodes():
        if has(n, Atspi.StateType.SHOWING) and n.get_name() in ('Back to default', 'Cancel', 'Save', 'Settings', 'Import', 'Back up', 'Lock  (Ctrl+L)', 'Search', 'Close', 'Use this licence', 'Add credential  (Ctrl+N)'):
            a, b, c, d = box(n)
            if a < x or b < y or a + c > x + w or b + d > y + h: out.append(n.get_name())
    say(f'  {what} is {w} x {h} at {x},{y}'); must('what sticks out of ' + what, ', '.join(out), '')

# ---- the app ----
def start(*args, env=None):
    global proc
    proc = subprocess.Popen(['dotnet', GUI, *args], env=env or ENV, stdout=open(LOG, 'a'), stderr=subprocess.STDOUT)
    wait(window, 40, 'a window'); wait(lambda: app() and by_id('State'), 40, 'the app by name'); time.sleep(.5)
def unlock():
    wait(lambda: named('PIN'), 30, 'the PIN box'); time.sleep(.4); sh('xdotool', 'windowfocus', '--sync', window()); typed(PIN)
    wait(lambda: named('Search'), 60, 'the vault'); time.sleep(.5)
def open_vault(name, *args, env=None):
    start(*args, env=env); wait(lambda: named('PIN'), 30, 'the PIN box'); shoot(name + '-unlock'); m = by_id('Message')
    if m and content(m): say('  the first screen says: ' + content(m))
    unlock()
def failed_shot():
    screen().save(f'{OUT}/failed-{len(failed)}.png')
    if 'phone_shot' in globals(): phone_shot(f'failed-{len(failed)}')
def stop():
    global proc
    if proc and proc.poll() is None:
        proc.terminate()
        try: proc.wait(5)
        except subprocess.TimeoutExpired: proc.kill(); proc.wait()
    proc = None
def step(name):
    def run(do):
        if ONLY and not any(name.startswith(o) for o in ONLY): return
        say(name)
        try: do()
        except Exception as e:
            failed.append(name); say(f'FAILED: {name} - {e}'); print(''.join(traceback.format_exc().splitlines(True)[-6:]), flush=True); failed_shot()
        finally:
            stop()
            if os.path.exists(AWAY): os.rename(AWAY, STICK)
    return run

def cli(*a, says=''):
    r = subprocess.run(['dotnet', CLI, *a], env=ENV, input=says, text=True, capture_output=True); return r.stdout + r.stderr
def set_up():
    words = ' '.join(w for _, w in sorted((int(n), w) for n, w in re.findall(r'(\d+)\. +([a-z]+)', cli('init', STICK))))
    say('  ' + cli('enrol', STICK, says=f'{words}\n{PIN}\n{PIN}\n').strip().splitlines()[-1])
    csv = WORK + '/export.csv'; open(csv, 'w').write('name,url,username,password,note\n' + ''.join(f'Site {n:02},https://site{n}.example,user{n},pass-{n}-word,\n' for n in range(1, 13)))
    say('  ' + cli('import', STICK, csv, says=f'{PIN}\ny\ny\n').strip().splitlines()[-1]); say('  ' + next(l for l in cli('status', STICK).splitlines() if 'crest' in l).strip())

shift = (0, 0)
say(f"{sh('lsb_release', '-ds')}, screen {sh('xdotool', 'getdisplaygeometry')}")
subprocess.Popen(['openbox', '--sm-disable'], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL); time.sleep(1)
sh('gdbus', 'call', '--session', '--dest', 'org.a11y.Bus', '--object-path', '/org/a11y/bus', '--method', 'org.freedesktop.DBus.Properties.Set', 'org.a11y.Status', 'IsEnabled', '<true>')
Atspi.init(); Atspi.get_desktop(0).set_cache_mask(Atspi.Cache.NONE)
exec(compile(read(HERE + '/' + sys.argv[1]), sys.argv[1], 'exec'))
print('---- what the app wrote\n' + '\n'.join(l for l in read(LOG).splitlines() if l.strip())[-3000:], flush=True)
say(f'{len(failed)} FAILED: ' + '; '.join(failed) if failed else 'every step went through'); sys.exit(1 if failed else 0)
