// The licence page. A buyer pastes the key that Polar, our shop, gave them, types the name they want to see in the
// app, and gets their Threeward licence. It runs on Cloudflare Workers. DEVELOPING.md, "The shop", says how to set it up.
//
// It keeps nothing: no database, no cookies, no log of who came. The key goes to Polar, to ask if it is real, and
// nowhere else. Its settings are in wrangler.toml. The one secret, SIGNING_KEY, is the shop's own private key.

export default {
  async fetch(request, env) {
    if (request.method !== "POST") return page(form(env));

    const sent = await request.formData();
    // Polar's keys are A to Z, 0 to 9 and "-". Mail and notes programs change the dashes, and add signs nobody can see.
    const key = String(sent.get("key") ?? "").toUpperCase().replace(/\p{Pd}|\u2212/gu, "-").replace(/[^A-Z0-9-]/g, "");
    // One line, single spaces, none at the ends, and no "-----" as in the licence's own first and last line.
    // That is how the app reads it back, and it checks what it reads.
    const name = [...String(sent.get("name") ?? "").replace(/([\s\p{Cc}]|-{5})+/gu, " ").trim()].slice(0, 60).join("").trim();
    if (!key || !name) return page(form(env, "Please fill in both boxes.", key, name), 400);

    // Polar's check for apps. It needs no password. It says 404 to a key that was never sold, or that was refunded -
    // and to a version of itself that it no longer has. So this asks for no version, and gets the newest.
    const answer = await fetch(`${env.POLAR_API}/v1/customer-portal/license-keys/validate`, {
      method: "POST",
      headers: { "content-type": "application/json" },
      body: JSON.stringify({ key, organization_id: env.POLAR_ORG }),
      signal: AbortSignal.timeout(10_000),
    }).catch(error => ({ status: String(error) }));
    if (answer.status === 404)
      return page(form(env, "Polar does not know this key. Is all of it there? After a refund, a key stops working.", key, name), 404);
    if (answer.status !== 200) {
      console.error("Polar's answer to a key:", answer.status);   // for `wrangler tail`: a wrong setting ends up here too
      return page(form(env, "Polar is not answering. It is not your fault. Please try again in a few minutes.", key, name), 503);
    }

    // The id comes from Polar's number for this key, and the date is the day it was sold. So a buyer who comes
    // back gets the same licence again, with whatever name they type.
    const sold = await answer.json();
    const hash = new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(sold.id)));
    const id = [...hash.slice(0, 12)].map(b => "23456789ABCDEFGHJKLMNPQRSTUVWXYZ"[b % 32]).join("").replace(/.{4}(?=.)/g, "$&-");
    const text = `name: ${name}\nid: ${id}\nissued: ${sold.created_at.slice(0, 10)}\nedition: owner`;

    const secret = Uint8Array.from(atob(env.SIGNING_KEY), c => c.charCodeAt(0));
    const signer = await crypto.subtle.importKey("pkcs8", secret, { name: "ECDSA", namedCurve: "P-256" }, false, ["sign"]);
    const signed = await crypto.subtle.sign({ name: "ECDSA", hash: "SHA-256" }, signer, new TextEncoder().encode(text));
    const signature = btoa(String.fromCharCode(...new Uint8Array(signed)));
    return page(done(name, `-----BEGIN PASSVAULT LICENCE-----\n${text}\nsig: ${signature}\n-----END PASSVAULT LICENCE-----\n`));
  },
};

