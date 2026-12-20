// player.mjs: a small remote control for a real browser, so you can play a web game step by step.
// Start it once in the background:  node player.mjs <url> [width] [height] [mobile]
// Then call it with curl, e.g.:      curl -s "http://127.0.0.1:9333/shot"
// The page's clock is FROZEN: time in the page only moves when you call /wait?ms=N.
// Every command is appended to actions.log (screenshots appear as their file names), for a replay afterwards.
import http from 'http';
import fs from 'fs';
import { createRequire } from 'module';
const require = createRequire(import.meta.url);
let pw; try { pw = require('playwright'); } catch (e) { pw = require('/opt/node22/lib/node_modules/playwright'); }
const url = process.argv[2];
const W = +(process.argv[3] || 1600), H = +(process.argv[4] || 900), mobile = process.argv[5] === 'mobile';
fs.mkdirSync('shots', { recursive: true }); fs.mkdirSync('downloads', { recursive: true });
const browser = await pw.chromium.launch();
const ctx = await browser.newContext({ viewport: { width: W, height: H }, hasTouch: mobile, isMobile: mobile, acceptDownloads: true, deviceScaleFactor: 1 });
const page = await ctx.newPage();
const log = [];
page.on('download', async d => { const f = 'downloads/' + d.suggestedFilename(); try { await d.saveAs(f); log.push('download saved: ' + f); } catch (e) { log.push('download failed: ' + e.message); } });
page.on('dialog', d => { log.push('dialog: ' + d.message()); d.accept(); });
page.on('popup', p => { log.push('a new tab opened: ' + p.url()); });
await page.clock.install();
await page.goto(url, { waitUntil: 'domcontentloaded' });
await page.clock.runFor(1500);
let n = 0;
const actions = fs.createWriteStream('actions.log', { flags: 'a' });
const q = (u, k, d) => { const v = u.searchParams.get(k); return v == null ? d : v; };
http.createServer(async (req, res) => {
  const u = new URL(req.url, 'http://x'); let out = 'ok';
  try {
    switch (u.pathname) {
      case '/shot': { const f = `shots/${String(++n).padStart(3, '0')}.jpg`; await page.screenshot({ path: f, type: 'jpeg', quality: 70, timeout: 60000 }); out = f; break; }
      case '/click': await page.mouse.click(+q(u, 'x'), +q(u, 'y'), { button: q(u, 'button', 'left') }); await page.clock.runFor(100); break;
      case '/tap': await page.touchscreen.tap(+q(u, 'x'), +q(u, 'y')); await page.clock.runFor(100); break;
      case '/drag': { await page.mouse.move(+q(u, 'x1'), +q(u, 'y1')); await page.mouse.down(); await page.mouse.move(+q(u, 'x2'), +q(u, 'y2'), { steps: 12 }); await page.mouse.up(); await page.clock.runFor(100); break; }
      case '/move': await page.mouse.move(+q(u, 'x'), +q(u, 'y')); await page.clock.runFor(100); break;
      case '/key': await page.keyboard.press(q(u, 'k')); await page.clock.runFor(100); break;
      case '/type': await page.keyboard.type(q(u, 'text', '')); await page.clock.runFor(100); break;
      case '/wheel': await page.mouse.wheel(0, +q(u, 'dy', 0)); await page.clock.runFor(100); break;
      case '/wait': { const ms = Math.max(0, Math.min(120000, +q(u, 'ms', 1000))); await page.clock.runFor(ms); out = 'advanced ' + ms + ' ms'; break; }
      case '/text': { out = await page.evaluate(() => document.body.innerText); const mx = +q(u, 'max', 0); if (mx > 0) out = out.slice(0, mx); break; }
      case '/log': out = log.splice(0).join('\n') || '(nothing new)'; break;
      default: out = 'endpoints: /shot  /click?x=&y=&button=left|right  /tap?x=&y=  /drag?x1=&y1=&x2=&y2=  /move?x=&y=  /key?k=Space  /type?text=  /wheel?dy=  /wait?ms=  /text  /log';
    }
  } catch (e) { out = 'error: ' + e.message; }
  if (u.pathname !== '/') actions.write(u.pathname === '/shot' ? `${out}\n` : `  ${u.pathname.slice(1)} ${decodeURIComponent(u.search.slice(1))}\n`);
  res.end(out + '\n');
}).listen(9333, () => console.log('ready on http://127.0.0.1:9333'));
