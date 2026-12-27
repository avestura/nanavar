import assert from 'node:assert/strict';
import { createServer } from 'node:http';
import { readFileSync, readdirSync, statSync } from 'node:fs';
import { extname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { once } from 'node:events';
import axe from 'axe-core';
import { chromium } from 'playwright-core';

// Match the project path on GitHub Pages. Only serve files in the build output.
function preview() {
  const types = { '.html': 'text/html', '.css': 'text/css', '.js': 'text/javascript',
    '.svg': 'image/svg+xml', '.webp': 'image/webp', '.woff2': 'font/woff2' };
  const root = fileURLToPath(new URL('../artifacts/pages/nanavar/', import.meta.url));
  const files = new Map();
  for (const name of readdirSync(root, { recursive: true })) {
    const file = join(root, name);
    if (!statSync(file).isFile()) continue;
    const url = '/nanavar/' + name.replaceAll('\\', '/').replace(/index\.html$/, '');
    files.set(url, file);
  }
  return createServer((request, response) => {
    const file = files.get(request.url);
    if (!file) return response.writeHead(404).end();
    response.setHeader('content-type', types[extname(file)] || 'text/plain');
    response.end(readFileSync(file));
  }).listen(0, '127.0.0.1');
}

async function verify(browser, base, lang, theme) {
  const page = await browser.newPage({ colorScheme: theme, hasTouch: theme === 'dark' });
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  page.on('response', r => { if (r.status() >= 400) errors.push(`${r.status()} ${r.url()}`); });
  await page.goto(base + (lang === 'fa' ? 'fa/' : ''));
  assert.equal(await page.locator('html').getAttribute('lang'), lang);
  assert.equal(await page.locator('html').getAttribute('dir'), lang === 'fa' ? 'rtl' : 'ltr');
  assert.equal(await page.locator('h1').count(), 1);
  await page.evaluate(() => document.fonts.ready);
  await page.keyboard.press('Tab');
  assert.equal(await page.locator('.skip:focus-visible').count(), 1);
  assert.deepEqual(await page.locator('a[href^="#"]').evaluateAll(links =>
    links.filter(a => !document.getElementById(a.hash.slice(1))).map(a => a.hash)), []);

  for (const width of [320, 375, 412, 768, 844, 1024, 1280, 1440]) {
    await page.setViewportSize({ width, height: 900 });
    const layout = await page.evaluate(() => {
      const row = document.querySelector('.bx-btn-group');
      const buttons = Array.from(row.children);
      const filled = buttons.reduce((total, b) => total + b.offsetWidth * b.offsetHeight, 0);
      const brand = document.querySelector('.masthead .brand').getBoundingClientRect();
      const nav = Array.from(document.querySelectorAll('.masthead nav')).find(n => n.offsetWidth).getBoundingClientRect();
      const tools = document.querySelector('.tools').getBoundingClientRect();
      const overlaps = (a, b) => a.right > b.left && a.left < b.right && a.top < b.bottom && a.bottom > b.top;
      return {
        scroll: document.documentElement.scrollWidth > innerWidth,
        gap: filled < row.clientWidth * row.clientHeight * 0.98,
        overlap: overlaps(brand, tools) || overlaps(nav, tools),
      };
    });
    assert.deepEqual(layout, { scroll: false, gap: false, overlap: false }, `${lang} ${theme} at ${width}px ${JSON.stringify(layout)}`);
  }

  const links = await page.locator('a[href*="/releases/latest/download/"]').evaluateAll(links => links.map(a => a.href));
  for (const name of ['Nanavar-Setup-win-x64.msi', 'Nanavar-portable-win-x64.exe', 'Nanavar-win-x64.zip']) {
    const asset = 'https://github.com/avestura/nanavar/releases/latest/download/' + name;
    assert(links.includes(asset) && links.includes(asset + '.sha256'), name);
  }
  await page.setViewportSize({ width: theme === 'dark' ? 375 : 1280, height: 900 });
  const image = page.locator('.shot:visible img');
  assert.equal(await image.getAttribute('src'), lang === 'en' ? 'assets/nanavar.webp' : '../assets/nanavar-fa.webp');
  await image.evaluate(img => img.decode());
  await page.locator('input:checked').press('ArrowRight');
  assert.equal(await image.getAttribute('src'), lang === 'en' ? 'assets/nanavar-fa.webp' : '../assets/nanavar.webp');
  await image.evaluate(img => img.decode());
  await page.addScriptTag({ content: axe.source });
  const violations = await page.evaluate(async () => {
    const result = await axe.run(document, { runOnly: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'] });
    return result.violations.map(v => [v.id, v.nodes.map(n => [n.target, n.failureSummary])]);
  });
  assert.deepEqual(violations, [], 'Accessibility checks ' + JSON.stringify(violations));
  const button = page.locator('#theme');
  assert.equal(await button.getAttribute('aria-pressed'), String(theme === 'dark'));
  await button.press('Enter');
  await page.locator('.lang').click();
  assert.equal(await page.locator('html').getAttribute('lang'), lang === 'en' ? 'fa' : 'en');
  assert.equal(await button.getAttribute('aria-pressed'), String(theme !== 'dark'));
  assert.deepEqual(errors, []);
  await page.close();
  console.log(`Passed ${lang} / ${theme} — layout, keyboard, downloads, screenshots, accessibility and navigation`);
}

const browser = await chromium.launch({ channel: process.env.BROWSER_CHANNEL || (process.platform === 'win32' ? 'msedge' : 'chrome') });
let server;
try {
  let base = process.env.SITE_URL;
  if (!base) {
    server = preview();
    await once(server, 'listening');
    base = `http://127.0.0.1:${server.address().port}/nanavar/`;
  }
  for (const lang of ['en', 'fa']) {
    for (const theme of ['light', 'dark']) await verify(browser, base, lang, theme);
  }
} finally {
  await browser.close();
  server?.close();
}
