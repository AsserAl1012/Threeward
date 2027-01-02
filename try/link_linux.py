#!/usr/bin/env python3
"""Throwaway: the Linux app's Bluetooth part against real BlueZ, with a chip and phones that are not there (radio.py)."""
import os, secrets, subprocess, threading, time, traceback
from radio_client import GOT, Radio
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(HERE); OUT = HERE + '/out'; os.makedirs(OUT, exist_ok=True)
LINK = ['dotnet', HERE + '/linktest/bin/Debug/net10.0/linktest.dll']
MINE, OTHER = secrets.token_hex(32), secrets.token_hex(32)
failed = []
def say(*what): print(time.strftime('%H:%M:%S'), *what, flush=True)
def sh(line): r = subprocess.run(line, shell=True, capture_output=True, text=True); return (r.stdout + r.stderr).strip()
def must(what, good, more=''):
    if not good: failed.append(what)
    say('   ', 'ok   ' if good else 'WRONG', what, more)

class Sync:
    """One press of Sync phone on the computer."""
    def __init__(self, size, seconds=60, *more, key=MINE):
        self.vault = os.urandom(size); self.file = OUT + '/vault'; open(self.file, 'wb').write(self.vault)
        self.p = subprocess.Popen([*LINK, key, self.file, str(seconds), *more], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        self.lines = []; self.t = threading.Thread(target=self.read, daemon=True); self.t.start()
    def read(self):
        last = ''
        for line in self.p.stdout:
            line = line.rstrip(); self.lines.append(line)
            if 'Sending' not in line or 'Sending' not in last: print('        computer', line, flush=True)
            last = line
    def end(self, seconds=90): self.t.join(seconds); self.p.kill(); return self.lines[-1] if self.lines else '(nothing)'
    def wait(self, text, seconds=40):
        for _ in range(seconds * 10):
            if any(text in l for l in self.lines): return True
            time.sleep(.1)
        must(f'the computer says "{text}"', False)
    def arrived(self, id): return os.path.exists(GOT + id) and open(GOT + id, 'rb').read() == self.vault

def left(): return sh('bluetoothctl devices')
def discovering(): return 'Discovering: yes' in sh('bluetoothctl show')
def step(name):
    def run(do):
        say(name)
        try: do()
        except Exception: failed.append(name); traceback.print_exc()
    return run

@step('1 no Bluetooth service at all')
def _(): sh('sudo systemctl stop bluetooth'); last = Sync(10).end(40); must('says so, and at once', 'not running' in last and float(last.split()[0]) < 5, last)

@step('2 the service, but no chip')
def _(): say(sh('sudo modprobe hci_vhci; sudo chmod 666 /dev/vhci; ls -l /dev/vhci; sudo systemctl start bluetooth; sleep 2; systemctl is-active bluetooth; bluetoothctl --version')); last = Sync(10).end(40); must('says so', 'no Bluetooth that can do this' in last, last)

radio = Radio(MINE, lambda what: must(what, False)); radio.wait('the chip is there')
for _ in range(40):
    if 'Controller' in sh('bluetoothctl list'): break
    time.sleep(.25)
time.sleep(2); say(sh('bluetoothctl show'))

@step('3 switched off')
def _(): say(sh('bluetoothctl power off')); time.sleep(1); last = Sync(10).end(40); must('says so', 'Bluetooth is off' in last, last); say(sh('bluetoothctl power on')); time.sleep(1)

@step('4 a whole sync')
def _():
    for size in (5000, 100000):
        radio.phone('a'); s = Sync(size); last = s.end(); must(f'{size} bytes', 'DONE Pixel 8 has the newest vault now.' in last, last); must('byte for byte', s.arrived('a')); radio.off('a')
    time.sleep(1); must('Linux keeps no phone in its list', left() == '', left()); must('and has stopped looking', not discovering())

@step('5 the other answers, and not allowed')
def _():
    for answer, words in (('OLDER', 'already had a newer vault'), ('REFUSED', 'did not take the vault')):
        radio.phone('a', answer=answer, name='Åse’s 手机 📱'); last = Sync(3000).end(); must(answer, words in last and 'Åse’s 手机 📱' in last, last); radio.off('a')
    n = len(radio.lines); radio.phone('a'); last = Sync(3000, 30, 'no').end(); must('not allowed', 'NOT ALLOWED' in last, last); radio.wait('a disconnected', n); radio.off('a'); must('no vault went over', not os.path.exists(GOT + 'a'))

@step('6 a phone with another vault first, yours later')
def _():
    radio.phone('b', key=OTHER); s = Sync(5000); s.wait('another vault nearby'); radio.phone('a'); last = s.end(); must('yours is found', 'DONE' in last, last); must('byte for byte', s.arrived('a')); radio.off('a'); radio.off('b')

@step('7 the phone goes in the middle')
def _(): radio.phone('a', drop=20000); last = Sync(100000).end(); must('says so', 'connection to the phone was lost' in last, last); radio.off('a')

@step('8 closed while looking, and while sending')
def _():
    last = Sync(10, 4).end(); must('looking', 'CANCELLED' in last, last); must('it has stopped looking', not discovering())
    n = len(radio.lines); radio.phone('a'); s = Sync(12000000, 4); last = s.end(); must('sending', 'CANCELLED' in last and any('Sending' in l for l in s.lines), last); radio.wait('a disconnected', n); radio.off('a')
    for _ in range(45):   # the one with another vault was seen again after Linux had to forget it. Linux lets go of those after 30 seconds.
        if not left(): break
        time.sleep(1)
    must('Linux keeps no phone in its list', left() == '', left()); say(sh('sudo find /var/lib/bluetooth -type f | while read f; do echo "== $f"; sudo head -c 700 "$f"; done'))

@step('9 Bluetooth switched off in the middle')
def _():
    for after in (.5, .8, 1, 1.3):   # BlueZ now and then leaves the piece on its way without an answer
        radio.phone('a'); s = Sync(12000000); s.wait('Sending the vault to Pixel 8: 0 %'); time.sleep(after); sh('bluetoothctl power off'); s.end(20); last = next((l for l in s.lines if 'FAILED' in l), ''); must('ends with words', 'The connection to the phone was lost' in last, last); say(sh('bluetoothctl power on')); time.sleep(1); radio.off('a')
    s = Sync(10); s.wait('Looking'); time.sleep(2); say(sh('bluetoothctl power off')); last = s.end(20); must('while looking', 'FAILED' in last, last); say(sh('bluetoothctl power on')); time.sleep(1)

@step('10 the service stops in the middle')
def _():
    radio.phone('a'); s = Sync(12000000); s.wait('Sending the vault to Pixel 8: 0 %'); time.sleep(1); sh('sudo systemctl stop bluetooth'); last = s.end(40); must('ends with words', 'FAILED' in last, last); radio.off('a')
    sh('sudo systemctl start bluetooth'); time.sleep(4); sh('bluetoothctl power on'); time.sleep(1); radio.phone('a'); last = Sync(5000).end(); must('and works again after', 'DONE' in last, last); radio.off('a')

say(f'{len(failed)} WRONG: ' + '; '.join(failed) if failed else 'everything is right'); raise SystemExit(bool(failed))
