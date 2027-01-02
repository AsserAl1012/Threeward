# The steps of the sync in the real Linux window. window_linux.py has what they use. The radio and the phones are not there: radio.py.
import secrets
from radio_client import GOT, Radio
LINK = ['dotnet', HERE + '/linktest/bin/Debug/net10.0/linktest.dll']
words_now = lambda: content(by_id('Words')) if by_id('Words') else ''
vault_file = lambda: next(os.path.join(d, 'vault.pv') for d, _, f in os.walk(STICK) if 'vault.pv' in f)
def sync_says(part, seconds=30): wait(lambda: part in words_now(), seconds, f'with "{part}", but: {words_now()}'); say('  it says: ' + words_now())
def arrived(id='a'): return os.path.exists(GOT + id) and open(GOT + id, 'rb').read() == open(vault_file(), 'rb').read()
def press_sync(): click('Sync phone'); wait(lambda: by_id('Words'), 10, 'the sync')
def wrong(what): must(what, 'no', 'yes')
radio = None

@step('set up a vault with the terminal app')
def _():
    global master
    words = ' '.join(w for _, w in sorted((int(n), w) for n, w in re.findall(r'(\d+)\. +([a-z]+)', cli('init', STICK))))
    say('  ' + cli('enrol', STICK, says=f'{words}\n{PIN}\n{PIN}\n').strip().splitlines()[-1]); master = sh(*LINK, 'key', vault_file(), words); must('the key has', len(master), 64)
    csv = WORK + '/export.csv'; open(csv, 'w').write('name,url,username,password,note\n' + ''.join(f'Site {n:02},https://site{n}.example,user{n},pass-{n}-word,\n' for n in range(1, 13)))
    say('  ' + cli('import', STICK, csv, says=f'{PIN}\ny\ny\n').strip().splitlines()[-1]); put_conf('')

@step('0 without a licence, and then with one')
def _():
    def licence_page(name): wait(lambda: named('Use this licence'), 10, 'the licence'); time.sleep(.5); must_say('Sync comes with the licence.'); shoot(name); must('a sync', by_id('Words') is None, True)
    open_vault('0'); ready('', 'Site 02'); press(*middle(by_id('NotesBox'))); typed('not saved yet'); click('Sync phone'); licence_page('0-licence'); fits('the licence page'); must('the keyboard is on', on_keyboard(), 'Free version')
    click('Close'); vault_back(); must('the keyboard is on', on_keyboard(), 'Sync phone'); must('the notes', content(by_id('NotesBox')).endswith('not saved yet'), True)
    key('Return'); licence_page('0-licence-by-keyboard'); press(*middle(find('Paste your licence here'))); pasted(TEST_LICENCE); click('Use this licence'); time.sleep(.5); shoot('0-added'); click('Close'); vault_back(); must('the keyboard is on', on_keyboard(), 'Sync phone')
    click('Sync phone'); sync_says('not running'); click('Close'); vault_back(); must('the notes', content(by_id('NotesBox')).endswith('not saved yet'), True)
    for n in (20, 32): stop(); licence(False); put_conf(f'font_size = {n}\n'); open_vault(f'0-{n}'); click('Sync phone'); licence_page(f'0-licence-{n}')
    put_conf(''); licence(True)

@step('1 no Bluetooth on this PC')
def _():
    open_vault('1'); shoot('1-vault'); fits('the vault window'); press_sync(); sync_says('not running'); shoot('1-no-bluetooth'); must('an Allow button', bool(named('Allow')), False)
    click('Close'); vault_back(); must('the keyboard is on', on_keyboard(), 'Sync phone')

os.system('sudo systemctl start bluetooth'); radio = Radio(master, wrong); radio.wait('the chip is there'); time.sleep(4); sh('bluetoothctl', 'power', 'on')

@step('2 a whole sync')
def _():
    open_vault('2'); press_sync(); sync_says('Looking for your phone'); shoot('2-looking'); radio.phone('a'); sync_says('Pixel 8 wants to sync.'); shoot('2-question'); must('nothing sent yet', os.path.exists(GOT + 'a'), False)
    click('Allow'); sync_says('has the newest vault now.'); shoot('2-done'); must('the phone has the vault of the stick, byte for byte', arrived(), True); must('an Allow button', bool(named('Allow')), False)
    key('Escape'); vault_back(); must('the keyboard is on', on_keyboard(), 'Sync phone'); radio.off('a'); must('phones in the list of Linux', sh('bluetoothctl', 'devices'), '')

@step('3 Cancel instead of Allow, and then again')
def _():
    n = len(radio.lines); radio.phone('a'); open_vault('3'); press_sync(); sync_says('wants to sync'); click('Cancel'); vault_back(); radio.wait('a disconnected', n); must('nothing was sent', os.path.exists(GOT + 'a'), False); radio.off('a'); radio.phone('a')   # Try again
    press_sync(); sync_says('wants to sync'); click('Allow'); sync_says('has the newest vault now.'); must('byte for byte', arrived(), True); radio.off('a')

