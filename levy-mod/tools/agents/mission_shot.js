// Mission control screenshots (the agentlink lab's AL_MISSION_SHOT): node mission_shot.js URL ADMIN_TOKEN OUT_DIR
// Loads /mission in headless Chromium, waits for the agents to show, and saves overview.png, follow.png (the first agent followed)
// and, in experiment mode, experiment.png. Exits 1 on a page error or when an agent card is missing.
const { chromium } = require("playwright");
const fs = require("fs"), path = require("path");
(async () => {
  const [url, token, out] = process.argv.slice(2);
  fs.mkdirSync(out, { recursive: true });
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 1600, height: 900 } });
  const errors = [];
  page.on("pageerror", e => errors.push(String(e)));
  page.on("console", m => { if (m.type() === "error") errors.push(m.text()); });
  await page.goto(url + "/mission?token=" + token);
  await page.waitForSelector(".card", { timeout: 20000 });
  await page.waitForTimeout(4000);
  const cards = await page.$$eval(".card", els => els.map(e => e.querySelector(".name").textContent));
  const addr = page.url();
  await page.screenshot({ path: path.join(out, "overview.png") });
  await page.click(".card");
  await page.waitForTimeout(4500);
  await page.screenshot({ path: path.join(out, "follow.png") });
  const exp = await page.$eval("#exp", e => getComputedStyle(e).display !== "none");
  if (exp) {
    const all = await page.$$(".card"); await all[all.length - 1].click();   // the last agent (in the lab scene it stays near spawn, where the experiment spawned slimes)
    await page.fill("#sayText", "Hold position. Weather is turning.");
    await page.click("#sayBtn");
    await page.waitForTimeout(4000);
    await page.screenshot({ path: path.join(out, "experiment.png") });
  }
  await browser.close();
  console.log(JSON.stringify({ cards, experiment: exp, token_left_in_address_bar: addr.includes("token="), errors }));
  process.exit(errors.length || cards.length === 0 || addr.includes("token=") ? 1 : 0);
})().catch(e => { console.log("mission_shot failed: " + e); process.exit(1); });
