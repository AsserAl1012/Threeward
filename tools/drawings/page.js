// Runs in Edge, behind the scene and its scene.js: plays the scene frame by frame, notes what every part does,
// and sends it all back to bake.mjs as one Lottie file.

onerror = (what, file, line) => fetch('error', { method: 'POST', body: `${location.pathname}: ${what} (line ${line} of ${file})` });

const FRAME = 1000 / 60, DEG = 180 / Math.PI;
const round = (v, digits = 2) => +v.toFixed(digits);

// ---- time ----

const timing = a => a.effect.getComputedTiming();

// How long an endless animation takes to repeat itself, in ms (there and back if it alternates). 0 if it ends.
function cycle(a) {
  const t = timing(a);
  return t.iterations < Infinity ? 0 : t.duration * (t.direction.startsWith('alternate') ? 2 : 1);
}

// Length of the wait loop in frames, 2 to 6 s: where the endless animations need the least stretching to fit
// a whole number of times. A second longer has to save half a percent of stretch.
function loopLength(cycles) {
  const cost = n => n / 12000 + Math.max(0, ...cycles.map(c => {
    const times = n * FRAME / c;
    return Math.abs(Math.log(times / Math.max(1, Math.round(times))));
  }));
  let best = 120;
  for (let n = 121; n <= 360; n++) if (cost(n) < cost(best)) best = n;
  return best;
}

// The animation's own clock: [ms at frame 0, ms per frame]. In wait the endless ones are stretched to fit the
// loop and are past their delay; the ones that end are over.
function clock(a, state) {
  const c = cycle(a), t = timing(a);
  if (state !== 'wait') return [0, FRAME];
  if (!c) return [t.endTime, 0];
  return [c * Math.max(0, Math.ceil(t.delay / c)), c * Math.max(1, Math.round(LOOP * FRAME / c)) / LOOP];
}

function seek(anims, state, frame) {
  for (const a of anims) {
    const [start, step] = clock(a, state);
    a.pause();
    a.currentTime = start + step * frame + 1e-6;
  }
}

// Shows a state, from the first moment of wait, and gives back everything that moves now.
function play(state) {
  if (state !== 'wait') seek(play('wait'), 'wait', 0);
  show(state);
  return svg.getAnimations({ subtree: true });
}

// The frames to look at: all of them, and both sides of each point where an animation starts, repeats or ends,
// because values can jump there.
function frames(anims, state) {
  const all = new Set();
  for (let f = 0; f <= LENGTH[state]; f++) all.add(f);
  for (const a of anims) {
    const [start, step] = clock(a, state), { delay, duration, iterations } = timing(a);
    for (let i = 0; i <= iterations; i++) {
      const f = Math.ceil((delay + i * duration - start) / step * 100 - 1e-6) / 100;
      if (!(f <= LENGTH[state])) break;
      if (f > 0) all.add(f).add(round(f - 0.01));
    }
  }
  return [...all].sort((a, b) => a - b);
}

// ---- what a part looks like at one moment ----

