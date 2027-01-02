"""Throwaway: starts radio.py and tells it which phones there are."""
import json, os, subprocess, threading, time
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = HERE + '/out'; GOT = OUT + '/got'
PHONE, PYTHON = os.path.dirname(HERE) + '/android/phone/build/install/phone/bin/phone', os.environ['BUMBLE'] + '/bin/python'

class Radio:
    """key: the master key its phones have, in hex. wrong: called with a sentence when something does not come."""
    def __init__(self, key, wrong):
        self.key, self.wrong = key, wrong
        self.p = subprocess.Popen([PYTHON, HERE + '/radio.py', PHONE], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=open(OUT + '/radio.err', 'a'), text=True)
        self.lines = []; threading.Thread(target=self.read, daemon=True).start()
    def read(self):
        for line in self.p.stdout: self.lines.append(line.strip()); print('            radio', line.strip(), flush=True)
    def do(self, **c): self.p.stdin.write(json.dumps(c) + '\n'); self.p.stdin.flush()
    def phone(self, id, key=None, name='Pixel 8', **more):
        if os.path.exists(GOT + id): os.remove(GOT + id)
        n = len(self.lines); self.do(do='phone', id=id, name=name, key=key or self.key, file=GOT + id, **more); self.wait(id + ' shows itself', n)
    def off(self, id): n = len(self.lines); self.do(do='off', id=id); self.wait(id + ' is off', n)
    def wait(self, text, since=0, seconds=25):
        for _ in range(seconds * 10):
            if any(text in l for l in self.lines[since:]): return True
            time.sleep(.1)
        self.wrong(f'the radio never said "{text}"')
