// Checks every generated route page on both built demo sites in a browser.
// Each route from `site-routes.js` must have a page on disk, open at its own
// path, show the right active page, and report the title and description that
// the route map gives it.
//
//   node check-pages.mjs
//   node check-pages.mjs --chrome <path>
//
// It needs Node 22 or later, for `fetch` and `WebSocket`, and a browser of its
// own: Chromium, Chrome or Edge. It speaks to that browser over the DevTools
// protocol, so no package is installed. It serves the repository folder with
// serve.js and opens the built pages:
//   MaterialAotRazorSite/out/ and MaterialAOTSite/out/
// It reads each page's <base href> and serves the page under that path prefix,
// so a build with MATERIAL_BASE runs at its real base path.
// Build both sites first: bash MaterialAotRazorSite/build.sh and
// bash MaterialAOTSite/build.sh.

import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { basePathOf, check, findBrowser, openBrowser, pause, repo, startServer, summary } from './browser-check.mjs';

const sites = [
  { name: 'Razor', page: 'MaterialAotRazorSite/out' },
  { name: 'C#', page: 'MaterialAOTSite/out' },
];

// Every route in the built route map, with the page file and URL path it owns.
function routesOf(site) {
  const text = readFileSync(join(repo, site.page, 'site-routes.js'), 'utf8');
  const match = text.match(/window\.MATERIAL_ROUTES\s*=\s*(\{[\s\S]*\})\s*;?\s*$/);
  if (!match) throw new Error('site-routes.js in ' + site.page + ' holds no route map.');
  const map = JSON.parse(match[1]);
  return Object.keys(map).map((id) => {
    if (id === 'overview') return { id, route: '', file: 'index.html', meta: map[id] };
    if (id.startsWith('control-')) {
      const control = id.slice('control-'.length);
      return {
        id,
        route: 'components/' + control,
        file: join('components', control, 'index.html'),
        meta: map[id],
      };
    }
    return { id, route: id, file: join(id, 'index.html'), meta: map[id] };
  });
}

// The page reports its route facts in one value.
const snapshotScript = `(() => {
  const active = document.querySelector('#app .md-doc-page--active');
  const description = document.querySelector('meta[name="description"]');
  return {
    path: location.pathname,
    active: active ? active.id : '',
    title: document.title,
    description: description ? description.getAttribute('content') : '',
  };
})()`;

async function main() {
  for (const site of sites) {
    if (!existsSync(join(repo, site.page, 'index.html')) || !existsSync(join(repo, site.page, 'site-routes.js'))) {
      console.error('No built page in ' + join(repo, site.page) + '. Build both sites first.');
      process.exit(2);
    }
  }

  const browserPath = findBrowser();
  if (!browserPath) {
    console.error('No Chrome, Chromium or Edge found. Pass one with --chrome <path>.');
    process.exit(2);
  }

  const servers = [];
  let browser = null;

  try {
    for (let i = 0; i < sites.length; i++) {
      sites[i].basePath = basePathOf(sites[i].page);
      const started = await startServer(sites[i].page, 8146 + i, sites[i].basePath);
      servers.push(started.server);
      sites[i].base = started.base.replace(/\/$/, '') + sites[i].basePath;
    }

    browser = await openBrowser(browserPath, 'material-pages-');
    const { send, evaluate } = browser;

    const snapshot = async () => evaluate(snapshotScript);

    const waitForActive = async (expectedId, timeout) => {
      const until = Date.now() + (timeout || 20000);
      let last = null;
      while (Date.now() < until) {
        try {
          last = await snapshot();
        } catch {
          // The page can replace its execution context while it loads.
        }
        if (last && last.active === expectedId) return last;
        await pause(100);
      }
      return last;
    };

    for (const site of sites) {
      const name = site.name;
      const routes = routesOf(site);
      const broken = [];

      for (const entry of routes) {
        const expectedPath = site.basePath + entry.route;
        const file = join(repo, site.page, entry.file);
        if (!existsSync(file)) {
          broken.push({
            route: entry.id,
            path: expectedPath,
            problem: 'missing page file ' + entry.file,
          });
          continue;
        }

        await send('Page.navigate', { url: site.base + entry.route });
        const snap = await waitForActive(entry.id);
        const got = snap || {};
        const ok = snap
          && got.active === entry.id
          && got.path === expectedPath
          && got.title === entry.meta.title
          && got.description === entry.meta.description;
        if (!ok) {
          broken.push({
            route: entry.id,
            path: expectedPath,
            want: { active: entry.id, path: expectedPath, title: entry.meta.title, description: entry.meta.description },
            got: {
              active: got.active || '',
              path: got.path || '',
              title: got.title || '',
              description: got.description || '',
            },
          });
        }
      }

      for (const item of broken.slice(0, 8)) {
        console.log('  bad  ' + name + ' ' + item.route + ' ' + JSON.stringify(item));
      }
      if (broken.length > 8) console.log('  and ' + (broken.length - 8) + ' more bad pages.');
      check(
        name + ' every generated route page has the right title, description and active page',
        broken.length === 0,
        broken.length
          ? broken.length + ' of ' + routes.length + ' pages bad: ' + broken.slice(0, 4).map((item) => item.route).join(', ')
            + (broken.length > 4 ? ', ...' : '')
          : routes.length + ' pages checked',
      );
    }
  } finally {
    if (browser) await browser.close();
    for (const server of servers) server.kill();
  }

  summary();
}

await main();
