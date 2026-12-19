// Writes the route pages of one demo site, each with its own title and
// description. It copies the shared router into the page folder too.
//
//   node site-pages.mjs --site razor --out MaterialAotRazorSite/out
//   node site-pages.mjs --site aot --out MaterialAOTSite/out
//
// The page template holds __MATERIAL_TITLE__ and __MATERIAL_DESCRIPTION__.
// Control names and descriptions come from the site source, so the page title
// follows the card the page shows.

import { copyFileSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = dirname(fileURLToPath(import.meta.url));

const staticPages = {
  install: {
    title: 'Installation — MaterialWasm',
    description: 'Install the templates or packages, publish to one WebAssembly module, and add a first control.',
  },
  components: {
    title: 'Components — MaterialWasm',
    description: 'Every control has its own page, with a live preview, markup and code.',
  },
  forms: {
    title: 'Forms — MaterialWasm',
    description: 'Forms, fields and validation, with values and errors held in one place.',
  },
  data: {
    title: 'Data display — MaterialWasm',
    description: 'Cards, lists, tables and the views that hold them.',
  },
  theming: {
    title: 'Theming — MaterialWasm',
    description: 'Light and dark schemes, five accents, and the Material 3 tokens.',
  },
  size: {
    title: 'Global size — MaterialWasm',
    description: 'Set one size for every control, override it on one control, and keep the choice across pages.',
  },
  icons: {
    title: 'Icons — MaterialWasm',
    description: 'Every icon the library carries, with its name, as inline Material Symbols SVG.',
  },
  actions: {
    title: 'Actions — MaterialWasm',
    description: 'Buttons, icon buttons, floating action buttons and other action controls.',
  },
  layout: {
    title: 'Layout — MaterialWasm',
    description: 'Grid, columns, containers, the app shell and other page layout controls.',
  },
  inputs: {
    title: 'Inputs — MaterialWasm',
    description: 'Text fields, selectors, pickers, search and other input controls.',
  },
  choice: {
    title: 'Choice — MaterialWasm',
    description: 'Checkboxes, radios, switches, chips, sliders and other choice controls.',
  },
  feedback: {
    title: 'Feedback — MaterialWasm',
    description: 'Alerts, banners, dialogs, menus, snackbars and other feedback controls.',
  },
  navigation: {
    title: 'Navigation — MaterialWasm',
    description: 'Tabs, breadcrumbs, steps, navigation bars and other navigation controls.',
  },
};

const sites = {
  razor: {
    source: join(root, 'MaterialAotRazorSite', 'Sections', 'ControlCards.razor'),
    overview: {
      title: 'MaterialWasm — Material Design 3 in .razor',
      description: 'A Material Design 3 component library written in .razor and compiled ahead of time to one WebAssembly module.',
    },
    pages: ['overview', 'install', 'components', 'forms', 'data', 'theming', 'size', 'icons', 'actions', 'layout', 'inputs', 'choice', 'feedback', 'navigation'],
    controls: controlsFromRazor,
  },
  aot: {
    source: join(root, 'MaterialAOTSite', 'Site', 'Catalog.cs'),
    overview: {
      title: 'MaterialWasm — Material Design 3 components for NativeAOT',
      description: 'A Material Design 3 component library written in C#, compiled ahead of time to one WebAssembly module.',
    },
    pages: ['overview', 'install', 'components', 'forms', 'data', 'theming', 'size', 'icons'],
    controls: controlsFromAot,
  },
};

function flag(name, fallback) {
  const index = process.argv.indexOf('--' + name);
  return index > 0 && process.argv[index + 1] ? process.argv[index + 1] : fallback;
}

function unescape(text) {
  return text.replace(/\\(["\\])/g, '$1');
}

function escapeHtml(text) {
  return String(text)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

function controlsFromRazor(file) {
  const text = readFileSync(file, 'utf8');
  const entry = /^\s*new\(\s*"((?:[^"\\]|\\.)*)"\s*,\s*"((?:[^"\\]|\\.)*)"\s*,\s*"((?:[^"\\]|\\.)*)"/gm;
  const list = [];
  for (const match of text.matchAll(entry)) {
    list.push({
      id: unescape(match[1]),
      name: unescape(match[2]),
      description: unescape(match[3]),
    });
  }
  return list;
}

function controlsFromAot(file) {
  const text = readFileSync(file, 'utf8');
  const entry = /^\s*new Entry\(\s*"((?:[^"\\]|\\.)*)"\s*,\s*"(?:[^"\\]|\\.)*"\s*,\s*"((?:[^"\\]|\\.)*)"\s*,\s*"((?:[^"\\]|\\.)*)"/gm;
  const list = [];
  for (const match of text.matchAll(entry)) {
    list.push({
      id: unescape(match[1]),
      name: unescape(match[2]),
      description: unescape(match[3]),
    });
  }
  return list;
}

function pageHtml(template, meta) {
  const html = template
    .replaceAll('__MATERIAL_TITLE__', escapeHtml(meta.title))
    .replaceAll('__MATERIAL_DESCRIPTION__', escapeHtml(meta.description));
  if (html.includes('__MATERIAL_TITLE__') || html.includes('__MATERIAL_DESCRIPTION__')) {
    throw new Error('The route page still holds a title or description placeholder.');
  }
  return html;
}

function main() {
  const name = flag('site', '');
  const outArg = flag('out', '');
  const site = sites[name];
  if (!site || !outArg) {
    console.error('Use: node site-pages.mjs --site razor|aot --out <folder>');
    process.exit(2);
  }

  const out = resolve(process.cwd(), outArg);
  let template = readFileSync(join(out, 'index.html'), 'utf8');
  if (process.argv.includes('--dev')) {
    // A Debug run serves the page at the root. Stamp the build, the base and
    // the mode, so the page loads the module from ./_framework and Env says
    // development, as a Release publish does.
    const stamp = new Date().toISOString().replace(/\D/g, '').slice(0, 14);
    template = template
      .replaceAll('__MATERIAL_BUILD__', stamp)
      .replaceAll('__MATERIAL_BASE__', '/')
      .replaceAll('__MATERIAL_ENV__', 'development');
    writeFileSync(join(out, 'index.html'), template);
  }
  if (!template.includes('__MATERIAL_TITLE__') || !template.includes('__MATERIAL_DESCRIPTION__')) {
    console.error('The page template in ' + join(out, 'index.html') + ' needs the title and description placeholders.');
    process.exit(1);
  }

  const controls = site.controls(site.source);
  if (controls.length === 0) {
    console.error('No controls found in ' + site.source + '.');
    process.exit(1);
  }
  const seen = new Set();
  for (const control of controls) {
    if (seen.has(control.id)) {
      console.error('Two controls share the id ' + control.id + ' in ' + site.source + '.');
      process.exit(1);
    }
    seen.add(control.id);
  }

  const routes = {};
  const write = (folder, meta) => {
    const file = folder ? join(out, folder, 'index.html') : join(out, 'index.html');
    mkdirSync(dirname(file), { recursive: true });
    writeFileSync(file, pageHtml(template, meta));
  };

  routes.overview = site.overview;
  write('', site.overview);

  for (const id of site.pages) {
    const meta = id === 'overview' ? site.overview : staticPages[id];
    if (!meta) {
      console.error('No title and description for the static page ' + id + '.');
      process.exit(1);
    }
    routes[id] = meta;
    write(id, meta);
  }

  for (const control of controls) {
    const meta = {
      title: control.name + ' — MaterialWasm',
      description: control.description,
    };
    routes['control-' + control.id] = meta;
    write(join('components', control.id), meta);
  }

  writeFileSync(join(out, 'site-routes.js'), 'window.MATERIAL_ROUTES = ' + JSON.stringify(routes, null, 2) + ';\n');
  copyFileSync(join(root, 'site-router.js'), join(out, 'site-router.js'));
  console.log('wrote ' + controls.length + ' control pages and ' + site.pages.length + ' static pages for ' + name);
}

main();
