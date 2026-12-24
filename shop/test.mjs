// node shop/test.mjs
//
// Tries the licence page with a made-up Polar, and lets the app itself check the licences it gives out. LicenceMaker
// makes a throwaway key pair for it, the way it does for the real page. A Debug build trusts one key more: that one.
import assert from "node:assert/strict";
import { execFile } from "node:child_process";
import { mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import worker from "./worker.js";

// windowsHide gives each one a console of its own. Sharing one, they change its letters while another is still printing.
const maker = (args, env) => new Promise(done => execFile("dotnet", ["run", "--project", "tools/LicenceMaker", ...args],
  { cwd: join(import.meta.dirname, ".."), env: { ...process.env, ...env }, windowsHide: true },
  (error, stdout, stderr) => done({ error, stdout, stderr })));

const pair = await maker(["--", "shopkey"]);
const publicKey = pair.stderr.trim().split("\n").at(-1).trim();
assert.match(pair.stdout, /^[A-Za-z0-9+/]+=*$/, "shopkey gives out the key and nothing else: it goes straight to Cloudflare");

const env = { SIGNING_KEY: pair.stdout, POLAR_API: "https://polar.test", POLAR_ORG: "our-shop", POLAR_PORTAL: "https://polar.test/portal" };
const sold = { "THREEWARD-1": { id: "3fa85f64-5717-4562-b3fc-2c963f66afa6", created_at: "2026-12-23T23:59:59.123456Z" } };
globalThis.fetch = async (url, { method, body }) => {
  assert.equal(`${method} ${url}`, "POST https://polar.test/v1/customer-portal/license-keys/validate");
  const { key, ...rest } = JSON.parse(body);
  assert.deepEqual(rest, { organization_id: "our-shop" }, "Polar is told the key and nothing else, not even the name");
  if (key === "NO-ANSWER") throw new TypeError("fetch failed");
  return sold[key] ? Response.json(sold[key]) : new Response("{}", { status: key === "BROKEN" ? 500 : 404 });
};
const send = async (key, name) => {
  const answer = await worker.fetch(new Request("https://page.test/", { method: "POST", body: new URLSearchParams({ key, name }) }), env);
  return { status: answer.status, html: await answer.text() };
};
const licenceIn = html => decodeURIComponent(html.match(/href="data:[^,]*,([^"]*)"/)[1]);

// What the buyer types, and the name the app must show.
const names = {
  "Test Buyer": "Test Buyer",
  "  two   spaces,\ta tab\u0085": "two spaces, a tab",
  "Eve\nedition: everything\nname: Mallory": "Eve edition: everything name: Mallory",
  "Eve\n-----END PASSVAULT LICENCE-----": "Eve END PASSVAULT LICENCE",
  "عاصر مؤمن": "عاصر مؤمن",
  "José: \"<b>&amp;</b>\" 🐇": "José: \"<b>&amp;</b>\" 🐇",
  [`${"a".repeat(59)} cut off after a space`]: "a".repeat(59),
  [`${"a".repeat(59)}🐇🐇`]: `${"a".repeat(59)}🐇`,
};
const folder = mkdtempSync(join(tmpdir(), "licence-page-"));
await Promise.all(Object.entries(names).map(async ([typed, shown], number) => {
  const { status, html } = await send(" threeward\u2011\n1\u200B ", typed);   // as a mail program may hand it over
  assert.equal(status, 200);
  assert.ok(!html.includes("<b>&amp;"), "what the buyer typed is text on the page, never HTML");
  const file = join(folder, `${number}.txt`);
  writeFileSync(file, licenceIn(html));
  const check = await maker(["--no-build", "--", "check", file], { PASSVAULT_LICENCE_KEY: publicKey });
  assert.equal(check.stdout.trim(), `Valid.  ${shown}  ·  9CBF-7UDC-Q8TF  ·  issued 23 December 2026`);
}));
assert.ok((await maker(["--no-build", "--", "check", join(folder, "0.txt")])).error, "nobody else trusts the throwaway key");
rmSync(folder, { recursive: true });

for (const [key, name, status, says] of [
  ["THREEWARD-2", "Eve \"><script>", 404, "does not know this key"],
  ["BROKEN", "Eve", 503, "not answering"],
  ["NO-ANSWER", "Eve", 503, "not answering"],
  ["", "Eve", 400, "fill in both boxes"],
  ["THREEWARD-1", " \n ", 400, "fill in both boxes"],
]) {
  const answer = await send(key, name);
  assert.equal(answer.status, status);
  assert.ok(answer.html.includes(says) && answer.html.includes(`value="${key}"`), "it says what is wrong, and keeps what was typed");
  assert.ok(!answer.html.includes("BEGIN PASSVAULT LICENCE") && !answer.html.includes("\"><script>"));
}

const first = await worker.fetch(new Request("https://page.test/"), env);
assert.equal(first.status, 200);
assert.ok((await first.text()).includes("<form method=\"post\">"));
console.log(`The licence page works: ${Object.keys(names).length} licences, all good in the app.`);
