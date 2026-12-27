// Static pages only. Keep the deployable tree separate from repository and build files.
import { readFileSync, writeFileSync, mkdirSync, cpSync, copyFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';
import { render } from './page.mjs';

const source = fileURLToPath(new URL('.', import.meta.url));
const out = join(source, '../artifacts/pages/nanavar');
const read = file => readFileSync(join(source, file), 'utf8').trim();
const illustration = read('transfer.svg');

mkdirSync(join(out, 'fa'), { recursive: true });
cpSync(join(source, 'assets'), join(out, 'assets'), { recursive: true });
for (const name of ['nanavar.png', 'nanavar-fa.png']) {
  copyFileSync(join(source, '../docs/images', name), join(out, 'assets', name));
}
for (const language of ['en', 'fa']) {
  const page = render(language, illustration);
  writeFileSync(join(out, language === 'en' ? '' : 'fa', 'index.html'), page);
}
console.log('Built English and Persian pages in artifacts/pages/nanavar');
