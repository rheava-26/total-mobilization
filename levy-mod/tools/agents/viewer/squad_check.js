// Playwright check of the replay viewer's squad view: the other agents of a run are drawn, with their names, in the followed agent's view.
//   node squad_check.js REPLAY_DIR [SCREENSHOT.png] [TICK]
// REPLAY_DIR is the output of runview.py (view.html + data/ + maps/). The page is served from memory with page.route (no http server); the
// replay folder is only read. Env: PW_DIR (the playwright package, default /opt/node-tools/node_modules/playwright), CHROME (browser binary).
const { chromium } = require(process.env.PW_DIR || '/opt/node-tools/node_modules/playwright');
const fs = require('fs'), path = require('path');
const dir = path.resolve(process.argv[2] || '.'), shot = process.argv[3] || 'squad.png', tick = +(process.argv[4] || 600);
const TYPES = { '.html': 'text/html', '.js': 'text/javascript', '.png': 'image/png', '.json': 'application/json' };
let fails = 0;
const check = (name, ok, detail) => { if (!ok) fails++; console.log((ok ? 'PASS ' : 'FAIL ') + name + (detail ? ': ' + detail : '')); };

(async () => {
  const browser = await chromium.launch({ executablePath: process.env.CHROME || '/usr/bin/google-chrome', args: ['--no-sandbox'] });
  const page = await browser.newPage({ viewport: { width: 1280, height: 800 } });
  const errors = [];
  page.on('pageerror', e => errors.push('pageerror: ' + e.message));
  page.on('console', m => { if (m.type() === 'error') errors.push('console: ' + m.text()); });
  await page.route('http://replay.test/**', route => {
    const u = new URL(route.request().url()); let p = decodeURIComponent(u.pathname); if (p === '/') p = '/view.html';
    const f = path.join(dir, p);
    if (!f.startsWith(dir) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { route.fulfill({ status: 404, body: '' }); return; }
    route.fulfill({ status: 200, contentType: TYPES[path.extname(f)] || 'application/octet-stream', body: fs.readFileSync(f) });
  });
  await page.goto('http://replay.test/view.html');
  await page.waitForFunction(() => window.LVDBG && document.getElementById('msg').style.display === 'none', null, { timeout: 90000 });
  const meta = await page.evaluate(() => ({ agents: window.LVDBG.agents(), followed: window.LVDBG.view().agent }));
  await page.evaluate(t => window.LVDBG.seek(t, true), tick);
  await page.waitForTimeout(1200);
  const v = await page.evaluate(() => window.LVDBG.view());
  const mates = await page.evaluate(() => window.LVDBG.mates());
  const others = meta.agents.length - 1;
  console.log('agents in the run: ' + meta.agents.join(', ') + '; following ' + meta.followed + '; canvas ' + v.CW + 'x' + v.CHh + ', zoom ' + v.zoom);
  console.log('default zoom, tick ' + tick + ': ' + mates.map(m => `${m.name}${m.edge ? ' (edge marker, ' + m.dist + ' tiles away)' : ''}`).join('; '));
  check('every other agent shows with its name (in view, or as a pointer at the border with the distance)', mates.length === others && others >= 2 && meta.agents.slice(1).every(n => mates.some(m => m.name === n)), `${mates.length} of ${others}`);
  // zoomed out so the whole squad is in view: names in place, near the base, none on top of another
  await page.evaluate(t => { window.LVDBG.zoom(7); window.LVDBG.seek(t, true); }, tick);
  await page.waitForTimeout(1200);
  const v2 = await page.evaluate(() => window.LVDBG.view());
  const m2 = await page.evaluate(() => window.LVDBG.mates());
  console.log('zoom ' + v2.zoom + ', tick ' + tick + ': ' + m2.map(m => `${m.name} (tile ${m.x.toFixed(0)},${m.y.toFixed(0)} at px ${m.sx.toFixed(0)},${m.sy.toFixed(0)}${m.edge ? ' EDGE' : ''})`).join('; '));
  check('with the squad in view, all four other names are labelled in place', m2.length === others && m2.every(m => !m.edge && m.sx >= 0 && m.sx <= v2.CW && m.sy >= 0 && m.sy <= v2.CHh), m2.map(m => m.name + (m.edge ? ' edge' : '')).join(', '));
  const over = m2.filter((m, i) => m2.some((q, j) => j !== i && Math.abs(q.sx - m.sx) < 70 && Math.abs(q.sy - m.sy) < 12));
  check('labels of agents standing together do not sit on each other', over.length === 0, over.map(m => m.name).join(', '));
  check('the followed agent and the four others make five names in the view at tick ' + tick, !!v2.self && v2.self.name === meta.agents[0] && new Set([v2.self.name, ...m2.map(m => m.name)]).size === meta.agents.length, [v2.self && v2.self.name, ...m2.map(m => m.name)].join(', '));
  await page.screenshot({ path: shot });
  // follow another agent: the first one is then a squadmate
  await page.selectOption('#agsel select', { index: 1 });
  await page.waitForTimeout(800);
  const mates2 = await page.evaluate(() => window.LVDBG.mates());
  check('switching the followed agent draws the first agent as a squadmate', mates2.some(m => m.name === meta.agents[0]) && mates2.length === others, mates2.map(m => m.name).join(', '));
  await page.selectOption('#agsel select', { index: 0 });
  await page.evaluate(t => window.LVDBG.seek(t, true), tick);
  await page.waitForTimeout(800);
  // a later moment, playing, to catch drawing errors while the squad moves
  await page.evaluate(() => { window.LVDBG.seek(3600, true); window.LVDBG.play(); });
  await page.waitForTimeout(2500);
  check('no page errors or console errors', errors.length === 0, errors.slice(0, 3).join(' | '));
  await browser.close();
  console.log(fails ? 'FAILED ' + fails : 'ALL PASSED');
  process.exit(fails ? 1 : 0);
})().catch(e => { console.log('FAIL script error: ' + e.message); process.exit(2); });
