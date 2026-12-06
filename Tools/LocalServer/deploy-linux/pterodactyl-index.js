import { spawn } from 'node:child_process';
import { createWriteStream, existsSync } from 'node:fs';
import { chmod, mkdir, readdir, readFile, rename, rm, unlink, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import { Readable } from 'node:stream';
import { pipeline } from 'node:stream/promises';
import { setTimeout as delay } from 'node:timers/promises';

const ROOT = '/home/container';
const DATA_DIR = join(ROOT, 'data');
const BACKUP_DIR = join(DATA_DIR, 'backups');
const SERVER_ENTRY = join(ROOT, 'server', 'server.mjs');
const WEB_INDEX = join(ROOT, 'web', 'index.html');
const NAKAMA_BIN = join(DATA_DIR, 'nakama');
const CF_BIN = join(DATA_DIR, 'cloudflared');
const NAKAMA_VERSION = '3.42.0';
const WEB_PORT = process.env.KHIVANTU_WEB_PORT || '8080';

const arch = process.arch === 'arm64' ? 'arm64' : 'amd64';
console.log(`[KVCT-Boot] Node ${process.version} | platform=${process.platform} arch=${process.arch} (${arch}) | uid=${process.getuid?.() ?? 'n/a'}`);

async function loadEnvFile(path) {
  const out = {};
  if (!existsSync(path)) return out;
  const raw = await readFile(path, 'utf8');
  for (const line of raw.split(/\r?\n/)) {
    const trimmed = line.trim();
    if (!trimmed || trimmed.startsWith('#')) continue;
    const eq = trimmed.indexOf('=');
    if (eq <= 0) continue;
    out[trimmed.slice(0, eq).trim()] = trimmed.slice(eq + 1).trim();
  }
  return out;
}

function runCmd(cmd, args, opts = {}) {
  return new Promise((resolve, reject) => {
    const child = spawn(cmd, args, { stdio: 'inherit', ...opts });
    child.once('error', reject);
    child.once('close', code => code === 0 ? resolve() : reject(new Error(`${cmd} exited with code ${code}`)));
  });
}

async function downloadFile(url, destPath, label) {
  for (let attempt = 1; attempt <= 3; attempt++) {
    try {
      console.log(`[KVCT-Boot] Downloading ${label} (attempt ${attempt}/3)...`);
      const res = await fetch(url, { redirect: 'follow', signal: AbortSignal.timeout(60_000) });
      if (!res.ok || !res.body) throw new Error(`HTTP ${res.status}`);
      const out = createWriteStream(destPath);
      await pipeline(Readable.fromWeb(res.body), out);
      console.log(`[KVCT-Boot] Downloaded ${label}`);
      return;
    } catch (err) {
      await unlink(destPath).catch(() => {});
      if (attempt === 3) throw new Error(`Download failed for ${label}: ${err.message}`);
      console.log(`[KVCT-Boot] Download retry in 3s (${err.message})`);
      await delay(3000);
    }
  }
}

await mkdir(DATA_DIR, { recursive: true });
await mkdir(BACKUP_DIR, { recursive: true });
const envCfg = await loadEnvFile(join(ROOT, 'tunnel.env'));

// 1. One-time bundle download (server + fresh WebGL build)
if (!existsSync(SERVER_ENTRY) || !existsSync(WEB_INDEX)) {
  const bundleUrl = envCfg.BUNDLE_URL || process.env.BUNDLE_URL || '';
  if (!bundleUrl) throw new Error('Missing /home/container/web or /home/container/server and no BUNDLE_URL provided in tunnel.env');
  const tmpTar = join(ROOT, '.tmp_kvct_bundle.tar.gz');
  await downloadFile(bundleUrl, tmpTar, 'KhiVanChiTu WebGL+Server bundle');
  console.log('[KVCT-Boot] Extracting bundle into /home/container...');
  await runCmd('tar', ['-xzf', tmpTar, '-C', ROOT]);
  await unlink(tmpTar).catch(() => {});
  console.log('[KVCT-Boot] Bundle extracted successfully!');
}

// 1b. Optional WebGL-only update via WEB_UPDATE_URL (atomic staging swap; never touches /home/container/data/ DB!)
const webUpdateUrl = envCfg.WEB_UPDATE_URL || process.env.WEB_UPDATE_URL || '';
const webMarkerPath = join(DATA_DIR, '.web_update_marker');
if (webUpdateUrl) {
  const prevMarker = existsSync(webMarkerPath) ? (await readFile(webMarkerPath, 'utf8')).trim() : '';
  if (prevMarker !== webUpdateUrl) {
    const tmpWebTar = join(ROOT, '.tmp_kvct_web_update.tar.gz');
    const stagingDir = join(ROOT, '.tmp_kvct_web_staging');
    const webDir = join(ROOT, 'web');
    const prevWebDir = join(ROOT, '.tmp_kvct_web_prev');
    try {
      await downloadFile(webUpdateUrl, tmpWebTar, 'KhiVanChiTu WebGL Update');
      await rm(stagingDir, { recursive: true, force: true });
      await mkdir(stagingDir, { recursive: true });
      await runCmd('tar', ['-xzf', tmpWebTar, '-C', stagingDir]);
      const stagedWeb = existsSync(join(stagingDir, 'web', 'index.html'))
        ? join(stagingDir, 'web')
        : (existsSync(join(stagingDir, 'index.html')) ? stagingDir : null);
      if (!stagedWeb) throw new Error('Archive missing web/index.html');
      await rm(prevWebDir, { recursive: true, force: true });
      const hadExisting = existsSync(webDir);
      if (hadExisting) await rename(webDir, prevWebDir);
      try {
        await rename(stagedWeb, webDir);
      } catch (swapErr) {
        if (hadExisting && existsSync(prevWebDir) && !existsSync(webDir)) {
          await rename(prevWebDir, webDir).catch(() => {});
        }
        throw swapErr;
      }
      await rm(prevWebDir, { recursive: true, force: true });
      await rm(stagingDir, { recursive: true, force: true });
      await unlink(tmpWebTar).catch(() => {});
      await writeFile(webMarkerPath, webUpdateUrl, 'utf8');
      console.log('[KVCT-Boot] Web update applied atomically (DB untouched)!');
    } catch (err) {
      await rm(stagingDir, { recursive: true, force: true }).catch(() => {});
      await unlink(tmpWebTar).catch(() => {});
      console.error('[KVCT-Boot] Web update failed (existing /web preserved):', err.message);
    }
  }
}

// 2. Download Nakama Linux binary if missing
if (!existsSync(NAKAMA_BIN)) {
  const nkTar = join(DATA_DIR, 'nakama.tar.gz');
  const nkUrl = `https://github.com/heroiclabs/nakama/releases/download/v${NAKAMA_VERSION}/nakama-${NAKAMA_VERSION}-linux-${arch}.tar.gz`;
  await downloadFile(nkUrl, nkTar, `Nakama v${NAKAMA_VERSION} (${arch})`);
  await runCmd('tar', ['-xzf', nkTar, '-C', DATA_DIR, 'nakama']);
  await unlink(nkTar).catch(() => {});
  await chmod(NAKAMA_BIN, 0o755);
}

// 3. Download cloudflared Linux binary if missing
if (!existsSync(CF_BIN)) {
  const cfUrl = `https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-linux-${arch}`;
  await downloadFile(cfUrl, CF_BIN, `cloudflared (${arch})`);
  await chmod(CF_BIN, 0o755);
}

// 3b. Hydrate @embedded-postgres Linux shared-library symlinks (npm 11 allow-scripts skips postinstall)
const epBase = join(ROOT, 'node_modules', '@embedded-postgres');
if (existsSync(epBase)) {
  for (const d of await readdir(epBase)) {
    const hydrateScript = join(epBase, d, 'scripts', 'hydrate-symlinks.js');
    if (existsSync(hydrateScript)) {
      console.log(`[KVCT-Boot] Running ${d}/scripts/hydrate-symlinks.js...`);
      await runCmd(process.execPath, [hydrateScript], { cwd: join(epBase, d) }).catch(e => console.warn('[KVCT-Boot] hydrate warn:', e.message));
    }
  }
}

// 3c. Fix uid=997 missing from /etc/passwd on Pterodactyl (fixes Node os.userInfo + PostgreSQL initdb/postgres getpwuid)
const uidFixMjs = join(DATA_DIR, 'uidfix.mjs');
const uidFixSo = join(DATA_DIR, 'libuidfix.so');
const myUid = process.getuid ? process.getuid() : 997;
const myGid = process.getgid ? process.getgid() : 997;
await writeFile(uidFixMjs, `import os from 'node:os';
const orig = os.userInfo;
os.userInfo = (opts) => {
  try { return orig(opts); } catch {
    return { uid: ${myUid}, gid: ${myGid}, username: 'container', homedir: '/home/container', shell: '/bin/sh' };
  }
};
`, 'utf8');

if (!existsSync(uidFixSo)) {
  const uidFixC = join(DATA_DIR, 'uidfix.c');
  await writeFile(uidFixC, `#define _GNU_SOURCE
#include <dlfcn.h>
#include <pwd.h>
#include <string.h>
#include <unistd.h>
static struct passwd fake_pw = { "container", "x", ${myUid}, ${myGid}, "container", "/home/container", "/bin/sh" };
struct passwd *getpwuid(uid_t uid) {
  static struct passwd *(*real_fn)(uid_t) = NULL;
  if (!real_fn) real_fn = dlsym(RTLD_NEXT, "getpwuid");
  struct passwd *res = real_fn ? real_fn(uid) : NULL;
  if (res) return res;
  if (uid == (uid_t)${myUid}) return &fake_pw;
  return NULL;
}
int getpwuid_r(uid_t uid, struct passwd *pwd, char *buf, size_t buflen, struct passwd **result) {
  static int (*real_fn)(uid_t, struct passwd *, char *, size_t, struct passwd **) = NULL;
  if (!real_fn) real_fn = dlsym(RTLD_NEXT, "getpwuid_r");
  int rc = real_fn ? real_fn(uid, pwd, buf, buflen, result) : -1;
  if (rc == 0 && *result) return 0;
  if (uid == (uid_t)${myUid} && buflen >= 64) {
    char *p = buf;
    strcpy(p, "container"); pwd->pw_name = p; p += 10;
    strcpy(p, "x"); pwd->pw_passwd = p; p += 2;
    pwd->pw_uid = ${myUid}; pwd->pw_gid = ${myGid};
    pwd->pw_gecos = pwd->pw_name;
    strcpy(p, "/home/container"); pwd->pw_dir = p; p += 16;
    strcpy(p, "/bin/sh"); pwd->pw_shell = p;
    *result = pwd;
    return 0;
  }
  if (result) *result = NULL;
  return rc;
}
`, 'utf8');
  let compiled = false;
  for (const cc of ['gcc', 'cc', 'clang']) {
    try {
      await runCmd(cc, ['-shared', '-fPIC', '-O2', '-o', uidFixSo, uidFixC, '-ldl']);
      compiled = true;
      console.log(`[KVCT-Boot] Compiled ${uidFixSo} with ${cc}`);
      break;
    } catch {}
  }
  if (!compiled) console.log('[KVCT-Boot] No C compiler in container; using uidfix.mjs fallback');
}

const pgEnvExtra = {
  HOME: ROOT,
  USER: 'container',
  LOGNAME: 'container',
  LC_ALL: 'C.UTF-8',
  LANG: 'C.UTF-8',
  ...(existsSync(uidFixSo) ? { LD_PRELOAD: uidFixSo } : {})
};

let stopping = false;
const children = new Set();

function spawnSupervised(name, cmd, args, extraEnv = {}, onLine = null) {
  let child = null;
  let backoffMs = 4000;
  let startedAt = 0;
  const scheduleRestart = reason => {
    if (stopping) return;
    if (Date.now() - startedAt >= 60_000) backoffMs = 4000;
    const waitMs = backoffMs;
    backoffMs = Math.min(30_000, backoffMs * 2);
    console.log(`[KVCT-Boot] ${name} ${reason}, restarting in ${Math.round(waitMs / 1000)}s...`);
    setTimeout(start, waitMs);
  };
  const start = () => {
    if (stopping) return;
    startedAt = Date.now();
    console.log(`[KVCT-Boot] Starting ${name}...`);
    child = spawn(cmd, args, {
      cwd: name === 'gateway' ? join(ROOT, 'server') : ROOT,
      env: { ...process.env, ...extraEnv },
      stdio: onLine ? ['ignore', 'pipe', 'pipe'] : 'inherit'
    });
    children.add(child);
    let restarted = false;
    const onDown = reason => {
      if (restarted) return;
      restarted = true;
      children.delete(child);
      scheduleRestart(reason);
    };
    if (onLine) {
      const makeLineHandler = () => {
        let pending = '';
        return chunk => {
          const text = chunk.toString('utf8');
          process.stdout.write(`[${name}] ${text}`);
          pending += text;
          const parts = pending.split(/\r?\n/);
          pending = parts.pop() || '';
          for (const line of parts) onLine(line);
        };
      };
      child.stdout?.on('data', makeLineHandler());
      child.stderr?.on('data', makeLineHandler());
    }
    child.once('error', err => onDown(`spawn error (${err.message})`));
    child.once('exit', code => onDown(`exited (${code})`));
  };
  start();
}

for (const sig of ['SIGINT', 'SIGTERM']) {
  process.on(sig, () => {
    if (stopping) return;
    stopping = true;
    const waits = [];
    for (const c of children) {
      waits.push(new Promise(resolve => c.once('exit', resolve)));
      try { c.kill('SIGTERM'); } catch {}
    }
    Promise.race([Promise.allSettled(waits), delay(8000)]).then(() => process.exit(0));
  });
}

// 4. Start Gateway + Embedded PostgreSQL + Nakama
spawnSupervised('gateway', process.execPath, ['--import', uidFixMjs, SERVER_ENTRY], {
  KHIVANTU_DATA_DIR: DATA_DIR,
  KHIVANTU_GAME_DIR: join(ROOT, 'web'),
  KHIVANTU_NAKAMA_EXE: NAKAMA_BIN,
  KHIVANTU_WEB_PORT: WEB_PORT,
  KHIVANTU_LOOPBACK_ONLY: '1',
  KHIVANTU_PUBLIC_TUNNEL: '1',
  ...pgEnvExtra
});

// 5. Wait for local healthcheck
let healthy = false;
for (let i = 0; i < 90; i++) {
  healthy = await fetch(`http://127.0.0.1:${WEB_PORT}/healthcheck`).then(r => r.ok).catch(() => false);
  if (healthy) break;
  await delay(1000);
}
if (!healthy) {
  console.error('[KVCT-Boot] ERROR: Local gateway/Nakama healthcheck timed out after 90s!');
} else {
  console.log(`[KVCT-Boot] READY: Local Gateway + Nakama + PostgreSQL healthy on http://127.0.0.1:${WEB_PORT}`);
}

// 6. Start Cloudflare Tunnels (Named Tunnel if CF_TUNNEL_TOKEN set + optional Quick Tunnel for immediate play)
const cfToken = envCfg.CF_TUNNEL_TOKEN || process.env.CF_TUNNEL_TOKEN || '';
if (cfToken) {
  spawnSupervised('cf-named', CF_BIN, ['tunnel', '--no-autoupdate', 'run', '--token', cfToken]);
}
if ((envCfg.DISABLE_QUICK_TUNNEL || process.env.DISABLE_QUICK_TUNNEL) !== '1') {
  spawnSupervised('cf-quick', CF_BIN, ['tunnel', '--no-autoupdate', '--url', `http://127.0.0.1:${WEB_PORT}`], {}, line => {
    const m = line.match(/https:\/\/[a-zA-Z0-9-]+\.trycloudflare\.com/);
    if (m) console.log(`\n========================================\nLIVE_VPS_GAME_URL=${m[0]}/game/\n========================================\n`);
  });
}

// 7. Periodic 6-hour rolling PostgreSQL backup inside /home/container/data/backups
async function findPgDump() {
  const base = join(ROOT, 'node_modules', '@embedded-postgres');
  if (!existsSync(base)) return null;
  for (const d of await readdir(base)) {
    const candidate = join(base, d, 'native', 'bin', 'pg_dump');
    if (existsSync(candidate)) return candidate;
  }
  return null;
}

async function runBackupOnce() {
  try {
    const pgDump = await findPgDump();
    const keysPath = join(DATA_DIR, 'keys.json');
    if (!pgDump || !existsSync(keysPath)) return;
    const keys = JSON.parse(await readFile(keysPath, 'utf8'));
    const pgPort = String(process.env.KHIVANTU_PG_PORT || '55432');
    const stamp = new Date().toISOString().replace(/[-:T.]/g, '').slice(0, 15);
    const outFile = join(BACKUP_DIR, `kvct_${stamp}.sql`);
    const tmpFile = outFile + '.tmp';
    await runCmd(pgDump, ['-h', '127.0.0.1', '-p', pgPort, '-U', 'postgres', '-f', tmpFile, 'postgres'], {
      env: { ...process.env, ...pgEnvExtra, PGPASSWORD: keys.database }
    });
    await rename(tmpFile, outFile);
    const files = (await readdir(BACKUP_DIR)).filter(f => f.startsWith('kvct_') && f.endsWith('.sql')).sort().reverse();
    for (const old of files.slice(24)) await rm(join(BACKUP_DIR, old), { force: true }).catch(() => {});
    console.log(`[KVCT-Backup] Saved ${outFile}`);
  } catch (err) {
    console.error('[KVCT-Backup] Warning:', err.message);
  }
}

setInterval(() => { void runBackupOnce(); }, 6 * 60 * 60 * 1000);
setTimeout(() => { void runBackupOnce(); }, 3 * 60 * 1000);