@step('3a Bluetooth goes off while it asks')
def _():
    radio.phone('a'); open_vault('3a'); press_sync(); sync_says('wants to sync'); sh('bluetoothctl', 'power', 'off'); time.sleep(1); click('Allow'); sync_says('connection to the phone was lost', 5); must('nothing was sent', os.path.exists(GOT + 'a'), False); shoot('3a-off')
    click('Close'); vault_back(); press_sync(); sync_says('Bluetooth is off on this PC', 5); click('Close'); vault_back(); sh('bluetoothctl', 'power', 'on'); time.sleep(1); radio.off('a')

@step('4 an edit that is not saved goes along')
def _():
    before = open(vault_file(), 'rb').read(); radio.phone('a'); open_vault('4'); ready('', 'Site 03'); press(*middle(by_id('NotesBox'))); typed('half a note'); press_sync(); sync_says('wants to sync'); click('Allow'); sync_says('has the newest vault now.')
    must('it was saved first', open(vault_file(), 'rb').read() != before, True); must('byte for byte', arrived(), True); click('Close'); vault_back(); must('the notes', content(by_id('NotesBox')).endswith('half a note'), True); radio.off('a')

@step('5 what the phone answers, and a phone with another vault')
def _():
    open_vault('5')
    for answer, part in (('OLDER', 'already had a newer vault'), ('REFUSED', 'did not take the vault')):
        radio.phone('a', answer=answer); press_sync(); sync_says('wants to sync'); click('Allow'); sync_says(part); shoot('5-' + answer); click('Close'); vault_back(); radio.off('a')
    radio.phone('b', key=secrets.token_hex(32)); press_sync(); sync_says('another vault nearby'); shoot('5-another'); click('Cancel'); vault_back(); radio.off('b')

@step('6 an old vault put on the stick meanwhile')
def _():
    new = open(vault_file(), 'rb').read(); old = open(vault_file() + '.bak', 'rb').read(); radio.phone('a'); open_vault('6'); press_sync(); sync_says('wants to sync'); open(vault_file(), 'wb').write(old); click('Allow')
    sync_says('not the one you have open'); shoot('6-old'); must('nothing was sent', os.path.exists(GOT + 'a'), False); open(vault_file(), 'wb').write(new); radio.off('a')

@step('7 the stick goes while it asks, and a lock by hand')
def _():
    n = len(radio.lines); radio.phone('a'); open_vault('7'); press_sync(); sync_says('wants to sync'); os.rename(STICK, AWAY); wait(lambda: 'your stick was taken out' in content(by_id('Message')), 10); shoot('7-locked'); must('the question is gone', by_id('Words') is None, True); radio.wait('a disconnected', n); radio.off('a'); radio.phone('a')   # Try again
    os.rename(AWAY, STICK); unlock(); n = len(radio.lines); press_sync(); sync_says('wants to sync'); key('ctrl+l'); wait(lambda: named('PIN'), 10); radio.wait('a disconnected', n); radio.off('a'); radio.phone('a'); unlock(); press_sync(); sync_says('wants to sync'); click('Allow'); sync_says('has the newest vault now.'); must('byte for byte', arrived(), True); radio.off('a')

@step('8 the keyboard alone')
def _():
    radio.phone('a'); open_vault('8'); seen = []
    for _ in range(25):
        if on_keyboard() == 'Sync phone': break
        key('Tab'); seen.append(on_keyboard())
    say('  Tab after Tab: ' + ' | '.join(seen)); key('Return'); sync_says('wants to sync'); say('  the keyboard is on: ' + on_keyboard()); key('Tab'); must('Tab', on_keyboard(), 'Allow'); shoot('8-allow'); key('space'); sync_says('has the newest vault now.'); say('  the keyboard is on: ' + on_keyboard())
    key('Tab'); must('Tab', on_keyboard(), 'Close'); key('space'); vault_back(); must('the keyboard is on', on_keyboard(), 'Sync phone'); radio.off('a')

@step('9 other looks, large text, the smallest window')
def _():
    for look, size in (('dark', 13), ('paper', 20), ('contrast', 32)):
        put_conf((f'theme = "{look}"\n' if look == 'dark' else f'scheme = "{look}"\n') + f'font_size = {size}\n'); radio.phone('a', name='The phone of somebody with a really long name, longer than most'); open_vault(f'9-{look}'); sh('xdotool', 'windowsize', '--sync', window(), 680, 480); time.sleep(.6)
        shoot(f'9-{look}-vault'); fits(f'the smallest vault window at {size}'); press_sync(); sync_says('wants to sync'); time.sleep(.4); shoot(f'9-{look}-question'); key('Tab'); key('Tab'); time.sleep(.3); must('Tab Tab', on_keyboard(), 'Cancel'); shoot(f'9-{look}-buttons'); fits(f'the question at {size}'); stop(); radio.off('a')
    put_conf('')
