const repo = 'https://github.com/avestura/nanavar';
const home = 'https://github.avestura.dev/nanavar/';
const latest = repo + '/releases/latest';
const files = {
  msi: 'Nanavar-Setup-win-x64.msi',
  exe: 'Nanavar-portable-win-x64.exe',
  zip: 'Nanavar-win-x64.zip',
};
const download = type => `${latest}/download/${files[type]}`;

export function render(lang, illustration) {
  const fa = lang === 'fa';
  const t = (english, persian) => fa ? persian : english;
  const assets = t('assets/', '../assets/');
  const icon = (name, size = '') => `<svg class="bx-icon${size && ' bx-icon--' + size}" aria-hidden="true"><use href="${assets}boxy/boxy-icons.svg#i-${name}"/></svg>`;
  const title = t('Nanavar — Download manager for Windows 11', 'نان‌آور — مدیریت دانلود برای ویندوز ۱۱');
  const description = t(
    'Download large files over parallel connections. Organize links into queues, schedule transfers and resume paused downloads. Free and open source for Windows 11.',
    'با نان‌آور فایل‌های بزرگ را با چند اتصال هم‌زمان دانلود کنید. لینک‌ها را در صف بگذارید، زمان شروع را تعیین کنید و دانلودهای متوقف‌شده را ادامه دهید. رایگان و متن‌باز برای ویندوز ۱۱.'
  );
  const canonical = home + t('', 'fa/');
  const preview = t('App preview', 'پیش‌نمایش برنامه');
  const features = t('Features', 'امکانات');
  const downloads = t('Downloads', 'دانلود');
  const guide = t('User guide', 'راهنمای کاربر');
  const theme = t('Dark mode', 'حالت تیره');
  const hero = t('Fast downloads<br>for Windows.', 'دانلود سریع<br>برای ویندوز');
  const lead = t(
    'Nanavar splits large files across multiple connections. Queue a batch of links, schedule downloads, and pick up where you left off.',
    'نان‌آور فایل‌های بزرگ را با چند اتصال هم‌زمان دانلود می‌کند. لینک‌ها را یکجا در صف بگذارید، زمان شروع را تعیین کنید و دانلود را از جایی که متوقف شده ادامه دهید.'
  );
  const capabilities = [
    ['columns', t('Parallel connections', 'اتصال‌های هم‌زمان'),
      t('Nanavar adjusts segment sizes as it downloads. You can also set the size and connection count yourself.',
        'نان‌آور اندازهٔ بخش‌های فایل را هنگام دانلود تنظیم می‌کند. اندازهٔ هر بخش و تعداد اتصال‌ها را خودتان هم می‌توانید تعیین کنید.')],
    ['list', t('Batch downloads', 'دانلود گروهی'),
      t('Paste links from your clipboard or drop a list into the app. Add tags to find the files later.',
        'لینک‌ها را از حافظهٔ موقت بچسبانید یا فهرست را داخل برنامه بکشید. با برچسب‌ها فایل‌ها را آسان‌تر پیدا کنید.')],
    ['cal', t('Queues and schedules', 'صف‌ها و زمان‌بندی'),
      t('Set a limit for each queue and choose when transfers start. Keep Nanavar open for scheduled starts.',
        'برای هر صف محدودیت تعداد دانلود هم‌زمان و زمان شروع تعیین کنید. برای شروع در زمان مقرر، برنامه را باز نگه دارید.')],
    ['refresh', t('Pause and resume', 'توقف و ادامه'),
      t('Reuse saved parts when the server supports ranges and Nanavar can verify that the source file is unchanged.',
        'اگر سرور از درخواست‌های بازه‌ای پشتیبانی کند و فایل اصلی تغییر نکرده باشد، نان‌آور بخش‌های ذخیره‌شده را دوباره دانلود نمی‌کند.')],
    ['chart', t('Bandwidth and proxies', 'پهنای باند و پراکسی'),
      t('Set a speed limit to leave room for other apps. Use a default proxy or pick one for a single download.',
        'با محدود کردن سرعت دانلود، برای برنامه‌های دیگر پهنای باند باقی بگذارید. پراکسی پیش‌فرض یا جداگانه برای هر دانلود تعیین کنید.')],
    ['upload', t('Block uploads', 'آپلود بلوکی'),
      t('Upload to Azure Blob Storage with your choice of compression and checksums. Export a manifest for later verification.',
        'فایل‌ها را با فشرده‌سازی و الگوریتم بررسی صحت دلخواه در فضای ذخیره‌سازی Azure بارگذاری کنید. برای بررسی بعدی، مانیفست را ذخیره کنید.')],
  ];
  const packages = [
    ['msi', t('Windows installer', 'نصب‌کنندهٔ ویندوز'),
      t('Installs for all users and adds a Start menu shortcut. Requires administrator access.',
        'برای همهٔ کاربران نصب می‌شود و میان‌بری به منوی شروع اضافه می‌کند. به دسترسی مدیر نیاز دارد.')],
    ['exe', t('Portable app', 'نسخهٔ قابل حمل'),
      t('Run the single EXE in a writable folder. Your library stays alongside it.',
        'فایل اجرایی را در پوشه‌ای با مجوز نوشتن اجرا کنید. فهرست دانلودها کنار آن ذخیره می‌شود.')],
    ['zip', t('Desktop archive', 'نسخهٔ فشرده'),
      t('Extract the whole ZIP and run Nanavar.exe. It uses the same library as the installed app.',
        'همهٔ فایل‌ها را از حالت فشرده خارج کنید و Nanavar.exe را اجرا کنید. این نسخه از فهرست دانلودهای نسخهٔ نصبی استفاده می‌کند.')],
  ];
  const shots = [
    ['en', 'nanavar.webp', t('English · Light', 'انگلیسی · روشن'),
      t('Nanavar showing an active download, a paused file and scheduled transfers in English.',
        'نمای انگلیسی نان‌آور با دانلودهای در حال انجام، متوقف‌شده و زمان‌بندی‌شده.')],
    ['fa', 'nanavar-fa.webp', t('Persian · Dark', 'فارسی · تیره'),
      t('Nanavar in Persian with right-to-left navigation, queues and tags in dark mode.',
        'نمای فارسی نان‌آور با چیدمان راست‌به‌چپ، صف‌ها و برچسب‌ها در حالت تیره.')],
  ];
  const brand = `<a href="#top" class="brand"><img width="32" height="32" alt="" src="${assets}nanavar.svg">${t('Nanavar', 'نان‌آور')}</a>`;
  const otherLanguage = `<a class="lang" href="${t('./fa/', '../')}" lang="${t('fa', 'en')}" hreflang="${t('fa', 'en')}">${icon('globe')}${t('فارسی', 'English')}</a>`;
  // Keep the keyboard sequence in visual order when the navigation needs a second row.
  const navigation = layout => `<nav class="${layout}" aria-label="${t('Main navigation', 'پیمایش اصلی')}">
        <a href="#features">${features}</a>
        <a href="#downloads">${downloads}</a>
        <a href="${repo}#get-started">${guide}${icon('share', 'sm')}</a>
      </nav>`;

  return `<!doctype html>
<html lang="${lang}" dir="${t('ltr', 'rtl')}" data-mode="editorial">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>${title}</title>
  <meta name="description" content="${description}">
  <link rel="canonical" href="${canonical}">
  <link rel="alternate" hreflang="en" href="${home}">
  <link rel="alternate" hreflang="fa" href="${home}fa/">
  <link rel="alternate" hreflang="x-default" href="${home}">
  <meta property="og:title" content="${title}">
  <meta property="og:description" content="${description}">
  <meta property="og:type" content="website">
  <meta property="og:url" content="${canonical}">
  <meta property="og:image" content="${home}assets/${shots[fa ? 1 : 0][1]}">
  <meta property="og:image:alt" content="${shots[fa ? 1 : 0][3]}">
  <link rel="icon" href="${assets}nanavar.svg" type="image/svg+xml">
  <link rel="preload" href="${assets}fonts/${t('inter-tight', 'vazirmatn')}.woff2" as="font" type="font/woff2" crossorigin>
  <script src="${assets}appearance.js"></script>
  <link rel="stylesheet" href="${assets}boxy/boxy.css">
  <link rel="stylesheet" href="${assets}boxy/boxy-components.css">
  <link rel="stylesheet" href="${assets}site.css">
</head>
<body id="top">
  <a class="skip bx-btn" href="#main">${t('Skip to content', 'رفتن به محتوا')}</a>
  <header class="rule">
    <div class="rail masthead">
      ${brand}
      ${navigation('inline-nav')}
      <div class="tools">
        ${otherLanguage}
        <button type="button" class="bx-btn bx-btn--icon bx-btn--ghost" id="theme" hidden aria-label="${theme}" title="${theme}">
          <svg class="bx-icon" aria-hidden="true" viewBox="0 0 16 16" stroke="currentColor" fill="none" stroke-width="1.5">
            <path d="M1 1H15V15H1Z"/><path d="M8 1H15V15H8Z" fill="currentColor" stroke="none"/>
          </svg>
        </button>
        <a class="bx-btn source" href="${repo}">${icon('branch')}GitHub</a>
      </div>
      ${navigation('second-row')}
    </div>
  </header>
  <main id="main">
    <section class="rule" aria-labelledby="headline">
      <div class="rail hero">
        <div class="intro">
          <p class="bx-label eyebrow">${t('Open source download manager', 'مدیریت دانلود متن‌باز')}</p>
          <h1 id="headline">${hero}</h1>
          <p class="lead">${lead}</p>
          <div class="bx-btn-group">
            <a class="bx-btn bx-btn--lg bx-btn--primary" href="${download('msi')}">${icon('download', 'lg')}${t('Download installer', 'دانلود نسخهٔ نصبی')}</a>
            <a class="bx-btn bx-btn--lg" href="${download('exe')}">${t('Portable EXE', 'نسخهٔ قابل حمل')}</a>
          </div>
          <p class="platform">${t('Windows 11 x64', 'ویندوز ۱۱، ۶۴ بیتی')}<span aria-hidden="true"></span>${t('MIT license', 'مجوز MIT')}<span aria-hidden="true"></span>${t('Free', 'رایگان')}</p>
        </div>
        <div class="drawing">${illustration}</div>
      </div>
    </section>

    <section class="rule" aria-labelledby="preview">
      <div class="rail showcase">
        <div class="preview-tools">
          <h2 class="bx-label" id="preview">${icon('eye')}${preview}</h2>
          <fieldset class="bx-segmented" aria-label="${t('Choose a screenshot', 'انتخاب تصویر')}">
            ${shots.map(([id,,label]) => `<label><input id="shot-${id}" type="radio" name="shot" value="${id}"${lang === id ? ' checked' : ''}><span>${label}</span></label>`).join('\n            ')}
          </fieldset>
        </div>
        ${shots.map(([id,image,,alt]) => `<a class="shot" data-locale="${id}" href="${assets}${image}" title="${t('Open full-size screenshot', 'مشاهدهٔ تصویر در اندازهٔ اصلی')}">
          <img width="1105" height="698" src="${assets}${image}" alt="${alt}"${lang === id ? '' : ' loading="lazy"'}>
        </a>`).join('\n        ')}
      </div>
    </section>

    <section id="features" class="rule" aria-labelledby="features-title">
      <div class="rail section">
        <p class="bx-label eyebrow">${features}</p>
        <h2 id="features-title">${t('From one link to a full queue', 'از یک لینک تا یک صف کامل')}</h2>
        <div class="bx-collapse capabilities">
          ${capabilities.map(([glyph, title, copy]) => `<div>
            ${icon(glyph, 'lg')}
            <h3>${title}</h3>
            <p>${copy}</p>
          </div>`).join('\n          ')}
        </div>
        <a class="guide" href="${repo}/blob/main/docs/workstreams/transfers.md">${t('Read the transfer guide', 'راهنمای انتقال فایل')}${icon('share')}</a>
      </div>
    </section>

    <section id="downloads" class="bx-inverse" aria-labelledby="downloads-title">
      <div class="rail section">
        <p class="bx-label eyebrow">${downloads}</p>
        <h2 id="downloads-title">${t('Get Nanavar for Windows 11', 'دانلود نان‌آور برای ویندوز ۱۱')}</h2>
        <p class="notes">${t('All x64 packages include the .NET runtime. The builds are unsigned.', 'همهٔ نسخه‌ها ۶۴ بیتی هستند و محیط اجرای دات‌نت را همراه دارند. فایل‌ها امضای دیجیتال ندارند.')}</p>
        <div class="packages">
          ${packages.map(([ext, title, copy]) => `<div>
            <h3>${title}</h3>
            <p>${copy}</p>
            <div class="package-actions">
              <a class="bx-btn" href="${download(ext)}">${icon('download')}${t('Download', 'دانلود')} ${ext.toUpperCase()}</a>
              <a class="checksum" href="${download(ext)}.sha256" aria-label="${t('SHA-256 checksum for', 'کد SHA-256 برای')} ${title}">SHA-256</a>
            </div>
          </div>`).join('\n          ')}
        </div>
        <a class="guide" href="${latest}">${t('Latest release notes', 'تغییرات آخرین نسخه')}${icon('share')}</a>
      </div>
    </section>
  </main>

  <footer>
    <div class="rail footer">
      ${brand}
      <p>${t('Built on', 'بر پایهٔ')} <a href="https://github.com/microsoft/FastDownload">Microsoft FastDownload</a></p>
      <nav aria-label="${t('Project links', 'پیوندهای پروژه')}">
        <a href="${repo}/issues">${t('Report an issue', 'گزارش مشکل')}</a>
        <a href="${repo}/blob/main/LICENSE">${t('License', 'مجوز')}</a>
        <a href="#top">${t('Back to top', 'بالای صفحه')}${icon('up')}</a>
      </nav>
    </div>
  </footer>
</body>
</html>
`;
}
