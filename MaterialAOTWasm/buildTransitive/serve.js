'use strict';
// Serves a published MaterialAOT page, so `dotnet run` shows the app in a
// browser. It sends application/wasm for .wasm files, which a browser needs to
// stream-compile the module, and no-store, so a rebuild shows up on reload.
// When a .br file sits beside the file and the browser accepts brotli, it sends
// the .br file with Content-Encoding: br.
//
//   node serve.js --root <folder> [--port 8123] [--base /materialwasm/] [--no-open] [--isolated]
//
// --base serves the page under a path prefix, as GitHub Pages does, so a
// check can open the page at its real base path. --isolated sends the
// cross-origin isolation headers. A page with a coi-serviceworker.js file gets
// those headers by default, because a threaded wasm module needs them.
//
// The Node binary comes from the emscripten pack that the wasm-tools workload
// installs, so a machine that can publish this app also has Node.

const http = require('http');
const fs = require('fs');
const path = require('path');
const { exec } = require('child_process');

function arg(name, fallback) {
  let value = fallback;
  for (let i = 0; i < process.argv.length; i++) {
    if (process.argv[i] === '--' + name) value = process.argv[i + 1];
  }
  return value;
}

const root = path.resolve(arg('root', '.'));
const firstPort = Number(arg('port', '8123')) || 8123;
const base = arg('base', '/');
const open = !process.argv.includes('--no-open');
const isolated = process.argv.includes('--isolated') || fs.existsSync(path.join(root, 'coi-serviceworker.js'));

if (base.charAt(0) !== '/' || base.charAt(base.length - 1) !== '/') {
  console.error('serve.js: --base must start and end with /');
  process.exit(1);
}

const types = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.mjs': 'text/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.wasm': 'application/wasm',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
  '.ico': 'image/x-icon',
  '.map': 'application/json; charset=utf-8',
};

function acceptsBrotli(header) {
  if (!header) return false;
  for (const part of String(header).split(',')) {
    const pieces = part.trim().split(';');
    if (pieces[0].trim().toLowerCase() !== 'br') continue;
    const q = pieces.slice(1).join(';').match(/q\s*=\s*([0-9.]+)/i);
    if (!q || Number(q[1]) > 0) return true;
  }
  return false;
}

const server = http.createServer((request, response) => {
  let asked = decodeURIComponent(request.url.split('?')[0]);
  if (base !== '/') {
    if (asked === base.slice(0, -1)) {
      response.writeHead(302, { location: base }).end();
      return;
    }
    if (asked.indexOf(base) !== 0) {
      response.writeHead(404, { 'content-type': 'text/plain' }).end('Not found: ' + asked + '\nThe page is served under ' + base + '\n');
      return;
    }
    asked = '/' + asked.slice(base.length);
  }
  let file = path.resolve(root, '.' + asked);

  if (file !== root && !file.startsWith(root + path.sep)) {
    response.writeHead(403, { 'content-type': 'text/plain' }).end('Outside the page folder.');
    return;
  }

  fs.stat(file, (statError, stat) => {
    if (!statError && stat.isDirectory()) file = path.join(file, 'index.html');

    const compressed = file + '.br';
    const useBrotli = acceptsBrotli(request.headers['accept-encoding']) && fs.existsSync(compressed);
    fs.readFile(useBrotli ? compressed : file, (readError, body) => {
      if (readError) {
        response.writeHead(404, { 'content-type': 'text/plain' });
        response.end('Not found: ' + asked + '\nPublished page: ' + root);
        return;
      }

      const headers = {
        'content-type': types[path.extname(file).toLowerCase()] || 'application/octet-stream',
        'cache-control': 'no-store',
        vary: 'Accept-Encoding',
      };
      if (isolated) {
        headers['cross-origin-opener-policy'] = 'same-origin';
        headers['cross-origin-embedder-policy'] = 'require-corp';
      }
      if (useBrotli) headers['content-encoding'] = 'br';
      response.writeHead(200, headers);
      response.end(body);
    });
  });
});

function show(url) {
  if (!open) return;
  const command =
    process.platform === 'win32' ? `start "" "${url}"` :
    process.platform === 'darwin' ? `open "${url}"` :
    `xdg-open "${url}"`;
  exec(command, () => {});
}

function listen(port, tries) {
  server.once('error', (error) => {
    if (error.code === 'EADDRINUSE' && tries > 0) {
      listen(port + 1, tries - 1);
      return;
    }
    console.error('serve.js: ' + error.message);
    process.exit(1);
  });

  server.listen(port, '127.0.0.1', () => {
    const url = `http://127.0.0.1:${port}/`;
    console.log('serving ' + root);
    console.log('open ' + url);
    console.log('Ctrl+C stops the server. Use --port <n> for another port.');
    show(url);
  });
}

if (!fs.existsSync(path.join(root, 'index.html'))) {
  console.error('serve.js: no index.html in ' + root);
  process.exit(1);
}

listen(firstPort, 10);