function rgb(paint) {
  if (paint === 'none') return null;
  if (!/^rgb\(/.test(paint)) throw Error('this converter knows plain colours only, not ' + paint);
  return paint.match(/\d+/g).map(Number);
}

// Splits a matrix into the turn, skew and scales that Lottie puts together again in that order. near is the turn one
// sample earlier: it lets a dial go round more than once and keeps a flip a flip instead of half a turn.
function split({ a, b, c, d }, near) {
  const close = r => r + 360 * Math.round((near - r) / 360);
  let turn = close(DEG * (Math.hypot(a, b) > 1e-6 ? Math.atan2(b, a) : Math.atan2(-c, d)));
  const half = close(turn + 180);
  if (a * d - b * c <= 0 && Math.abs(half - near) < Math.abs(turn - near)) turn = half;
  const cos = Math.cos(turn / DEG), sin = Math.sin(turn / DEG), sy = cos * d - sin * c;
  const skew = Math.abs(sy) > 1e-4 ? -DEG * Math.atan((cos * c + sin * d) / sy) : 0;
  return { turn: [turn], skew: [skew], scale: [100 * (cos * a + sin * b), 100 * sy] };
}

function look(e, before) {
  const s = STYLES.get(e);
  const single = ['translate', 'rotate', 'scale'].filter(p => s[p] !== 'none').map(p => `${p}(${s[p].replaceAll(' ', ',')}) `);
  const m = new DOMMatrix(single.join('') + s.transform.replace('none', ''));
  const box = s.transformBox === 'view-box' ? { x: 0, y: 0 } : e.getBBox();
  const [x, y] = s.transformOrigin.split(' ').map(parseFloat);
  return {
    m, pivot: [box.x + x, box.y + y], ...split(m, before ? before.turn[0] : 0),
    opacity: [100 * s.opacity], fill: rgb(s.fill), fillOpacity: [100 * s.fillOpacity],
    stroke: rgb(s.stroke), strokeOpacity: [100 * s.strokeOpacity], width: [parseFloat(s.strokeWidth)],
    dash: [parseFloat(s.strokeDashoffset)], d: outline(e, s),
  };
}

// ---- outlines ----

// The outline as path text; null where Lottie has the shape itself.
function outline(e, s) {
  const n = name => e[name].baseVal.value;
  if (e.tagName === 'path') return s.d.slice(6, -2);
  if (e.tagName === 'polygon') return 'M' + [...e.points].map(p => `${p.x} ${p.y}`).join('L') + 'Z';
  if (e.tagName === 'circle' && s.strokeDasharray !== 'none') {        // dashes start at 3 o'clock, Lottie's own circle at 12
    const x = n('cx'), y = n('cy'), r = n('r');
    return `M${x + r} ${y}A${r} ${r} 0 0 1 ${x - r} ${y}A${r} ${r} 0 0 1 ${x + r} ${y}Z`;
  }
  return null;
}

// Path text (absolute commands only, as Edge gives it) -> its separate lines, each a flat list of
// corners: x, y, handle in (x, y), handle out (x, y).
function lines(d) {
  const all = [];
  let line, x, y, cx, cy, last;                                        // cx, cy: the last control point, for S and T
  const curve = (x1, y1, x2, y2, nx, ny) => {
    line[line.length - 2] = x1 - x;
    line[line.length - 1] = y1 - y;
    line.push(nx, ny, x2 - nx, y2 - ny, 0, 0);
    [x, y, cx, cy] = [nx, ny, x2, y2];
  };
  const quad = (x1, y1, nx, ny) => {
    curve(x + (x1 - x) * 2 / 3, y + (y1 - y) * 2 / 3, nx + (x1 - nx) * 2 / 3, ny + (y1 - ny) * 2 / 3, nx, ny);
    [cx, cy] = [x1, y1];
  };
  const arc = (rx, ry, tilt, large, sweep, nx, ny) => {
    const cos = Math.cos(tilt / DEG), sin = Math.sin(tilt / DEG);
    let u = (cos * (nx - x) + sin * (ny - y)) / 2 / rx, v = (cos * (ny - y) - sin * (nx - x)) / 2 / ry;  // half the chord on a circle of radius 1
    const grow = Math.max(1, Math.hypot(u, v));
    [rx, ry, u, v] = [rx * grow, ry * grow, u / grow, v / grow];
    const away = Math.sqrt(Math.max(0, 1 / (u * u + v * v) - 1)) * (large === sweep ? 1 : -1), mu = v * away, mv = -u * away;  // the centre, from the chord's middle
    const from = Math.atan2(-v - mv, -u - mu);
    let by = Math.atan2(v - mv, u - mu) - from;
    if (sweep && by < 0) by += 2 * Math.PI;
    if (!sweep && by > 0) by -= 2 * Math.PI;
    const midX = (x + nx) / 2, midY = (y + ny) / 2, count = Math.ceil(Math.abs(by) / 1.571), k = 4 / 3 * Math.tan(by / count / 4);
    const put = (p, q) => [midX + cos * (p + mu) * rx - sin * (q + mv) * ry, midY + sin * (p + mu) * rx + cos * (q + mv) * ry];
    for (let i = 0; i < count; i++) {
      const a = from + by * i / count, b = from + by * (i + 1) / count;
      curve(...put(Math.cos(a) - k * Math.sin(a), Math.sin(a) + k * Math.cos(a)),
        ...put(Math.cos(b) + k * Math.sin(b), Math.sin(b) - k * Math.cos(b)), ...put(Math.cos(b), Math.sin(b)));
    }
  };
  for (const [, c, rest] of d.matchAll(/([A-Z])([^A-Z]*)/g)) {
    const n = rest.trim().split(/[\s,]+/).map(Number);
    if (c === 'S' && !/[CS]/.test(last) || c === 'T' && !/[QT]/.test(last)) [cx, cy] = [x, y];
    if (c === 'M') all.push(line = [[x, y] = n, 0, 0, 0, 0].flat());
    else if (c === 'L') curve(x, y, ...n, ...n);
    else if (c === 'H') curve(x, y, n[0], y, n[0], y);
    else if (c === 'V') curve(x, y, x, n[0], x, n[0]);
    else if (c === 'C') curve(...n);
    else if (c === 'S') curve(2 * x - cx, 2 * y - cy, ...n);
    else if (c === 'Q') quad(...n);
    else if (c === 'T') quad(2 * x - cx, 2 * y - cy, ...n);
    else if (c === 'A') arc(...n);
    else if (c === 'Z') {
      line.closed = true;
      if (line.length > 12 && Math.hypot(line[0] - x, line[1] - y) < 1e-3) line.splice(2, 2, ...line.splice(-6).slice(2, 4));  // ends where it began: one corner
      [x, y] = line;
    } else throw Error('path command ' + c);
    last = c;
  }
  return all.filter(l => l.length > 6);
}

function bezier(line, closed) {
  const pairs = at => line.flatMap((_, i) => i % 6 === at ? [[round(line[i]), round(line[i + 1])]] : []);
  return [{ c: !!closed, v: pairs(0), i: pairs(2), o: pairs(4) }];
}

// ---- Lottie properties ----

// The samples to keep so that straight lines between them stay within tol of all the others.
function thin(t, v, tol) {
  const fits = (i, j) => {
    for (let k = i + 1; k < j; k++) {
      const part = (t[k] - t[i]) / (t[j] - t[i]);
      if (v[k].some((x, n) => Math.abs(v[i][n] + part * (v[j][n] - v[i][n]) - x) > tol)) return false;
    }
    return true;
  };
  const keep = [0];
  for (let i = 0; i < t.length - 1; keep.push(i)) {
    let j = t.length - 1;
    while (!fits(i, j)) j--;
    i = j;
  }
  return keep;
}

const still = v => ({ a: 0, k: v.length > 1 ? v.map(n => round(n)) : round(v[0]) });

// One property over the whole file. get: its numbers in a sample; tol: how far off is still fine; out: numbers -> Lottie
// value; ready: keys for a state, if they are known without looking at the samples.
function track(e, get, tol, out = v => v.map(n => round(n)), ready = () => null) {
  let keys = [];
  const same = (a, b) => JSON.stringify(a.s) === JSON.stringify(b.s);
  for (const state of STATES) {
    const v = SAMPLES.get(e)[state].map(get), moves = v.some(x => String(x) !== String(v[0]));
    const part = moves && ready(state) || thin(TIMES[state], v, tol).map(i => ({ t: round(START[state] + TIMES[state][i]), s: out(v[i]) }));
    while (part.length > 1 && same(part.at(-1), part.at(-2))) part.pop();
    part.at(-1).h = 1;                                                 // nothing slides from one state into the next
    if (keys.length && part.length === 1 && same(keys.at(-1), part[0])) continue;
    if (keys.length === 1 && same(keys[0], part[0])) keys = [];
    keys.push(...part);
  }
  return keys.length > 1 ? { a: 1, k: keys } : { a: 0, k: keys[0].s.length > 1 ? keys[0].s : keys[0].s[0] };
}

const lottieColour = c => [...c.map(v => round(v / 255, 3)), 1];
const EASE = { linear: null, ease: [0.25, 0.1, 0.25, 1], 'ease-in': [0.42, 0, 1, 1], 'ease-out': [0, 0, 0.58, 1], 'ease-in-out': [0.42, 0, 0.58, 1] };

// A colour that changes gets the keyframes and easing of the CSS itself. That way the file holds the drawing's own
// colours and no blends of them, and swapping an exact colour later also works in the middle of a flash.
// Where the CSS does not fit into the segment as it is, the samples are used.
function colour(e, prop) {
  return track(e, x => x[prop], 1, lottieColour, state => {
    const paint = k => k[prop] ?? k.color;
    const a = ANIMS[state].findLast(a => a.effect.target.contains(e) && KEYFRAMES.get(a).some(paint));
    if (!a) return null;
    const t = timing(a), [start, step] = clock(a, state), named = KEYFRAMES.get(a).filter(paint), keys = [];
    if (t.direction !== 'normal' || state === 'wait' && t.delay) return null;
    for (let i = 0; i < t.iterations; i++) {
      for (const k of named) {
        const f = (t.delay + (i + k.computedOffset) * t.duration - start) / step;
        if (f > LENGTH[state] + 0.01) return state === 'wait' ? keys : null;
        const key = { t: round(START[state] + f), s: lottieColour(rgb(paint(k))) };
        const ease = t.easing === 'linear' ? k.easing : t.easing, curve = ease in EASE ? EASE[ease] : ease.match(/cubic-bezier\((.*)\)/)?.[1].split(',').map(Number);
        if (curve) Object.assign(key, { o: { x: curve[0], y: curve[1] }, i: { x: curve[2], y: curve[3] } });
        if (curve === undefined) key.h = 1;                            // a step
        // Two keys at one time: the same colour is one key too many. A different one is a jump, 0.01 frame wide.
        if (keys.at(-1)?.t === key.t) { if (String(keys.at(-1).s) === String(key.s)) keys.pop(); else keys.at(-1).t = round(key.t - 0.01); }
        if (!keys.length && f > 0) keys.push({ ...key, t: START[state], h: 1 });
        keys.push(key);
      }
    }
    return keys;
  });
}

// ---- the drawing as Lottie groups ----

function transform(e) {
  const all = STATES.flatMap(s => SAMPLES.get(e)[s]);
  const shifts = all.every(x => !x.turn[0] && !x.skew[0] && x.scale.every(v => v === 100));   // or stands still
  const [ax, ay] = shifts ? [0, 0] : all[0].pivot;
  const tr = {
    a: still([ax, ay]),
    p: track(e, ({ m, pivot: [x, y] }) => [x + m.e + m.a * (ax - x) + m.c * (ay - y), y + m.f + m.b * (ax - x) + m.d * (ay - y)], 0.15),
    s: track(e, x => x.scale, 0.2), r: track(e, x => x.turn, 0.2), sk: track(e, x => x.skew, 0.2), o: track(e, x => x.opacity, 0.5),
  };
  const plain = { a: '0,0', p: '0,0', s: '100,100', r: '0', sk: '0', o: '100' };
  const used = Object.entries(tr).filter(([k, v]) => String(v.k) !== plain[k]);
  return used.length ? [{ ty: 'tr', ...Object.fromEntries(used) }] : [];
}

function shape(e) {
  const s = STYLES.get(e), { d, fill, stroke } = SAMPLES.get(e).wait[0], n = name => e[name].baseVal.value;
  const items = [];
  if (d !== null) items.push(...lines(d).map((l, i) => ({ ty: 'sh', ks: track(e, x => lines(x.d)[i], 0.15, v => bezier(v, l.closed)) })));
  else if (e.tagName === 'circle') items.push({ ty: 'el', p: still([n('cx'), n('cy')]), s: still([2 * n('r'), 2 * n('r')]) });
  else if (e.tagName === 'ellipse') items.push({ ty: 'el', p: still([n('cx'), n('cy')]), s: still([2 * n('rx'), 2 * n('ry')]) });
  else if (e.tagName === 'rect') items.push({ ty: 'rc', p: still([n('x') + n('width') / 2, n('y') + n('height') / 2]), s: still([n('width'), n('height')]), r: still([n('rx')]) });
  else throw Error(`<${e.tagName}> is not supported yet`);
  if (s.fillRule === 'evenodd' && items.length > 1) items.push({ ty: 'mm', mm: 5 });     // this Skottie has no even-odd fill, but it can cut one shape out of another
  if (stroke) {
    const scale = e.hasAttribute('pathLength') ? e.getTotalLength() / e.getAttribute('pathLength') : 1;
    const dash = s.strokeDasharray === 'none' ? [] : s.strokeDasharray.split(',').map(v => parseFloat(v) * scale);
    if (dash.length % 2) dash.push(...dash);
    items.push({
      ty: 'st', c: colour(e, 'stroke'), o: track(e, x => x.strokeOpacity, 0.5), w: track(e, x => x.width, 0.05),
      lc: { butt: 1, round: 2, square: 3 }[s.strokeLinecap], lj: { miter: 1, round: 2, bevel: 3 }[s.strokeLinejoin], ml: +s.strokeMiterlimit,
      ...dash.length && { d: [...dash.map((v, i) => ({ n: 'dg'[i % 2], v: still([v]) })), { n: 'o', v: track(e, x => [x.dash[0] * scale], 0.15) }] },
    });
  }
  if (fill && !/^(M[^A-Z]+([LHV][^A-Z]+)?)+$/.test(d)) items.push({ ty: 'fl', c: colour(e, 'fill'), o: track(e, x => x.fillOpacity, 0.5) });  // single straight lines have nothing to fill
  return items;
}

// An element and all that is in it, topmost first as Lottie wants it.
function groups(e) {
  if (!SAMPLES.has(e) || STATES.every(s => SAMPLES.get(e)[s].every(x => x.opacity[0] === 0))) return [];
  const isGroup = e.tagName === 'g', items = isGroup ? [...e.children].reverse().flatMap(groups) : shape(e), tr = transform(e);
  if (!items.length || isGroup && !tr.length) return items;
  return [{ ty: 'gr', nm: e.getAttribute('class') ?? undefined, it: [...items, ...tr] }];
}

// ---- go ----

// <use> becomes a plain group around a copy of what it points to.
for (let use; use = svg.querySelector('use');) {
  const { transformBox, transformOrigin } = getComputedStyle(use);
  const [outer, inner] = [0, 1].map(() => document.createElementNS(svg.namespaceURI, 'g'));
  for (const { name, value } of use.attributes) outer.setAttribute(name, value);
  Object.assign(outer.style, { transformBox, transformOrigin });
  inner.setAttribute('transform', `translate(${use.x.baseVal.value} ${use.y.baseVal.value})`);
  inner.append(svg.querySelector(use.getAttribute('href')).cloneNode(true));
  outer.append(inner);
  use.replaceWith(outer);
}

const LOOP = loopLength(play('wait').map(cycle).filter(Boolean));
// One spare frame after each state, so that an app that stops exactly at the end still shows that state.
const LENGTH = { wait: LOOP, open: 60, fail: 60 }, START = { wait: 0, open: LOOP + 1, fail: LOOP + 62 }, END = LOOP + 123;
const parts = [...svg.querySelectorAll('*')].filter(e => e.getBBox && !e.closest('defs'));   // what stands in <defs> only shows through a <use>
const STYLES = new Map(parts.map(e => [e, getComputedStyle(e)]));
const SAMPLES = new Map(parts.map(e => [e, { wait: [], open: [], fail: [] }])), TIMES = {}, ANIMS = {}, KEYFRAMES = new Map();
for (const state of STATES) {
  ANIMS[state] = play(state);
  TIMES[state] = frames(ANIMS[state], state);
  for (const a of ANIMS[state]) KEYFRAMES.set(a, a.effect.getKeyframes());   // now, because a keyframe that CSS leaves out is the look of this state
  for (const f of TIMES[state]) {
    seek(ANIMS[state], state, f);
    for (const e of parts) { const seen = SAMPLES.get(e)[state]; seen.push(look(e, seen.at(-1))); }
  }
}

const { width, height } = svg.viewBox.baseVal, [back, ...art] = [...svg.children].filter(e => SAMPLES.has(e)), box = back.getBBox();
if (box.x || box.y || box.width !== width || box.height !== height) throw Error('the first shape must be the full-size background');
const layer = (nm, elements) => ({ ty: 4, nm, ip: 0, op: END, st: 0, ks: {}, shapes: elements.reverse().flatMap(groups) });
fetch(location.pathname, { method: 'POST', body: JSON.stringify({
  v: '5.7.0', fr: 60, ip: 0, op: END, w: width, h: height,
  markers: STATES.map(s => ({ tm: START[s], cm: s, dr: LENGTH[s] })), layers: [layer('art', art), layer('background', [back])],
}) });
