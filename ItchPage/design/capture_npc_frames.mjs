// Renders page.html once per wave frame (NPC pictures swapped to assets/npc/<Species>/wave_XX.png)
// and saves the gameplay and friends sections of each frame. Run: node capture_npc_frames.mjs
import { spawn } from 'node:child_process';
import { mkdirSync, writeFileSync, rmSync, existsSync } from 'node:fs';
import { fileURLToPath, pathToFileURL } from 'node:url';
import path from 'node:path';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const FRAMES = 8;   // the game plays wave_00..07 at 8 fps (BreadAdventure.Speech.cs PortraitFps)
// section name -> [top, height] in page px (heights as in page.html)
const CLIPS = { '03_gameplay': [1020, 500], '05_friends': [1880, 370] };
const OUT = path.join(HERE, 'frames');
const PROFILE = path.join(HERE, '.chrome_prof');
rmSync(OUT, { recursive: true, force: true });
for (const k of Object.keys(CLIPS)) mkdirSync(path.join(OUT, k), { recursive: true });

const BROWSER = ['C:/Program Files/Google/Chrome/Application/chrome.exe', 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe']
  .find(p => existsSync(p));
const chrome = spawn(BROWSER, [
  '--headless=new', '--remote-debugging-port=9334', '--hide-scrollbars', '--allow-file-access-from-files',
  '--user-data-dir=' + PROFILE, 'about:blank'], { stdio: 'ignore' });
const sleep = ms => new Promise(r => setTimeout(r, ms));
let targets;
for (let i = 0; i < 50 && !targets; i++) { try { targets = await (await fetch('http://127.0.0.1:9334/json')).json(); } catch { await sleep(200); } }
const ws = new WebSocket(targets.find(t => t.type === 'page').webSocketDebuggerUrl);
await new Promise(r => ws.onopen = r);
let id = 0; const pending = new Map();
ws.onmessage = e => { const m = JSON.parse(e.data); if (pending.has(m.id)) { pending.get(m.id)(m); pending.delete(m.id); } };
const send = (method, params = {}) => new Promise(r => { const i = ++id; pending.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });
const ev = async expr => (await send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true })).result?.result?.value;

await send('Emulation.setDeviceMetricsOverride', { width: 720, height: 2870, deviceScaleFactor: 2, mobile: false });
await send('Page.navigate', { url: pathToFileURL(path.join(HERE, 'page.html')).href });
for (let i = 0; i < 60; i++) { await sleep(200); if (await ev('document.readyState === "complete"')) break; }
await ev('document.fonts.ready.then(() => 1)');
// every NPC picture gets its own starting frame so they don't all wave in lockstep
await ev(`[...document.querySelectorAll('img[src*="assets/npc/"]')].forEach((img, n) => {
  img.dataset.species = img.getAttribute('src').match(/npc\\/(\\w+)\\.png/)[1];
  img.dataset.offset = (n * 3) % ${FRAMES};
}); 1`);
for (let f = 0; f < FRAMES; f++) {
  await ev(`Promise.all([...document.querySelectorAll('img[data-species]')].map(img => {
    img.src = 'assets/npc/' + img.dataset.species + '/wave_0' + ((${f} + +img.dataset.offset) % ${FRAMES}) + '.png';
    return img.decode();
  })).then(() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r))))`);
  for (const [name, [top, h]] of Object.entries(CLIPS)) {
    const shot = await send('Page.captureScreenshot', { format: 'png', clip: { x: 0, y: top, width: 720, height: h, scale: 1 }, captureBeyondViewport: true });
    writeFileSync(path.join(OUT, name, `f${f}.png`), Buffer.from(shot.result.data, 'base64'));
  }
}
console.log('captured', FRAMES, 'frames');
ws.close(); chrome.kill();
await sleep(500);
rmSync(PROFILE, { recursive: true, force: true });
process.exit(0);
