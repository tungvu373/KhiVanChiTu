import { spawn } from 'node:child_process';
import { randomBytes, timingSafeEqual } from 'node:crypto';
import { existsSync, createReadStream } from 'node:fs';
import { mkdir, readdir, readFile, stat, writeFile } from 'node:fs/promises';
import http from 'node:http';
import { isIP } from 'node:net';
import { networkInterfaces } from 'node:os';
import { Readable } from 'node:stream';
import { extname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { setTimeout as delay } from 'node:timers/promises';
import proxyFactory from 'http-proxy-3';
import {
  AuthRateLimiter,
  createAuthGateway,
  resolveSafeGameFile
} from './auth-gateway.mjs';

const dir = fileURLToPath(new URL('.', import.meta.url));
const defaultLocalData = join(process.env.LOCALAPPDATA || process.env.HOME || '/var/lib', 'KhiVanChiTu', 'LocalServer');
const localData = process.env.KHIVANTU_DATA_DIR ? resolve(process.env.KHIVANTU_DATA_DIR) : defaultLocalData;
const ports = {
  web: Number(process.env.KHIVANTU_WEB_PORT || 8080),
  postgres: Number(process.env.KHIVANTU_PG_PORT || 55432),
  nakama: Number(process.env.KHIVANTU_NAKAMA_PORT || 7350),
  nakamaConsole: Number(process.env.KHIVANTU_NAKAMA_CONSOLE_PORT || 7351)
};
const backend = 'http://127.0.0.1:' + ports.nakama;

const ipv4 = Object.values(networkInterfaces()).flat()
  .filter(address => address.family === 'IPv4' && !address.internal);
const privateIp = /^(192\.168\.|10\.|172\.(1[6-9]|2[0-9]|3[01])\.)/;
const chosen = process.env.KHIVANTU_LAN_IP;
const lan = ipv4.find(address => address.address === chosen ||
  (!chosen && privateIp.test(address.address)));
if (chosen && !privateIp.test(lan?.address ?? '')) {
  throw new Error('KHIVANTU_LAN_IP must match a private IPv4 address on this PC.');
}
const loopbackOnly = process.env.KHIVANTU_LOOPBACK_ONLY === '1';
const interfaces = loopbackOnly ? ['127.0.0.1'] : ['127.0.0.1', ...(lan ? [lan.address] : [])];
const allowedHosts = new Set([...interfaces, 'localhost'].map(ip => ip + ':' + ports.web));
const ipv4Number = address => address.split('.').reduce((value, octet) => value * 256 + Number(octet), 0);
const stripIpv6Prefix = ip => String(ip || '').replace(/^::ffff:/i, '');
const insideLan = rawIp => {
  const ip = stripIpv6Prefix(rawIp);
  return ip === '127.0.0.1' || ip === '::1' || (lan && privateIp.test(ip) &&
    (ipv4Number(ip) & ipv4Number(lan.netmask)) ===
    (ipv4Number(lan.address) & ipv4Number(lan.netmask)));
};

const pgDir = join(localData, 'postgres');
const nakamaDir = join(localData, 'nakama-data');
const modulesSrcDir = join(dir, 'nakama-modules');
await mkdir(nakamaDir, { recursive: true });
const configPath = join(localData, 'keys.json');
const makeKey = () => randomBytes(32).toString('hex');
if (!existsSync(configPath)) {
  await writeFile(configPath, JSON.stringify({
    database: makeKey(), api: makeKey(), session: makeKey(),
    refresh: makeKey(), console: makeKey(), consoleSigning: makeKey(), runtime: makeKey()
  }), { flag: 'wx' });
}
const keys = JSON.parse(await readFile(configPath, 'utf8'));
const defaultExeName = process.platform === 'win32' ? 'nakama.exe' : 'nakama';
const exe = process.env.KHIVANTU_NAKAMA_EXE
  ? resolve(process.env.KHIVANTU_NAKAMA_EXE)
  : (existsSync(join(localData, defaultExeName)) ? join(localData, defaultExeName) : join(defaultLocalData, defaultExeName));
if (!existsSync(exe)) throw new Error('Nakama binary not found. Run Install-Nakama.ps1 (Windows) or deploy-linux/install-vps.sh (Linux).');

const useExternalPg = process.env.KHIVANTU_EXTERNAL_PG === '1' || process.env.KHIVANTU_EXTERNAL_PG === 'true';
let pg = null;
if (!useExternalPg) {
  const { default: EmbeddedPostgres } = await import('embedded-postgres');
  pg = new EmbeddedPostgres({
    databaseDir: pgDir, user: 'postgres', password: keys.database, port: ports.postgres,
    onLog: () => {}, onError: console.error
  });
}
const databaseDsn = process.env.KHIVANTU_PG_DSN || `postgres:${keys.database}@127.0.0.1:${ports.postgres}/postgres`;
const nakamaYamlPath = join(localData, 'nakama.runtime.yml');
const yamlQuote = v => JSON.stringify(String(v));
const nakamaConfigYaml = [
  `data_dir: ${yamlQuote(nakamaDir)}`,
  'database:',
  '  address:',
  `    - ${yamlQuote(databaseDsn)}`,
  'runtime:',
  `  path: ${yamlQuote(modulesSrcDir)}`,
  `  http_key: ${yamlQuote(keys.runtime)}`,
  'socket:',
  '  address: "127.0.0.1"',
  `  port: ${ports.nakama}`,
  `  server_key: ${yamlQuote(keys.api)}`,
  'session:',
  `  encryption_key: ${yamlQuote(keys.session)}`,
  `  refresh_encryption_key: ${yamlQuote(keys.refresh)}`,
  '  token_expiry_sec: 86400',
  '  refresh_token_expiry_sec: 2592000',
  'console:',
  '  address: "127.0.0.1"',
  `  port: ${ports.nakamaConsole}`,
  `  password: ${yamlQuote(keys.console)}`,
  `  signing_key: ${yamlQuote(keys.consoleSigning)}`
].join('\n') + '\n';
await writeFile(nakamaYamlPath, nakamaConfigYaml, { encoding: 'utf8', mode: 0o600 });

const servers = [];
const liveSockets = new Set();
let processNakama;
let pgStarted = false;
let stopping = false;

function done(child) {
  return new Promise((accept, reject) => {
    child.once('error', reject);
    child.once('close', code => code === 0 ? accept() : reject(new Error('Nakama exited: ' + code)));
  });
}

async function stop(code) {
  if (stopping) return;
  stopping = true;
  for (const socket of liveSockets) socket.destroy();
  for (const server of servers) server.close();
  try { proxy.close(); } catch {}
  if (processNakama && processNakama.exitCode === null) {
    const exited = new Promise(accept => processNakama.once('exit', accept));
    processNakama.kill();
    const settled = await Promise.race([exited.then(() => true), delay(3000).then(() => false)]);
    if (!settled && processNakama.exitCode === null) {
      try { processNakama.kill('SIGKILL'); } catch {}
      await Promise.race([exited, delay(500)]);
    }
  }
  if (pgStarted && pg) await pg.stop().catch(err => console.error(err));
  process.exit(code);
}

for (const signal of ['SIGINT', 'SIGTERM']) {
  process.on(signal, () => stop(0).catch(error => { console.error(error); process.exit(1); }));
}

function send(res, code, type, body, extraHeaders = {}) {
  if (res.headersSent || res.writableEnded) {
    try { res.destroy(); } catch {}
    return;
  }
  res.writeHead(code, {
    'Content-Type': type,
    'Cache-Control': 'no-store',
    'X-Content-Type-Options': 'nosniff',
    'Referrer-Policy': 'same-origin',
    ...extraHeaders
  });
  res.end(body);
}

function sendJson(res, code, obj, extraHeaders = {}) {
  send(res, code, 'application/json; charset=utf-8', JSON.stringify(obj), extraHeaders);
}

const contentTypes = {
  '.html': 'text/html; charset=utf-8', '.css': 'text/css; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8', '.json': 'application/json; charset=utf-8',
  '.wasm': 'application/wasm', '.data': 'application/octet-stream',
  '.unityweb': 'application/octet-stream',
  '.symbols': 'application/octet-stream', '.svg': 'image/svg+xml',
  '.png': 'image/png', '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg',
  '.webp': 'image/webp', '.ico': 'image/x-icon', '.webmanifest': 'application/manifest+json; charset=utf-8',
  '.ttf': 'font/ttf', '.otf': 'font/otf'
};
const gameDir = process.env.KHIVANTU_GAME_DIR ? resolve(process.env.KHIVANTU_GAME_DIR) : resolve(dir, '../../Builds/LocalWeb');
const publicTunnel = process.env.KHIVANTU_PUBLIC_TUNNEL === '1' || process.env.KHIVANTU_PUBLIC_TUNNEL === 'true';
const isLoopbackAddr = ip => ip === '127.0.0.1' || ip === '::1' || ip === '::ffff:127.0.0.1';
const isLocal = req => {
  if (publicTunnel && isLoopbackAddr(req.socket.remoteAddress)) return true;
  return insideLan(req.socket.remoteAddress) && allowedHosts.has(req.headers.host);
};

function getClientIp(req) {
  if (publicTunnel && isLoopbackAddr(req.socket.remoteAddress)) {
    const cfIp = String(req.headers['cf-connecting-ip'] || '').trim();
    if (cfIp && isIP(cfIp)) return cfIp;
  }
  return stripIpv6Prefix(req.socket.remoteAddress) || '127.0.0.1';
}

function isAllowedOrigin(req) {
  const host = String(req.headers.host || '').trim();
  const origin = String(req.headers.origin || '').trim();
  if (!host || !origin) return false;
  if (origin === 'http://' + host) return true;
  if (publicTunnel && origin === 'https://' + host) return true;
  return false;
}

const limiter = new AuthRateLimiter();
const handleAuthRoute = createAuthGateway({ backend, keys, localData, limiter, sendJson });

const proxy = proxyFactory.createProxyServer({
  target: backend,
  ws: true,
  changeOrigin: true,
  xfwd: true,
  proxyTimeout: 12000,
  timeout: 12000
});
proxy.on('proxyRes', (proxyRes, req) => {
  proxyRes.headers['x-content-type-options'] = 'nosniff';
  if (isAllowedOrigin(req)) {
    proxyRes.headers['access-control-allow-origin'] = req.headers.origin;
    proxyRes.headers['vary'] = proxyRes.headers['vary'] ? `${proxyRes.headers['vary']}, Origin` : 'Origin';
  } else {
    delete proxyRes.headers['access-control-allow-origin'];
  }
});
proxy.on('error', (_error, _req, endpoint) => {
  if (endpoint instanceof http.ServerResponse) {
    send(endpoint, 502, 'application/json; charset=utf-8', JSON.stringify({
      ok: false,
      code: 'AUTH_SERVER_UNREACHABLE',
      message: 'Máy chủ Nakama tạm thời chưa sẵn sàng.'
    }));
  } else {
    try { endpoint.destroy(); } catch {}
  }
});

let cachedBuildStamp = { value: '', checkedAt: 0 };
async function getWebBuildStamp() {
  const now = Date.now();
  if (cachedBuildStamp.value && now - cachedBuildStamp.checkedAt < 10_000) {
    return cachedBuildStamp.value;
  }
  let hash = 0;
  try {
    const buildDir = join(gameDir, 'Build');
    if (existsSync(buildDir)) {
      const files = (await readdir(buildDir)).sort();
      for (const name of files) {
        const st = await stat(join(buildDir, name)).catch(() => null);
        if (!st?.isFile()) continue;
        hash = (hash * 31 + st.size + Math.trunc(st.mtimeMs / 1000)) >>> 0;
      }
    }
  } catch {}
  const val = hash ? hash.toString(36) : String(Math.trunc(now / 1000));
  cachedBuildStamp = { value: val, checkedAt: now };
  return val;
}

async function serveGame(req, rawPathname, res) {
  let file = resolveSafeGameFile(gameDir, rawPathname);
  if (!file) {
    return send(res, 404, 'text/plain', 'Not found');
  }
  const acceptEnc = String(req.headers['accept-encoding'] || '');
  if (!existsSync(file) && file.endsWith('.gz') && acceptEnc.includes('br')) {
    const brAlt = file.slice(0, -3) + '.br';
    if (existsSync(brAlt)) file = brAlt;
  }
  const info = await stat(file).catch(() => null);
  if (!info?.isFile()) return send(res, 404, 'text/plain; charset=utf-8', 'Chưa có bản Unity Web tại Builds/LocalWeb.');

  const isHtml = file.endsWith('.html');
  const hasVersionQuery = String(req.url || '').includes('?v=');
  if (isHtml) {
    const stamp = await getWebBuildStamp();
    let html = await readFile(file, 'utf8');
    // Append synchronized ?v=<stamp> to every Unity Build asset so returning browsers & Cloudflare edge NEVER mix stale WASM/loader with fresh .data!
    html = html.replace(/(\.(?:loader\.js|data\.unityweb|framework\.js\.unityweb|wasm\.unityweb))(["'])/g, `$1?v=${stamp}$2`);
    const buf = Buffer.from(html, 'utf8');
    res.writeHead(200, {
      'Content-Type': 'text/html; charset=utf-8',
      'Content-Length': buf.length,
      'Cache-Control': 'no-store, no-cache, must-revalidate, no-transform',
      'X-Content-Type-Options': 'nosniff'
    });
    if (req.method === 'HEAD') return res.end();
    return res.end(buf);
  }

  const etag = `W/"${info.size.toString(16)}-${Math.trunc(info.mtimeMs).toString(16)}"`;
  const compression = extname(file);
  const encoding = { '.br': 'br', '.gz': 'gzip' }[compression];
  const cacheControl = hasVersionQuery
    ? 'public, max-age=31536000, immutable, no-transform'
    : 'no-cache, must-revalidate, no-transform';

  if (req.headers['if-none-match'] === etag) {
    res.writeHead(304, { ETag: etag, 'Cache-Control': cacheControl, 'X-Content-Type-Options': 'nosniff' });
    return res.end();
  }

  const type = contentTypes[encoding ? extname(file.slice(0, -compression.length)) : compression];
  res.writeHead(200, {
    'Content-Type': type ?? 'application/octet-stream',
    'Content-Length': info.size,
    'Cache-Control': cacheControl,
    'X-Content-Type-Options': 'nosniff',
    ETag: etag,
    ...(encoding ? { 'Content-Encoding': encoding, Vary: 'Accept-Encoding' } : {})
  });
  if (req.method === 'HEAD') return res.end();
  const stream = createReadStream(file);
  res.on('close', () => stream.destroy());
  stream.on('error', () => { try { res.destroy(); } catch {} }).pipe(res);
}

function readCappedBodyBuffer(req, maxBytes) {
  return new Promise((accept, reject) => {
    const chunks = [];
    let total = 0;
    let settled = false;
    req.on('data', chunk => {
      if (settled) return;
      total += chunk.length;
      if (total > maxBytes) {
        settled = true;
        req.pause();
        return reject(Object.assign(new Error('PAYLOAD_TOO_LARGE'), { statusCode: 413 }));
      }
      chunks.push(chunk);
    });
    req.on('end', () => {
      if (settled) return;
      settled = true;
      accept(Buffer.concat(chunks));
    });
    req.on('error', err => {
      if (settled) return;
      settled = true;
      reject(err);
    });
  });
}

function hasUnsafePathSequence(rawPathname) {
  return /%2f|%5c|%00|\.\.|\\|\0/i.test(rawPathname);
}

function safeEqualStr(a, b) {
  const ba = Buffer.from(String(a || ''), 'utf8');
  const bb = Buffer.from(String(b || ''), 'utf8');
  if (ba.length !== bb.length || ba.length === 0) return false;
  return timingSafeEqual(ba, bb);
}

try {
  let browserBundle = Buffer.alloc(0);
  let page = Buffer.alloc(0);
  if (!publicTunnel) {
    const { build } = await import('esbuild');
    const result = await build({
      entryPoints: [join(dir, 'client.js')], bundle: true,
      write: false, minify: true, target: 'safari15', platform: 'browser'
    });
    browserBundle = result.outputFiles[0].contents;
    page = await readFile(join(dir, 'index.html'));
  }
  if (!useExternalPg && pg) {
    if (!existsSync(join(pgDir, 'PG_VERSION'))) await pg.initialise();
    await pg.start();
    pgStarted = true;
  }
  await done(spawn(exe, ['migrate', 'up', '--config', nakamaYamlPath], { cwd: localData, stdio: 'inherit' }));
  processNakama = spawn(exe, ['--config', nakamaYamlPath], { cwd: localData, stdio: 'inherit' });
  processNakama.on('error', error => { console.error(error); void stop(1); });
  processNakama.on('exit', () => { if (!stopping) void stop(1); });

  let ready = false;
  for (let attempt = 0; attempt < 60 && !ready; attempt++) {
    ready = await fetch(backend + '/healthcheck').then(res => res.ok).catch(() => false);
    if (!ready) await delay(250);
  }
  if (!ready) throw new Error('Nakama health check failed.');

  for (const host of interfaces) {
    const server = http.createServer(async (req, res) => {
      if (!isLocal(req)) return send(res, 403, 'text/plain', 'LAN only');

      const corsHeaders = isAllowedOrigin(req)
        ? { 'Access-Control-Allow-Origin': req.headers.origin, Vary: 'Origin' }
        : {};

      if (req.method === 'OPTIONS') {
        if (req.headers.origin && !isAllowedOrigin(req)) {
          return send(res, 403, 'text/plain', 'Forbidden origin');
        }
        res.writeHead(204, {
          ...corsHeaders,
          'Access-Control-Allow-Methods': 'GET, HEAD, POST, PUT, DELETE, OPTIONS',
          'Access-Control-Allow-Headers': 'Authorization, Content-Type',
          'Access-Control-Max-Age': '600'
        });
        return res.end();
      }

      try {
        const parsedUrl = new URL(req.url, 'http://localhost');
        const rawPathname = parsedUrl.pathname;

        // Loopback-only graceful shutdown hook for control-console & Start-PublicHost.ps1
        if (rawPathname === '/internal/shutdown' && req.method === 'POST') {
          if (!isLoopbackAddr(req.socket.remoteAddress) || !safeEqualStr(req.headers['x-runtime-key'], keys.runtime)) {
            return send(res, 403, 'text/plain', 'Forbidden');
          }
          sendJson(res, 200, { ok: true, message: 'Shutting down gracefully...' });
          setTimeout(() => void stop(0), 60);
          return;
        }

        // Static Unity WebGL bundle (strict canonical path guard — runs before generic decode)
        if (rawPathname === '/favicon.ico' && (req.method === 'GET' || req.method === 'HEAD')) {
          const fav = join(gameDir, 'icon-192.png');
          if (existsSync(fav)) return await serveGame(req, '/game/icon-192.png', res);
          res.writeHead(204);
          return res.end();
        }
        if (rawPathname === '/game' && (req.method === 'GET' || req.method === 'HEAD')) {
          res.writeHead(302, { Location: '/game/' });
          return res.end();
        }
        if (rawPathname.startsWith('/game/')) {
          if (req.method !== 'GET' && req.method !== 'HEAD') return send(res, 405, 'text/plain', 'Method not allowed');
          return await serveGame(req, rawPathname, res);
        }

        // Block any path traversal or encoded separators on API routes
        if (hasUnsafePathSequence(rawPathname)) {
          return send(res, 400, 'text/plain', 'Invalid path');
        }
        const path = decodeURIComponent(rawPathname);
        const clientIp = getClientIp(req);

        // Structured Auth Gateway (/api/auth/*)
        if (path.startsWith('/api/auth/')) {
          return await handleAuthRoute(req, res, path, clientIp, corsHeaders);
        }

        // General per-IP rate limit + body cap for proxied Nakama API routes
        let proxyOpts = undefined;
        if (path.startsWith('/v2/')) {
          const pathLo = path.toLowerCase();
          const apiLim = limiter.allowRequest(`v2:${clientIp}`, 240, 60_000);
          if (!apiLim.allowed) {
            return sendJson(res, 429, { ok: false, code: 'RATE_LIMITED', message: 'Quá nhiều yêu cầu, vui lòng chờ giây lát.', retryAfterSec: apiLim.retryAfterSec }, corsHeaders);
          }
          const contentLen = Number(req.headers['content-length'] || 0);
          const maxLen = pathLo === '/v2/rpc/rpc_save_cloud_slots' ? 524288 : 32768;
          if (contentLen > maxLen) {
            return sendJson(res, 413, { ok: false, code: 'PAYLOAD_TOO_LARGE', message: 'Gói dữ liệu vượt quá giới hạn cho phép.' }, corsHeaders);
          }
          // NEVER allow public clients to call server-only rpc_internal_* endpoints (case-insensitive)
          if (pathLo.startsWith('/v2/rpc/rpc_internal_')) {
            return sendJson(res, 403, { ok: false, code: 'FORBIDDEN', message: 'Truy cập bị từ chối.' }, corsHeaders);
          }
          // Block raw /v2/storage completely (eliminates DB bloat DoS & storage scraping)
          if (pathLo.startsWith('/v2/storage')) {
            return sendJson(res, 403, { ok: false, code: 'FORBIDDEN', message: 'Truy cập trực tiếp storage đã bị tắt.' }, corsHeaders);
          }
          // Enforce body size cap even on Transfer-Encoding: chunked uploads (e.g. Cloudflare HTTP/2 -> HTTP/1.1)
          if (req.headers['transfer-encoding'] && (req.method === 'POST' || req.method === 'PUT')) {
            try {
              const buf = await readCappedBodyBuffer(req, maxLen);
              delete req.headers['transfer-encoding'];
              req.headers['content-length'] = String(buf.length);
              proxyOpts = { buffer: Readable.from([buf]) };
            } catch (e) {
              if (e?.statusCode === 413) {
                return sendJson(res, 413, { ok: false, code: 'PAYLOAD_TOO_LARGE', message: 'Gói dữ liệu vượt quá giới hạn cho phép.' }, corsHeaders);
              }
              return sendJson(res, 400, { ok: false, code: 'INVALID_BODY', message: 'Gói dữ liệu không hợp lệ.' }, corsHeaders);
            }
          }
        }

        if ((path === '/v2/account/authenticate/device' ||
             path === '/v2/account/authenticate/email' ||
             path === '/v2/account/authenticate/custom' ||
             path === '/v2/account/link/custom' ||
             path === '/v2/account/link/email' ||
             path === '/v2/account/unlink/device' ||
             path === '/v2/account/session/refresh' ||
             path === '/v2/session/logout') && req.method === 'POST') {
          const authLim = limiter.allowRequest(`v2-auth:${clientIp}`, 30, 60_000);
          if (!authLim.allowed) {
            return sendJson(res, 429, { ok: false, code: 'AUTH_RATE_LIMITED', retryAfterSec: authLim.retryAfterSec }, corsHeaders);
          }
          return proxy.web(req, res, proxyOpts);
        }
        if (path === '/v2/account' && (req.method === 'GET' || req.method === 'PUT')) return proxy.web(req, res, proxyOpts);
        // Leaderboards are READ-ONLY over REST (authoritative writes go strictly through rpc_submit_leaderboards)
        if (path.startsWith('/v2/leaderboard/') && req.method === 'GET') return proxy.web(req, res, proxyOpts);
        if (path.startsWith('/v2/friend') && (req.method === 'GET' || req.method === 'POST' || req.method === 'DELETE')) return proxy.web(req, res, proxyOpts);
        if (path.startsWith('/v2/rpc/') && (req.method === 'POST' || (!publicTunnel && req.method === 'GET'))) return proxy.web(req, res, proxyOpts);
        if (!publicTunnel && path.startsWith('/v2/channel/') && (req.method === 'GET' || req.method === 'POST')) return proxy.web(req, res, proxyOpts);

        if (req.method !== 'GET' && req.method !== 'HEAD') return send(res, 405, 'text/plain', 'Method not allowed');
        if (!publicTunnel && path === '/') return req.method === 'HEAD' ? (res.writeHead(200, { 'Content-Type': contentTypes['.html'] }), res.end()) : send(res, 200, contentTypes['.html'], page);
        if (!publicTunnel && path === '/client.js') return req.method === 'HEAD' ? (res.writeHead(200, { 'Content-Type': contentTypes['.js'] }), res.end()) : send(res, 200, contentTypes['.js'], browserBundle);
        if (path === '/api/config') return req.method === 'HEAD' ? (res.writeHead(200, { 'Content-Type': contentTypes['.json'] }), res.end()) : send(res, 200, contentTypes['.json'], JSON.stringify({ key: keys.api }), corsHeaders);
        if (path === '/healthcheck') return proxy.web(req, res);
        return send(res, 404, 'text/plain', 'Not found');
      } catch {
        return send(res, 400, 'text/plain', 'Invalid request');
      }
    });
    server.requestTimeout = 20000;
    server.headersTimeout = 10000;
    server.on('connection', socket => {
      liveSockets.add(socket);
      socket.on('close', () => liveSockets.delete(socket));
    });
    server.on('upgrade', (req, socket, head) => {
      if (!publicTunnel && isLocal(req) && req.url.startsWith('/ws?') && isAllowedOrigin(req)) {
        proxy.ws(req, socket, head);
      } else {
        socket.destroy();
      }
    });
    servers.push(server);
    await new Promise((accept, reject) => {
      server.once('error', reject);
      server.listen(ports.web, host, accept);
    });
    console.log('Local test: http://' + host + ':' + ports.web + '/');
  }
} catch (error) {
  console.error(error);
  await stop(1);
}
