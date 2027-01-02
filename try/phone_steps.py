# The real Linux window and the real Android app, which sync with each other. Only the radio waves are not there: the chip that Linux's
# Bluetooth service uses and the one in the test phone both belong to netsim, the emulator's pretend radio. window_linux.py has what this uses.
import secrets, xml.etree.ElementTree
LINK = ['dotnet', HERE + '/linktest/bin/Debug/net10.0/linktest.dll']
APP, PHONE_PIN = 'io.github.asseral1012.threeward', '482913'
words_now = lambda: content(by_id('Words')) if by_id('Words') else ''
vault_file = lambda: next(os.path.join(d, 'vault.pv') for d, _, f in os.walk(STICK) if 'vault.pv' in f)
def sync_says(part, seconds=40): wait(lambda: part in words_now(), seconds, f'with "{part}", but: {words_now()}'); say('  the computer says: ' + words_now())
def press_sync(): click('Sync phone'); wait(lambda: by_id('Words'), 10, 'the sync')

# ---- the phone ----
def adb(*a, **k): return subprocess.run(['adb', *a], capture_output=True, **k).stdout
def on_phone(*a): return adb('shell', *a).decode(errors='replace').strip()
def seen():   # everything on its screen: the words, and the middle of the thing that has them
    x = adb('exec-out', 'uiautomator', 'dump', '/dev/tty').decode(errors='replace'); out = []
    x = re.search('<hierarchy.*</hierarchy>', x, re.S)
    for n in xml.etree.ElementTree.fromstring(x[0]).iter('node') if x else ():
        g = lambda k: n.get(k, '')
        l, t, r, b = map(int, re.findall(r'\d+', g('bounds')) or (0, 0, 0, 0))
        out.append((g('text') or g('content-desc'), g('class').split('.')[-1], (l + r) // 2, (t + b) // 2))
    return out
def phone_texts(): return [t for t, *_ in seen() if t]
def phone_find(part, seconds=30, whole=False, last=False):
    end = time.time() + seconds
    while time.time() < end:
        hit = [n for n in seen() if (n[0].lower() == part.lower() if whole else part.lower() in n[0].lower())]   # one Android writes Allow, another ALLOW
        if hit: return hit[-1 if last else 0]
        time.sleep(.3)
    raise Exception(f'the phone never showed "{part}". It shows: ' + ' | '.join(phone_texts()))
def phone_says(part, seconds=40): say('  the phone says: ' + phone_find(part, seconds)[0])
def tap(part, whole=True, last=False): _, _, x, y = phone_find(part, whole=whole, last=last); on_phone('input', 'tap', str(x), str(y)); time.sleep(.8)
def phone_type(n, text): box = [s for s in seen() if s[1] == 'EditText'][n]; on_phone('input', 'tap', str(box[2]), str(box[3])); time.sleep(.5); on_phone('input', 'text', text.replace(' ', '%s')); time.sleep(.5)
def phone_shot(name): open(f'{OUT}/{name}-phone.png', 'wb').write(adb('exec-out', 'screencap', '-p'))
def both(name): shoot(name + '-computer'); phone_shot(name)
def start_app(): on_phone('am', 'start', '-W', '-n', APP + '/.MainActivity'); time.sleep(1)
def bring(file, button):   # a vault file brought over by hand, with the phone's own file picker
    adb('push', file, '/sdcard/Download/' + os.path.basename(file)); tap(button); tap('Show roots'); tap('Downloads', last=True); tap(os.path.basename(file)); time.sleep(1)
def phone_unlock(): phone_find('Unlock with PIN'); phone_type(0, PHONE_PIN); on_phone('input', 'keyevent', '66'); phone_find('Search your credentials')
def leave(): on_phone('input', 'keyevent', '3'); time.sleep(3); start_app()   # to the home screen, and back once the app has really gone from the screen
def at_list(): on_phone('settings', 'put', 'system', 'font_scale', '1.0'); on_phone('am', 'force-stop', 'com.android.permissioncontroller'); on_phone('am', 'force-stop', APP); start_app(); phone_unlock()   # whatever the step before left behind
def phone_vault(): return adb('exec-out', 'run-as', APP, 'cat', 'no_backup/vault/vault.pv')
def same(): must('the phone has the vault of the stick, byte for byte', phone_vault() == open(vault_file(), 'rb').read(), True)
def make(name, seen_, *more):   # a later save of the vault on the stick, with these credentials on top
    out = f'{WORK}/{name}.pv'; say('  ' + sh(*LINK, 'make', master, vault_file(), out, seen_, *more)); return out

on_phone('settings', 'put', 'global', 'device_name', "'Test phone'")
for scale in ('animator_duration', 'transition_animation', 'window_animation'): on_phone('settings', 'put', 'global', scale + '_scale', '0')   # or its screen never stands still
on_phone('settings', 'put', 'global', 'hide_error_dialogs', '1')
say(f"the phone is Android {on_phone('getprop', 'ro.build.version.release')}, Bluetooth {on_phone('settings', 'get', 'global', 'bluetooth_on')}; Linux: {sh('bluetoothctl', 'show').splitlines()[:1]}")

@step('0 a vault on the stick, and a copy of it brought over to the phone by hand')
def _():
    global master
    words = ' '.join(w for _, w in sorted((int(n), w) for n, w in re.findall(r'(\d+)\. +([a-z]+)', cli('init', STICK))))
    say('  ' + cli('enrol', STICK, says=f'{words}\n{PIN}\n{PIN}\n').strip().splitlines()[-1]); master = sh(*LINK, 'key', vault_file(), words); must('the key has', len(master), 64)
    csv = WORK + '/export.csv'; open(csv, 'w').write('name,url,username,password,note\n' + ''.join(f'Site {n:02},https://site{n}.example,user{n},pass-{n}-word,\n' for n in range(1, 13)))
    say('  ' + cli('import', STICK, csv, says=f'{PIN}\ny\ny\n').strip().splitlines()[-1]); put_conf(''); licence(True)   # the sync comes with it
    start_app(); shutil.copy(vault_file(), WORK + '/first.pv'); bring(WORK + '/first.pv', 'Choose your vault file'); phone_find('Type the 12 words'); phone_type(0, words); on_phone('input', 'keyevent', '111'); time.sleep(.5); tap('Open my vault')
    phone_find('What else may open your vault here?', 60); phone_type(0, PHONE_PIN); phone_type(1, PHONE_PIN); on_phone('input', 'keyevent', '111'); time.sleep(.5); tap('Use this PIN'); phone_find('A PIN is on'); tap('Done'); phone_find('Site 01'); phone_shot('0-list')

@step('1 a whole sync, with an edit made just now, and the phone asks for Bluetooth')
def _():
    open_vault('1'); ready('', 'Site 03'); press(*middle(by_id('NotesBox'))); typed('written on the computer')
    tap('Sync'); phone_find('nearby devices'); phone_shot('1-permission'); must('the app locked itself behind that question', 'mStopped=true' in on_phone('dumpsys', 'activity', APP), False); tap('Allow'); phone_says('Press Sync phone in Threeward on your computer.'); phone_shot('1-waiting')
    press_sync(); sync_says('Test phone wants to sync.'); phone_says('Press Allow on your computer.'); both('1-allow'); must('the vault has gone over already', phone_vault() == open(vault_file(), 'rb').read(), False)
    click('Allow'); sync_says('Test phone has the newest vault now.'); phone_says('This phone has the newest vault now.'); both('1-done'); same()
    tap('Done'); tap('Site 03'); phone_says('written on the computer'); on_phone('input', 'keyevent', '4'); must('phones in the list of Linux', sh('bluetoothctl', 'devices'), '')

@step('2 Cancel on the computer, and then once more')
def _():
    at_list(); open_vault('2'); tap('Sync'); phone_find('Press Sync phone'); press_sync(); sync_says('wants to sync'); phone_find('Press Allow'); click('Cancel'); vault_back(); phone_says('did not send the vault, so nothing has changed'); phone_shot('2-cancelled')
    tap('Try again'); phone_find('Press Sync phone'); press_sync(); sync_says('wants to sync'); click('Allow'); sync_says('has the newest vault now.'); phone_says('This phone has the newest vault now.'); same(); tap('Done')

@step('3 the phone leaves the app in the middle: locked, and no longer to be found')
def _():
    at_list(); open_vault('3'); tap('Sync'); phone_find('Press Sync phone'); press_sync(); sync_says('wants to sync'); on_phone('input', 'keyevent', '3'); click('Allow'); sync_says('The connection to the phone was lost'); shoot('3-lost'); click('Close'); vault_back()
    press_sync(); time.sleep(12); must('the computer finds', words_now(), 'Looking for your phone. Open Threeward on it and press Sync there.'); click('Cancel'); vault_back(); start_app(); phone_says('Unlock with PIN'); phone_unlock()

@step('4 the phone goes back in the middle')
def _():
    at_list(); open_vault('4'); tap('Sync'); phone_find('Press Sync phone'); press_sync(); sync_says('wants to sync'); phone_find('Press Allow'); tap('Back'); phone_find('Search your credentials'); click('Allow'); sync_says('The connection to the phone was lost')

def stopped(): return 'mStopped=true' in on_phone('dumpsys', 'activity', APP)
def tap_any(*names): hit = wait(lambda: next((n for n in seen() if n[0].lower() in [a.lower() for a in names]), None), 20, 'one of ' + ', '.join(names)); on_phone('input', 'tap', str(hit[2]), str(hit[3])); time.sleep(.8)
def MAY(what): [on_phone('pm', what, APP, 'android.permission.BLUETOOTH_' + p) for p in ('ADVERTISE', 'CONNECT')]
NO = ('Deny', "Don't allow", 'Don\u2019t allow', 'No')

@step('4a Bluetooth is off on the phone, and then goes off while it waits')
def _():
    at_list(); MAY('grant'); on_phone('svc', 'bluetooth', 'disable'); time.sleep(5); tap('Sync'); phone_says('turn on Bluetooth'); phone_shot('4a-question'); must('the app locked itself behind that question', stopped(), False); tap_any(*NO); phone_says('Bluetooth is off on this phone.'); phone_shot('4a-refused')
    tap('Try again'); phone_find('turn on Bluetooth'); tap_any('Allow', 'Yes'); phone_says('Press Sync phone in Threeward on your computer.', 60); time.sleep(2)
    on_phone('svc', 'bluetooth', 'disable'); phone_says('Bluetooth was switched off on this phone.'); on_phone('svc', 'bluetooth', 'enable'); time.sleep(6); tap('Try again'); phone_says('Press Sync phone in Threeward on your computer.'); tap('Back'); phone_find('Search your credentials')

@step('4b Threeward may not use Bluetooth, and very large text')
def _():
    at_list(); MAY('revoke'); on_phone('settings', 'put', 'system', 'font_scale', '2.0'); time.sleep(2); start_app(); phone_unlock()
    tap('Sync'); phone_find('nearby devices'); tap_any(*NO); phone_says('Threeward may not use Bluetooth.'); phone_shot('4b-refused'); tap('Try again'); phone_find('nearby devices'); tap('Allow'); phone_says('Press Sync phone in Threeward on your computer.'); phone_shot('4b-waiting'); tap('Back')
    on_phone('settings', 'put', 'system', 'font_scale', '1.0'); time.sleep(2); start_app(); phone_unlock() if any('Unlock with PIN' in t for t in phone_texts()) else None; phone_find('Search your credentials')

@step('5 this phone has more than the computer')
def _():
    MAY('grant'); before = make('more', 0, 'only-on-this-phone.example'); on_phone('settings', 'put', 'system', 'font_scale', '1.0'); on_phone('am', 'force-stop', APP); start_app(); bring(before, 'Bring over a newer vault file'); phone_unlock(); phone_find('only-on-this-phone.example')
    open_vault('5'); ready('', 'Site 04'); press(*middle(by_id('NotesBox'))); typed('one'); key('ctrl+s'); time.sleep(1); press(*middle(by_id('NotesBox'))); typed(' and two')   # two saves, so that this one is later
    tap('Sync'); phone_find('Press Sync phone'); press_sync(); sync_says('wants to sync'); click('Allow'); phone_says('only-on-this-phone.example'); phone_shot('5-question'); tap('Keep this one'); sync_says('did not take the vault'); phone_says('Nothing has changed on this phone.'); both('5-kept')
    must('the phone kept its own', phone_vault() == open(before, 'rb').read(), True); click('Close'); vault_back()
    tap('Try again'); phone_find('Press Sync phone'); press_sync(); sync_says('wants to sync'); click('Allow'); phone_find('only-on-this-phone.example'); tap('Take it anyway'); sync_says('has the newest vault now.'); phone_says('This phone has the newest vault now.'); same(); tap('Done'); phone_find('Site 01'); must('it is gone from the list', any('only-on-this-phone' in t for t in phone_texts()), False)

@step('5a a vault file brought over by hand that has less')
def _():
    more = make('more5a', 20, 'only-on-this-phone.example'); less = make('less5a', 30); on_phone('am', 'force-stop', APP); start_app(); bring(more, 'Bring over a newer vault file'); phone_unlock(); phone_find('only-on-this-phone.example')
    def again(): phone_find('Unlock with PIN'); phone_type(0, PHONE_PIN); on_phone('input', 'keyevent', '66'); phone_says('This phone has something that is missing there')
    leave(); bring(less, 'Bring over a newer vault file'); again(); phone_shot('5a-question'); tap('Keep this one'); phone_find('only-on-this-phone.example'); must('the phone kept its own', phone_vault() == open(more, 'rb').read(), True)
    leave(); bring(less, 'Bring over a newer vault file'); again(); leave(); again(); must('left while it asks: it asks again', True, True); tap('Take it anyway'); phone_find('Site 01'); must('it is gone from the list', any('only-on-this-phone' in t for t in phone_texts()), False); must('the new one is there', phone_vault() == open(less, 'rb').read(), True)
    leave(); phone_unlock(); must('and it does not ask again', any('Keep this one' in t for t in phone_texts()), False)

@step('6 an old vault on the stick')
def _():
    MAY('grant'); newer = make('newer', 99); on_phone('settings', 'put', 'system', 'font_scale', '1.0'); on_phone('am', 'force-stop', APP); start_app(); bring(newer, 'Bring over a newer vault file'); phone_unlock()
    open_vault('6'); tap('Sync'); phone_find('Press Sync phone'); press_sync(); sync_says('wants to sync'); click('Allow'); sync_says('already had a newer vault'); phone_says('is older than one this phone has already opened'); both('6-older'); must('the phone kept its own', phone_vault() == open(newer, 'rb').read(), True)
    tap('Back'); leave(); tap('Forget this phone'); tap('Forget'); phone_find('Choose your vault file')

say('done')
