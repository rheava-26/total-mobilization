// Playwright smoke test of the three staged replay pages. Serves each page from its directory through page.route (no http server).
//   NODE_PATH=$(npm root -g) node smoke_pages.js EVE_DIR LAB_DIR OTHER_DIR
// For every page: zero page errors, the list renders, one fight opens from EACH section (agent runs: the run card and its own page), in both colour
// themes and at phone width. On the Eve page a lab route must show the "moved" note. Exit code 1 on any failure.
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');

const TYPES = { '.html': 'text/html; charset=utf-8', '.json': 'application/json', '.png': 'image/png', '.js': 'text/javascript', '.css': 'text/css' };
const HOST = 'https://replay.test';
let fails = 0;
const chk = (ok, what) => { console.log((ok ? 'PASS ' : 'FAIL ') + what); if (!ok) fails++; };

async function serve(ctx, dir) {
  await ctx.route(HOST + '/**', route => {
    const u = new URL(route.request().url());
    let p = decodeURIComponent(u.pathname); if (p === '/') p = '/index.html';
    const f = path.join(dir, p);
    if (!f.startsWith(dir) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) return route.fulfill({ status: 404, body: 'not found' });
    route.fulfill({ status: 200, contentType: TYPES[path.extname(f)] || 'application/octet-stream', body: fs.readFileSync(f) });
  });
}

async function openAndWait(page, id, label) {
  await page.evaluate(h => { location.hash = h; }, id);
  await page.waitForSelector('#fightHead .ht', { timeout: 30000 });
  await page.waitForFunction(() => !document.getElementById('msg').classList.contains('show'), null, { timeout: 30000 });
  const head = await page.textContent('#fightHead .ht');
  chk(!!head && head.length > 0, label + ' opened (' + head.slice(0, 50).replace(/\s+/g, ' ') + ')');
}

async function run(browser, name, dir, opts) {
  const man = JSON.parse(fs.readFileSync(path.join(dir, 'data', 'manifest.json'), 'utf8'));
  for (const [theme, vw, vh] of [['dark', 1280, 800], ['light', 390, 800]]) {
    const ctx = await browser.newContext({ viewport: { width: vw, height: vh }, colorScheme: theme });
    await serve(ctx, dir);
    const page = await ctx.newPage();
    const errs = [];
    page.on('pageerror', e => errs.push('pageerror: ' + e.message));
    page.on('console', m => { if (m.type() === 'error') errs.push('console: ' + m.text()); });
    page.on('requestfailed', r => errs.push('requestfailed: ' + r.url()));
    const tag = name + ' ' + theme + ' ' + vw + 'px';
    await page.goto(HOST + '/index.html');
    await page.waitForSelector('#groups .grp, #groups .card', { timeout: 20000 });
    chk((await page.textContent('h1')).length > 0, tag + ': title ' + (await page.title()));
    chk((await page.$$('#pages a')).length === 2, tag + ': links to the two other pages');
    const noOverflow = await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1);
    chk(noOverflow, tag + ': no horizontal scroll');
    const hasBg = await page.evaluate(() => getComputedStyle(document.body).backgroundColor);
    chk(!!hasBg, tag + ': body background ' + hasBg);
    // one fight from each section that has fights
    const bySec = {};
    for (const s of man.sets) if (s.fights.length && !(s.section in bySec)) bySec[s.section] = s.fights.find(f => !f.broken) || s.fights[0];
    if (theme === 'dark') {
      for (const [sec, f] of Object.entries(bySec)) await openAndWait(page, f.id, tag + ' section ' + sec + ' fight ' + f.id);
    } else {
      const sec = Object.keys(bySec)[0];
      if (sec) await openAndWait(page, bySec[sec].id, tag + ' section ' + sec);
    }
    if ((man.links || []).length) {
      for (const l of man.links) {
        await page.evaluate(h => { location.hash = h; }, l.id);
        await page.waitForSelector('#agentCard a.go', { timeout: 10000 });
        chk((await page.getAttribute('#agentCard a.go', 'href')) === l.href, tag + ': agent card ' + l.id);
      }
      if (theme === 'dark') {
        const ap = await ctx.newPage();
        const aerrs = [];
        ap.on('pageerror', e => aerrs.push(e.message));
        await ap.goto(HOST + '/' + man.links[0].href);
        await ap.waitForSelector('canvas', { timeout: 10000 });
        await ap.waitForTimeout(800);
        chk(aerrs.length === 0, tag + ': agent view page has no errors ' + aerrs.slice(0, 2).join('|'));
        await ap.close();
      }
    }
    if (opts.movedHash && theme === 'dark') {
      await page.evaluate(h => { location.hash = h; }, opts.movedHash);
      await page.waitForSelector('#movedNote', { timeout: 10000 });
      chk((await page.textContent('#movedNote')).includes('page'), tag + ': moved note for #' + opts.movedHash);
    }
    chk(errs.length === 0, tag + ': zero page errors ' + errs.slice(0, 3).join(' | '));
    await ctx.close();
  }
}

(async () => {
  const [eve, lab, other] = process.argv.slice(2).map(p => path.resolve(p));
  const browser = await chromium.launch();
  const labFirst = JSON.parse(fs.readFileSync(path.join(lab, 'data', 'manifest.json'), 'utf8')).sets.find(s => s.section === 'pvp').fights[0].id;
  await run(browser, 'eve', eve, { movedHash: labFirst });
  await run(browser, 'lab', lab, {});
  await run(browser, 'other', other, {});
  await browser.close();
  console.log(fails ? fails + ' FAILED' : 'all smoke checks passed');
  process.exit(fails ? 1 : 0);
})();
