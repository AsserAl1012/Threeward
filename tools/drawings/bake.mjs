// Turns the scenes into the Lottie files that the apps play. See README.md.
//   node tools/drawings/bake.mjs             all of them
//   node tools/drawings/bake.mjs cat dog     only these
import fs from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import { spawn } from 'node:child_process';

const EDGE = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
const HERE = import.meta.dirname, OUT = HERE + '/../../src/PassVault.Core/Resources/drawings/';
const names = process.argv.length > 2 ? process.argv.slice(2) : fs.readdirSync(HERE + '/scenes').map(file => file.replace('.html', ''));
const profile = fs.mkdtempSync(os.tmpdir() + '/bake-'), waiting = new Set(names);

// Edge starts itself anew, and its output gets lost. So the pages come from here, and each sends its film back here.
const server = http.createServer(async (request, response) => {
  const name = request.url.slice(1);
  if (request.method === 'POST') {
    const film = Buffer.concat(await request.toArray());
    if (name === 'error') throw Error(film);
    fs.writeFileSync(OUT + name + '.json', film);
    console.log(name, film.length, 'bytes');
    response.end();
    if (waiting.delete(name) && !waiting.size) server.close();
  } else if (name.endsWith('.js')) response.end(fs.readFileSync(`${HERE}/${name}`));
  else {
    response.setHeader('content-type', 'text/html');
    response.end(name ? fs.readFileSync(`${HERE}/scenes/${name}.html`) + '<script src="page.js"></script>' : names.map(n => `<iframe src="${n}"></iframe>`).join(''));
  }
}).listen(0, '127.0.0.1', () => spawn(EDGE, ['--headless=new', '--disable-gpu', '--no-first-run', '--disable-sync', '--virtual-time-budget=4000', '--dump-dom',
  '--user-data-dir=' + profile, `http://127.0.0.1:${server.address().port}/`], { stdio: 'ignore', env: { ...process.env, TEMP: profile, TMP: profile } }));
server.on('close', () => fs.rmSync(profile, { recursive: true, maxRetries: 20, retryDelay: 100 }));       // Edge holds on to it a moment longer
setTimeout(() => { throw Error('Nothing came back from Edge within two minutes: ' + [...waiting]); }, 120_000).unref();
