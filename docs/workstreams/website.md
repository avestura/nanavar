# WS4 · Project website

[English](https://github.avestura.dev/nanavar/) · [فارسی](https://github.avestura.dev/nanavar/fa/) · [Pages workflow](https://github.com/avestura/nanavar/actions/workflows/pages.yml)

## Publishing

The site uses the editorial mode of [Boxy](https://github.com/avestura/boxy-design-skill/tree/79d9c6af3c54309b425ed3b76025e69ab49842e7/skills/boxy). The static build renders both languages from `site/page.mjs`, inlines the illustration and converts the two README screenshots in `docs/images` to lossless WebP. Both pages work from the repository subpath. Only the appearance toggle needs JavaScript.

The repository uses GitHub Actions as its Pages source. Changes under `site/`, the screenshots or the Pages workflow trigger the build. Pull requests run the tests. The main branch publishes the tested `artifacts/pages/nanavar` directory through the `github-pages` environment. To republish, run **Nanavar Pages** manually on main.

The download buttons point to stable asset names under GitHub's latest release. A new app release needs no website change unless the package names change. In that case update the download map and link assertions together with the Windows packaging script.

## Local checks

With Node.js 24 and Chrome on Linux or Edge on Windows, run these commands from the repository root. Set `BROWSER_CHANNEL` to select another installed Chromium channel.

```sh
npm ci --prefix site --ignore-scripts
npm --prefix site test
```

After installing dependencies, run `npm --prefix site run build` and serve `artifacts/pages` on localhost. Open `/nanavar/` and `/nanavar/fa/`. To exercise a deployment, set `SITE_URL` to its HTTPS address with a trailing slash and run `node site/verify.mjs`.

- [x] Strict Boxy checks for generated pages, scripts and styles.
- [x] Browser checks at eight widths from 320 to 1440 pixels in light and dark mode.
- [x] Verify the language switch, keyboard navigation, screenshot switch, theme persistence, package URLs and automated accessibility checks.
- [ ] Review the download flow with NVDA or VoiceOver.

## Assets

The MIT-licensed styles, sprite and checker in `site/assets/boxy` and `site/boxy-check.mjs` come from the Boxy revision linked above. The component stylesheet includes only Button, Collapsed grid, Icon and Segmented control. Preserve the license when updating these files. The locally hosted variable fonts are Fontsource 6.0.1 packages for Inter, Inter Tight, JetBrains Mono and Vazirmatn. Their SIL Open Font Licenses are included beside the fonts.
