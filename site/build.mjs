// Static pages only. Keep the deployable tree separate from repository and build files.
import { readFileSync, writeFileSync, mkdirSync, cpSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';
import sharp from 'sharp';
import { render } from './page.mjs';

const source = fileURLToPath(new URL('.', import.meta.url));
const out = join(source, '../artifacts/pages/nanavar');
const read = file => readFileSync(join(source, file), 'utf8').trim();
const illustration = read('transfer.svg');

mkdirSync(join(out, 'fa'), { recursive: true });
cpSync(join(source, 'assets'), join(out, 'assets'), { recursive: true });
// Preserve the original pixels, including small text and thin progress bars.
for (const name of ['nanavar', 'nanavar-fa']) {
  const image = sharp(join(source, '../docs/images', name + '.png'));
  await image.webp({ lossless: true, effort: 6 }).toFile(join(out, 'assets', name + '.webp'));
}
for (const language of ['en', 'fa']) {
  const page = render(language, illustration);
  writeFileSync(join(out, language === 'en' ? '' : 'fa', 'index.html'), page);
}
console.log('Built English and Persian pages in artifacts/pages/nanavar');
