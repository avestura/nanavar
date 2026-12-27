// Set the page theme before the first paint. The operating system is the default.
const root = document.documentElement;
const darkMode = matchMedia('(prefers-color-scheme: dark)');
const key = 'nanavar-theme';
try {
  const saved = localStorage.getItem(key);
  if (saved === 'dark' || saved === 'light') root.dataset.theme = saved;
} catch { /* Storage is optional. */ }

document.addEventListener('DOMContentLoaded', () => {
  const button = document.querySelector('#theme');
  const isDark = () => root.dataset.theme ? root.dataset.theme === 'dark' : darkMode.matches;
  function refresh() {
    button.setAttribute('aria-pressed', String(isDark()));
  }
  refresh();
  button.hidden = false;
  darkMode.addEventListener('change', refresh);
  button.addEventListener('click', () => {
    root.dataset.theme = isDark() ? 'light' : 'dark';
    refresh();
    try { localStorage.setItem(key, root.dataset.theme); } catch { /* Session only. */ }
  });
});
