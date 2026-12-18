// Plays the web version in Chrome and records the shaders it uses, for Assets/WebGLTemplates/FuriousFuel/warm.js.
// Only needed after changing shaders:  npm install puppeteer-core  and then  node tools/record_shaders.js http://localhost:8000/ shaders.json
// Put the result in Assets/WebGLTemplates/FuriousFuel.
const puppeteer = require("puppeteer-core"), fs = require("fs");
const [, , url, target] = process.argv, wait = (ms) => new Promise((done) => setTimeout(done, ms));
(async () => {
  const chrome = process.env.CHROME || "C:/Program Files/Google/Chrome/Application/chrome.exe";
  const browser = await puppeteer.launch({ executablePath: chrome, headless: true, args: ["--use-angle=d3d11", "--enable-gpu", "--ignore-gpu-blocklist", "--window-size=1280,720"] });
  const page = await browser.newPage();
  await page.setViewport({ width: 1280, height: 720 });
  await page.evaluateOnNewDocument(() => {
    window.RECORD = { text: [], list: [] };
    const gl = WebGL2RenderingContext.prototype, source = new Map(), parts = new Map(), places = new Map();
    const wrap = (name, before) => { const real = gl[name]; gl[name] = function (...a) { if (this.canvas && this.canvas.id === "unity-canvas") before(...a); return real.apply(this, a); }; };
    const index = (text) => { let i = RECORD.text.indexOf(text); if (i < 0) i = RECORD.text.push(text) - 1; return i; };
    wrap("shaderSource", (s, text) => source.set(s, text));
    wrap("attachShader", (p, s) => parts.set(p, (parts.get(p) || []).concat(s)));
    wrap("bindAttribLocation", (p, at, name) => places.set(p, (places.get(p) || []).concat([[at, name]])));
    wrap("linkProgram", (p) => {
      const both = (parts.get(p) || []).map((s) => source.get(s)), vertex = both.find((t) => t.includes("gl_Position")), fragment = both.find((t) => t !== vertex);
      if (vertex && fragment) RECORD.list.push([index(vertex), index(fragment), places.get(p) || []]);
    });
  });
  await page.goto(url);
  await page.waitForFunction(() => window.game, { timeout: 60000 });
  await wait(1200);
  const click = async (x, y) => { await page.mouse.move(x, y); await wait(120); await page.mouse.down(); await wait(80); await page.mouse.up(); };
  await click(230, 433);
  for (let level = 0; level < 4; level++) {
    await wait(700);
    if (level) { await page.keyboard.press("KeyM"); await wait(500); }
    await page.keyboard.press("Digit" + (level + 1));
    await wait(4300);
    await page.keyboard.press("Digit" + (level + 2)); // every level with another bird
    await wait(300);
    await click(640, 300); // lock, pull, fire
    for (let i = 1; i < 9; i++) { await page.mouse.move(640, 300 + i * 30); await wait(30); }
    await wait(250);
    await click(640, 545);
    await wait(450);
    await page.keyboard.press("Space"); // the bird's power
    await wait(2300);
  }
  const record = await page.evaluate(() => RECORD);
  fs.writeFileSync(target, JSON.stringify(record));
  console.log(record.list.length, "programs,", record.text.length, "sources,", fs.statSync(target).size, "bytes");
  await browser.close();
})().catch((error) => { console.error(error); process.exit(1); });