const safe = text => text.replace(/[&<>"]/g, c => `&#${c.charCodeAt()};`);

const form = (env, problem, key = "", name = "") => `
  <h1>Get your Threeward licence</h1>
  <p>Thank you for buying Threeward. Paste the key that Polar, our shop, gave you, and type the name you want to see in the app.</p>
  ${problem ? `<p class="problem" role="alert">${problem}</p>` : ""}
  <form method="post">
    <label for="key">Your key from Polar</label>
    <input id="key" name="key" value="${safe(key)}" required autocomplete="off" spellcheck="false">
    <label for="name">The name to show in the app</label>
    <input id="name" name="name" value="${safe(name)}" required maxlength="60" autocomplete="name">
    <button>Get my licence</button>
  </form>
  <p>Can't find your key? <a href="${env.POLAR_PORTAL}">Open your purchases at Polar</a> with the email address you paid
    with. Your key is there, and so is your receipt.</p>
  <p>Lost your licence? Come back here with the same key and you get it again, any time.</p>
  <p class="small">This page keeps nothing. It asks Polar if your key is real, makes your licence, and forgets both.</p>`;

const done = (name, licence) => `
  <h1>Here is your licence, ${safe(name)}</h1>
  <label for="licence">Copy all of it, from the first line to the last</label>
  <textarea id="licence" readonly rows="10" spellcheck="false">${safe(licence)}</textarea>
  <button id="copy" type="button" hidden>Copy</button>
  <a class="file" download="threeward-licence.txt" href="data:text/plain;charset=utf-8,${encodeURIComponent(licence)}">Save it as a file</a>
  <h2>Now put it in Threeward</h2>
  <p>You need Threeward 1.3.0 or newer. Open your vault, press <b>Free version</b> at the top, paste your licence and press
    <b>Use this licence</b>. In a terminal, save it as a file and type <code>threeward licence add threeward-licence.txt</code>.</p>
  <p>It never expires, and the app checks it without the internet. If you lose it, come back here with the same key. Do the
    same if a newer version stops taking it. That can only happen if our signing key is stolen, and a fresh one is free.</p>`;

// The colours are the website's: assets/css/threeward.css.
const page = (body, status = 200) => {
  const nonce = crypto.randomUUID();
  return new Response(`<!DOCTYPE html>
<html lang="en-GB">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Your Threeward licence</title>
<style nonce="${nonce}">
  html { background: #0E0F12; color-scheme: dark; }
  body { max-width: 620px; margin: 0 auto; padding: 48px 24px; color: #E8EAED; font: 17px/1.6 "Segoe UI", system-ui, sans-serif; }
  h1 { font-size: 30px; line-height: 1.2; overflow-wrap: anywhere; }
  h2 { font-size: 20px; margin-top: 40px; }
  a { color: #D8A249; }
  .brand { display: flex; align-items: center; gap: 6px; margin-left: -8px; color: inherit; font-size: 19px; font-weight: 600; text-decoration: none; }
  form, textarea { margin: 8px 0 24px; }
  label { display: block; margin-top: 20px; }
  input, textarea { box-sizing: border-box; width: 100%; padding: 12px; color: inherit; background: #1C1F24; border: 1px solid #5B636E; border-radius: 3px; font: inherit; }
  textarea, code { font: 14px/1.5 Consolas, ui-monospace, monospace; }
  button { padding: 13px 22px; margin: 24px 16px 0 0; color: #0E0F12; background: #D8A249; border: 0; border-radius: 3px; font: inherit; font-weight: 600; cursor: pointer; }
  textarea + button { margin-top: 0; }
  :focus-visible { outline: 2px solid #D8A249; outline-offset: 3px; }
  .problem { padding: 12px 16px; border: 1px solid #EC6A60; border-radius: 3px; background: #261416; }
  .small { color: #9AA1AB; font-size: 15px; }
</style>
</head>
<body>
<a class="brand" href="https://asseral1012.github.io/Threeward/"><svg viewBox="0 0 64 64" width="32" height="32" aria-hidden="true"><mask id="k"><rect x="19" y="10" width="26" height="44" rx="7" fill="#fff"/><circle cx="32" cy="25" r="5.9"/><path d="M30.1 29.6 27.5 46.5h9l-2.6-16.9z"/></mask><rect x="19" y="10" width="26" height="44" rx="7" fill="#D8A249" mask="url(#k)"/></svg>Threeward</a>
<main>${body}</main>
<script nonce="${nonce}">
  const copy = document.getElementById("copy"), licence = document.getElementById("licence");
  if (copy) copy.hidden = false, copy.onclick = async () => {
    licence.select();
    await navigator.clipboard.writeText(licence.value);
    copy.textContent = "Copied";
  };
</script>
</body>
</html>`, {
    status,
    headers: {
      "content-type": "text/html; charset=utf-8",
      "content-security-policy": `default-src 'none'; style-src 'nonce-${nonce}'; script-src 'nonce-${nonce}'; form-action 'self'; base-uri 'none'; frame-ancestors 'none'`,
      "cache-control": "no-store",
      "referrer-policy": "no-referrer",
      "x-content-type-options": "nosniff",
    },
  });
};
