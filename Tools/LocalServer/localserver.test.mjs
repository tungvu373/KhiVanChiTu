import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import net from 'node:net';
import path from 'node:path';
import os from 'node:os';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import {
  AuthRateLimiter,
  computeLegacyCustomAuthId,
  resolveSafeGameFile,
  validateEmail,
  validatePassword,
  validateUsername
} from './auth-gateway.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const REPO_ROOT = path.resolve(__dirname, '..', '..');
const LIVE_LOCAL_DATA = path.join(process.env.LOCALAPPDATA || path.join(os.homedir(), 'AppData', 'Local'), 'KhiVanChiTu', 'LocalServer');
const NAKAMA_EXE = path.join(LIVE_LOCAL_DATA, 'nakama.exe');

function extractCSharpArray(source, fieldName) {
  const re = new RegExp(`${fieldName}[\\s\\S]*?\\{([\\s\\S]*?)\\};`);
  const m = source.match(re);
  assert.ok(m, `Missing C# array/set ${fieldName}`);
  return [...m[1].matchAll(/"([^"]+)"/g)].map(x => x[1].toLowerCase());
}

function extractLuaArray(source, tableName) {
  const re = new RegExp(`local\\s+${tableName}\\s*=\\s*\\{([\\s\\S]*?)\\}`);
  const m = source.match(re);
  assert.ok(m, `Missing Lua table ${tableName}`);
  return [...m[1].matchAll(/"([^"]+)"/g)].map(x => x[1].toLowerCase());
}

function getFreePort() {
  return new Promise((resolve, reject) => {
    const srv = net.createServer();
    srv.listen(0, '127.0.0.1', () => {
      const { port } = srv.address();
      srv.close(() => resolve(port));
    });
    srv.on('error', reject);
  });
}

test('C# RemakeTextSanitizer and Nakama Lua dictionaries stay 100% in sync', () => {
  const cs = fs.readFileSync(path.join(REPO_ROOT, 'Assets', '_Game', 'Scripts', 'Core', 'RemakeTextSanitizer.cs'), 'utf8');
  const lua = fs.readFileSync(path.join(__dirname, 'nakama-modules', 'khivanchitu.lua'), 'utf8');

  assert.deepEqual(new Set(extractCSharpArray(cs, 'ExactBadWords')), new Set(extractLuaArray(lua, 'BAD_WORDS_EXACT')));
  assert.deepEqual(new Set(extractCSharpArray(cs, 'AccentedVnBadWords')), new Set(extractLuaArray(lua, 'BAD_WORDS_VN_ACCENTED')));
  assert.deepEqual(new Set(extractCSharpArray(cs, 'CompactBadPhrases')), new Set(extractLuaArray(lua, 'BAD_PHRASES_COMPACT')));
  assert.deepEqual(new Set(extractCSharpArray(cs, 'ReservedSystemPrefixes')), new Set(extractLuaArray(lua, 'RESERVED_NAMES')));
});

test('Windows /game/ path guard blocks Win32 extended paths, UNC, cross-drive, and traversal', () => {
  const gameDir = path.join(REPO_ROOT, 'Builds', 'LocalWeb');
  const blockedUrls = [
    '/game/../../package.json',
    '/game/%5c%5c%3f%5cC:%5cWindows%5cwin.ini',
    '/game/%5c%5c.%5cC:%5cUsers',
    '/game/%5c%5cevilhost%5cshare%5csecret',
    '/game/D:/secrets.txt',
    '/game/C:/Windows/win.ini',
    '/game/Build/..%2f..%2fkeys.json',
    '/game/index.html%00.png'
  ];
  for (const u of blockedUrls) {
    assert.equal(resolveSafeGameFile(gameDir, u), null, `Expected path guard to block: ${u}`);
  }
  const okFile = resolveSafeGameFile(gameDir, '/game/index.html');
  assert.ok(okFile && okFile.toLowerCase().endsWith(path.join('localweb', 'index.html')));
});

test('Auth validation matrix emits exact structured error codes & fields', () => {
  assert.equal(validateUsername('').err.code, 'AUTH_USERNAME_EMPTY');
  assert.equal(validateUsername('ab').err.code, 'AUTH_USERNAME_LENGTH');
  assert.equal(validateUsername('a'.repeat(21)).err.code, 'AUTH_USERNAME_LENGTH');
  assert.equal(validateUsername('user.dot').err.code, 'AUTH_USERNAME_INVALID_CHARS');
  assert.equal(validateUsername('tên_việt').err.code, 'AUTH_USERNAME_INVALID_CHARS');
  assert.equal(validateUsername('admin_pro').err.code, 'AUTH_USERNAME_RESERVED');
  assert.equal(validateUsername('d\u200Bm_test').err.code, 'AUTH_USERNAME_PROFANITY');
  assert.equal(validateUsername('thanh_van99').ok, true);
  // Ensure whole-word accented Vietnamese profanity check does not false-positive on everyday Vietnamese words
  const luaSrc = fs.readFileSync(path.join(__dirname, 'nakama-modules', 'khivanchitu.lua'), 'utf8');
  assert.ok(luaSrc.includes('string.gmatch(vn_spaced, "%S+")'), 'Lua profanity check must match accented words on whole tokens');
  assert.match(luaSrc, /MAX_SLOT_BYTES\s*=\s*131072/, 'Lua MAX_SLOT_BYTES must be raised to 128KB');

  assert.equal(validateEmail('').err.code, 'AUTH_EMAIL_EMPTY');
  assert.equal(validateEmail('not-an-email').err.code, 'AUTH_EMAIL_INVALID');
  assert.equal(validateEmail('fake@kvct.local').err.code, 'AUTH_EMAIL_INVALID');
  assert.equal(validateEmail('Player@Gmail.com').value, 'player@gmail.com');

  assert.equal(validatePassword('').err.code, 'AUTH_PASSWORD_EMPTY');
  assert.equal(validatePassword('12345').err.code, 'AUTH_PASSWORD_LENGTH');
  assert.equal(validatePassword('      ').err.code, 'AUTH_PASSWORD_INVALID');
  assert.equal(validatePassword('123456').err.code, 'AUTH_PASSWORD_TOO_WEAK');
  assert.equal(validatePassword('thanh_van99', { username: 'thanh_van99' }).err.code, 'AUTH_PASSWORD_TOO_WEAK');
  assert.equal(validatePassword('KiemDao#2026', { username: 'thanh_van99', confirmPassword: 'wrong' }).err.code, 'AUTH_PASSWORD_MISMATCH');
  assert.equal(validatePassword('KiemDao#2026', { username: 'thanh_van99', confirmPassword: 'KiemDao#2026' }).ok, true);
});

test('Isolated LocalServer + Nakama v3 end-to-end (Auth, Email/OTP, Legacy Upgrade, Guest Unlink, 5-Layer Cloud, Security)', { timeout: 90000 }, async (t) => {
  if (!fs.existsSync(NAKAMA_EXE)) {
    t.skip('nakama.exe is not installed in LOCALAPPDATA yet');
    return;
  }

  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'kvct-test-'));
  const webPort = await getFreePort();
  const pgPort = await getFreePort();
  // Ensure socket (P, P-1) and console (P+10, P+7) ports never collide with each other or live 7348-7351
  const nakamaPort = 17450 + Math.floor(Math.random() * 1000);
  const nakamaConsolePort = nakamaPort + 10;
  const BASE_URL = `http://127.0.0.1:${webPort}`;

  const srv = spawn(process.execPath, ['server.mjs'], {
    cwd: __dirname,
    env: {
      ...process.env,
      KHIVANTU_DATA_DIR: tmpDir,
      KHIVANTU_NAKAMA_EXE: NAKAMA_EXE,
      KHIVANTU_WEB_PORT: String(webPort),
      KHIVANTU_PG_PORT: String(pgPort),
      KHIVANTU_NAKAMA_PORT: String(nakamaPort),
      KHIVANTU_NAKAMA_CONSOLE_PORT: String(nakamaConsolePort),
      KHIVANTU_LOOPBACK_ONLY: '1'
    },
    stdio: ['ignore', 'pipe', 'pipe'],
    windowsHide: true
  });
  let outLogs = '';
  let errLogs = '';
  srv.stdout.on('data', d => { outLogs += d.toString('utf8'); });
  srv.stderr.on('data', d => { errLogs += d.toString('utf8'); });

  t.after(async () => {
    try {
      const keysFile = path.join(tmpDir, 'keys.json');
      if (fs.existsSync(keysFile) && srv.exitCode === null) {
        const k = JSON.parse(fs.readFileSync(keysFile, 'utf8'));
        await fetch(`${BASE_URL}/internal/shutdown`, {
          method: 'POST',
          headers: { 'X-Runtime-Key': k.runtime },
          signal: AbortSignal.timeout(3000)
        }).catch(() => {});
        await new Promise(resolve => {
          const tm = setTimeout(resolve, 4000);
          srv.once('exit', () => { clearTimeout(tm); resolve(); });
        });
      }
    } catch {}
    if (srv.exitCode === null) {
      try { srv.kill(); } catch {}
    }
    try { fs.rmSync(tmpDir, { recursive: true, force: true }); } catch {}
  });

  let ready = false;
  for (let i = 0; i < 80; i++) {
    if (srv.exitCode !== null) break;
    ready = await fetch(`${BASE_URL}/healthcheck`).then(r => r.ok).catch(() => false);
    if (ready) break;
    await new Promise(r => setTimeout(r, 400));
  }
  assert.equal(ready, true, `Isolated server.mjs failed to become healthy:\nSTDOUT:\n${outLogs}\nSTDERR:\n${errLogs}`);

  const { key: serverKey } = await fetch(`${BASE_URL}/api/config`).then(r => r.json());
  const basicAuth = 'Basic ' + Buffer.from(`${serverKey}:`).toString('base64');

  async function postJson(p, body, token) {
    const r = await fetch(`${BASE_URL}${p}`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        ...(token ? { Authorization: `Bearer ${token}` } : {})
      },
      body: JSON.stringify(body)
    });
    const json = await r.json().catch(() => ({}));
    return { status: r.status, json };
  }

  async function rpc(token, id, payload) {
    const r = await fetch(`${BASE_URL}/v2/rpc/${id}`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' },
      body: JSON.stringify(JSON.stringify(payload))
    });
    const text = await r.text();
    let parsed = null;
    try {
      const env = JSON.parse(text);
      parsed = typeof env.payload === 'string' ? JSON.parse(env.payload) : env;
    } catch {}
    return { status: r.status, body: parsed };
  }

  // 1. Security checks: Path traversal, raw /v2/storage, direct leaderboard POST, rpc_internal_* blocked, strict CORS
  assert.equal((await fetch(`${BASE_URL}/game/%5c%5c%3f%5cC:%5cWindows%5cwin.ini`)).status, 404);
  assert.equal((await fetch(`${BASE_URL}/v2/storage/khivan_social/world_chat`)).status, 403);
  assert.equal((await fetch(`${BASE_URL}/v2/rpc/rpc_internal_resolve_login`, { method: 'POST', body: '{}' })).status, 403);
  assert.equal((await fetch(`${BASE_URL}/v2/leaderboard/luc_chien`, { method: 'POST', body: '{}' })).status, 405);
  const badCors = await fetch(`${BASE_URL}/api/config`, { method: 'OPTIONS', headers: { Origin: 'https://evil.example' } });
  assert.equal(badCors.status, 403);

  // 2. Auth Register + Duplicate checks + Login (username & email) + Wrong Password + Progressive Lockout
  const badReg = await postJson('/api/auth/register', { username: 'admin99', email: 'a@b.com', password: 'Strong#1', confirmPassword: 'Strong#1' });
  assert.equal(badReg.status, 400);
  assert.equal(badReg.json.code, 'AUTH_USERNAME_RESERVED');
  assert.equal(badReg.json.field, 'username');

  const reg1 = await postJson('/api/auth/register', {
    username: 'kiem_tu_01',
    email: 'kiemtu01@example.com',
    password: 'StrongPassword#1',
    confirmPassword: 'StrongPassword#1'
  });
  assert.equal(reg1.status, 200);
  assert.equal(reg1.json.ok, true);
  assert.ok(reg1.json.token);
  assert.ok(reg1.json.recoveryCode.startsWith('KVCT-'));

  const dupEmail = await postJson('/api/auth/register', {
    username: 'kiem_tu_02',
    email: 'kiemtu01@example.com',
    password: 'StrongPassword#2',
    confirmPassword: 'StrongPassword#2'
  });
  assert.equal(dupEmail.status, 409);
  assert.equal(dupEmail.json.code, 'AUTH_EMAIL_TAKEN');

  // Login by Email works
  const loginByEmail = await postJson('/api/auth/login', { identifier: 'kiemtu01@example.com', password: 'StrongPassword#1' });
  assert.equal(loginByEmail.status, 200);
  assert.equal(loginByEmail.json.username, 'kiem_tu_01');

  // Unknown account returns AUTH_ACCOUNT_NOT_FOUND
  const unknownAcc = await postJson('/api/auth/login', { identifier: 'khongtontai99', password: 'StrongPassword#1' });
  assert.equal(unknownAcc.status, 401);
  assert.equal(unknownAcc.json.code, 'AUTH_ACCOUNT_NOT_FOUND');

  // Wrong password returns AUTH_WRONG_PASSWORD with remainingAttempts
  const wrongPw = await postJson('/api/auth/login', { identifier: 'kiem_tu_01', password: 'WrongPassword#9' });
  assert.equal(wrongPw.status, 401);
  assert.equal(wrongPw.json.code, 'AUTH_WRONG_PASSWORD');
  assert.ok(wrongPw.json.remainingAttempts >= 1);

  // 3. Forgot Password (GM fallback OTP saved on disk, NOT leaked in HTTP response) + Reset via OTP
  const forgotRes = await postJson('/api/auth/forgot', { identifier: 'kiem_tu_01' });
  assert.equal(forgotRes.status, 200);
  assert.equal(forgotRes.json.ok, true);
  assert.equal(forgotRes.json.otp, undefined, 'OTP must NEVER be returned to HTTP client!');
  const pendingResets = JSON.parse(fs.readFileSync(path.join(tmpDir, 'pending_resets.json'), 'utf8'));
  const issuedOtp = pendingResets.find(x => x.username === 'kiem_tu_01')?.otp;
  assert.match(issuedOtp, /^\d{6}$/);

  const resetRes = await postJson('/api/auth/reset', {
    identifier: 'kiem_tu_01',
    code: issuedOtp,
    newPassword: 'ResetPassword#2',
    confirmPassword: 'ResetPassword#2'
  });
  assert.equal(resetRes.status, 200);
  assert.equal(resetRes.json.ok, true);

  // Old password rejected, new password succeeds
  assert.equal((await postJson('/api/auth/login', { identifier: 'kiem_tu_01', password: 'StrongPassword#1' })).status, 401);
  const relogin = await postJson('/api/auth/login', { identifier: 'kiem_tu_01', password: 'ResetPassword#2' });
  assert.equal(relogin.status, 200);

  // Reset via One-Time Recovery Backup Code
  const recReset = await postJson('/api/auth/reset', {
    identifier: 'kiem_tu_01',
    code: reg1.json.recoveryCode,
    newPassword: 'FinalPassword#3',
    confirmPassword: 'FinalPassword#3'
  });
  assert.equal(recReset.status, 200);
  // Re-using recovery code must fail
  assert.equal((await postJson('/api/auth/reset', {
    identifier: 'kiem_tu_01',
    code: reg1.json.recoveryCode,
    newPassword: 'FinalPassword#4',
    confirmPassword: 'FinalPassword#4'
  })).status, 400);

  const freshLogin = await postJson('/api/auth/login', { identifier: 'kiem_tu_01', password: 'FinalPassword#3' });
  assert.equal(freshLogin.status, 200);
  const tokA = freshLogin.json.token;

  // 4. Legacy SHA-256 custom_id account seamlessly auto-upgrades on /api/auth/login!
  const legacyUser = 'legacy_tu_si';
  const legacyPass = 'OldPass#123';
  const legacyCid = computeLegacyCustomAuthId(legacyUser, legacyPass);
  const legCreate = await fetch(`${BASE_URL}/v2/account/authenticate/custom?create=true&username=${legacyUser}`, {
    method: 'POST',
    headers: { Authorization: basicAuth, 'Content-Type': 'application/json' },
    body: JSON.stringify({ id: legacyCid })
  });
  assert.equal(legCreate.status, 200);
  const legUpgradeLogin = await postJson('/api/auth/login', { identifier: legacyUser, password: legacyPass });
  assert.equal(legUpgradeLogin.status, 200);
  assert.equal(legUpgradeLogin.json.upgradedLegacy, true);
  // Subsequent login uses bcrypt email seamlessly
  const legSecondLogin = await postJson('/api/auth/login', { identifier: legacyUser, password: legacyPass });
  assert.equal(legSecondLogin.status, 200);
  assert.equal(legSecondLogin.json.upgradedLegacy, false);

  // 5. Guest Link unlinks device ID so Guest login NEVER hijacks linked account!
  const guestDevId = `kvct-guest-dev-${Date.now()}`;
  const guestAuth = await fetch(`${BASE_URL}/v2/account/authenticate/device?create=true`, {
    method: 'POST',
    headers: { Authorization: basicAuth, 'Content-Type': 'application/json' },
    body: JSON.stringify({ id: guestDevId })
  }).then(r => r.json());
  const guestAccBefore = await fetch(`${BASE_URL}/v2/account`, { headers: { Authorization: `Bearer ${guestAuth.token}` } }).then(r => r.json());
  const linkRes = await postJson('/api/auth/link-guest', {
    username: 'linked_guest_1',
    email: 'linked1@example.com',
    password: 'LinkedPass#1',
    confirmPassword: 'LinkedPass#1',
    guestDeviceId: guestDevId
  }, guestAuth.token);
  assert.equal(linkRes.status, 200);
  // Logging in again with the same old guestDevId MUST create a brand-new userId, NOT the linked user!
  const guestAfter = await fetch(`${BASE_URL}/v2/account/authenticate/device?create=true`, {
    method: 'POST',
    headers: { Authorization: basicAuth, 'Content-Type': 'application/json' },
    body: JSON.stringify({ id: guestDevId })
  }).then(r => r.json());
  const guestAccAfter = await fetch(`${BASE_URL}/v2/account`, { headers: { Authorization: `Bearer ${guestAfter.token}` } }).then(r => r.json());
  assert.notEqual(guestAccAfter.user.id, guestAccBefore.user.id, 'Old guest device MUST NOT log back into linked account!');

  // 6. 5-Layer Cloud Save: Save v2, Anti-Wipe, OCC Conflict, Soft-Delete Trash & Restore, Rolling Backup
  const slot0Json = JSON.stringify({ schemaVersion: 8, hasCreatedCharacter: true, daoName: 'Thanh Van', realmIndex: 2, subStage: 5 });
  const save1 = await rpc(tokA, 'rpc_save_cloud_slots', {
    expectedCloudSeq: 0,
    deviceLabel: 'Chrome PC',
    activeSlot: 0,
    slots: [
      { rev: 1, deletedAtMs: 0, json: slot0Json },
      { rev: 0, deletedAtMs: 0, json: '' },
      { rev: 0, deletedAtMs: 0, json: '' }
    ]
  });
  assert.equal(save1.body.ok, true);
  assert.equal(save1.body.cloudSeq, 1);

  // Anti-Wipe: sending empty slot0 without deletedAtMs MUST be blocked!
  const wipeAttempt = await rpc(tokA, 'rpc_save_cloud_slots', {
    expectedCloudSeq: 1,
    deviceLabel: 'Fresh Safari',
    activeSlot: 0,
    slots: [
      { rev: 0, deletedAtMs: 0, json: '' },
      { rev: 0, deletedAtMs: 0, json: '' },
      { rev: 0, deletedAtMs: 0, json: '' }
    ]
  });
  assert.equal(wipeAttempt.body.ok, false);
  assert.equal(wipeAttempt.body.code, 'CLOUD_EMPTY_OVERWRITE_BLOCKED');

  // OCC Conflict: stale expectedCloudSeq=0 rejected!
  const stalePush = await rpc(tokA, 'rpc_save_cloud_slots', {
    expectedCloudSeq: 0,
    deviceLabel: 'Old Tab',
    activeSlot: 0,
    slots: [
      { rev: 1, deletedAtMs: 0, json: slot0Json },
      { rev: 0, deletedAtMs: 0, json: '' },
      { rev: 0, deletedAtMs: 0, json: '' }
    ]
  });
  assert.equal(stalePush.body.ok, false);
  assert.equal(stalePush.body.code, 'CLOUD_CONFLICT');
  assert.equal(stalePush.body.serverSeq, 1);

  // Explicit Delete archives into 7-Day Trash + creates Rolling Snapshot
  const delPush = await rpc(tokA, 'rpc_save_cloud_slots', {
    expectedCloudSeq: 1,
    deviceLabel: 'Chrome PC',
    activeSlot: 0,
    slots: [
      { rev: 2, deletedAtMs: Date.now(), json: '' },
      { rev: 0, deletedAtMs: 0, json: '' },
      { rev: 0, deletedAtMs: 0, json: '' }
    ]
  });
  assert.equal(delPush.body.ok, true);
  assert.equal(delPush.body.cloudSeq, 2);

  const backups = await rpc(tokA, 'rpc_list_cloud_backups', {});
  assert.equal(backups.body.ok, true);
  assert.ok(backups.body.snapshots.length >= 1, 'Should record before_delete snapshot');
  assert.equal(backups.body.deletedSlots.length, 1, 'Deleted slot should be in 7-day trash');

  const restoredTrash = await rpc(tokA, 'rpc_restore_deleted_slot', { trashId: backups.body.deletedSlots[0].id });
  assert.equal(restoredTrash.body.ok, true);
  assert.equal(restoredTrash.body.restoredSlotIndex, 0);

  // 7. Chat Security: block announce forgery, strip <tags>, block stranger DM
  const fakeAnnounce = await rpc(tokA, 'rpc_post_world_chat', { kind: 'announce', message: 'FAKE SYSTEM' });
  assert.equal(fakeAnnounce.body.ok, false);
  assert.equal(fakeAnnounce.body.error, 'forbidden_kind');

  const richChat = await rpc(tokA, 'rpc_post_world_chat', { kind: 'chat', message: 'Xin chao <size=500>ban</size>' });
  assert.equal(richChat.body.ok, true);
  assert.equal(richChat.body.cleanedMessage.includes('<'), false);

  // World chat sinceId short-circuit saves bandwidth when unchanged
  const chatFull = await rpc(tokA, 'rpc_get_world_chat', {});
  assert.equal(chatFull.body.ok, true);
  assert.ok(Array.isArray(chatFull.body.items) && chatFull.body.items.length >= 1);
  const tailId = chatFull.body.items[chatFull.body.items.length - 1].id;
  const chatUnchanged = await rpc(tokA, 'rpc_get_world_chat', { sinceId: tailId });
  assert.equal(chatUnchanged.body.ok, true);
  assert.equal(chatUnchanged.body.unchanged, true);

  // Single-pass UTF-8 Vietnamese folding blocks accented profanity & allows clean Vietnamese
  const badVn = await rpc(tokA, 'rpc_post_world_chat', { kind: 'chat', message: 'địt mẹ mày' });
  assert.equal(badVn.body.ok, false);

  const strangerDm = await rpc(tokA, 'rpc_post_dm', { targetUserId: guestAccAfter.user.id, message: 'Hello stranger' });
  assert.equal(strangerDm.body.ok, false);
  assert.equal(strangerDm.body.error, 'not_friends');

  // 8. Authoritative Leaderboard RPC works & clamps astronomical scores to saved slot ceiling
  const lbSub = await rpc(tokA, 'rpc_submit_leaderboards', {
    daoName: 'Thanh Van',
    realmIndex: 0,
    subStage: 5,
    powerScore: 999999999999,
    towerFloor: 5,
    totalKills: 100,
    alchemyLevel: 2
  });
  assert.equal(lbSub.body.ok, true);
  assert.equal(lbSub.body.power, 25000, 'Realm 0 power must be clamped to physical ceiling');

  // 8b. Server-authoritative Giftcode one-time claim RPC
  const gc1 = await rpc(tokA, 'rpc_redeem_giftcode', { code: 'KHIVANCHITU' });
  assert.equal(gc1.body.ok, true, 'First giftcode claim must succeed');
  const gc2 = await rpc(tokA, 'rpc_redeem_giftcode', { code: 'KHIVANCHITU' });
  assert.equal(gc2.body.ok, false, 'Duplicate giftcode claim must fail');
  assert.equal(gc2.body.error, 'already_redeemed');

  // 8c. PUT /v2/account blocks username changes & sanitizes display_name
  const putUser = await fetch(`${BASE_URL}/v2/account`, {
    method: 'PUT',
    headers: { Authorization: `Bearer ${tokA}`, 'Content-Type': 'application/json' },
    body: JSON.stringify({ username: 'admin', display_name: '<b>HackAdmin</b>' })
  });
  assert.equal(putUser.status, 403, 'PUT /v2/account must reject username change');
  const putBadName = await fetch(`${BASE_URL}/v2/account`, {
    method: 'PUT',
    headers: { Authorization: `Bearer ${tokA}`, 'Content-Type': 'application/json' },
    body: JSON.stringify({ display_name: 'GM_Admin' })
  });
  assert.equal(putBadName.status, 400, 'PUT /v2/account must reject reserved display_name');

  // 8d. rpc_register_account_meta blocks reserved/profane usernames
  const badMeta = await rpc(tokA, 'rpc_register_account_meta', { username: 'gm_owner' });
  assert.equal(badMeta.body.ok, false, 'rpc_register_account_meta must reject reserved names');

  // 9. Symmetric Friends DM (A adds B -> B accepts -> BOTH B->A & A->B succeed), Online/Offline Presence,
  //    Duel Invite Toggle, Strict 20s Pending Lock + 5s Post-Decline Cooldown Gap
  const accA = await fetch(`${BASE_URL}/v2/account`, { headers: { Authorization: `Bearer ${tokA}` } }).then(r => r.json());
  const uidA = accA.user.id;
  const uidB = guestAccAfter.user.id;
  const tokB = guestAfter.token;

  // Create a 3rd player C for concurrent duel lock / offline presence testing
  const authC = await fetch(`${BASE_URL}/v2/account/authenticate/device?create=true&username=duel_tester_c`, {
    method: 'POST',
    headers: { Authorization: basicAuth, 'Content-Type': 'application/json' },
    body: JSON.stringify({ id: 'dev-duel-tester-c-001' })
  }).then(r => r.json());
  const tokC = authC.token;
  const accC = await fetch(`${BASE_URL}/v2/account`, { headers: { Authorization: `Bearer ${tokC}` } }).then(r => r.json());
  const uidC = accC.user.id;

  // 9a. A adds B by username, B accepts A by userId -> BOTH B->A and A->B DM MUST succeed!
  const addRes = await fetch(`${BASE_URL}/v2/friend?usernames=${encodeURIComponent(guestAccAfter.user.username)}`, {
    method: 'POST', headers: { Authorization: `Bearer ${tokA}` }
  });
  assert.equal(addRes.status, 200, 'A add friend B must succeed');
  const accRes = await fetch(`${BASE_URL}/v2/friend?ids=${encodeURIComponent(uidA)}`, {
    method: 'POST', headers: { Authorization: `Bearer ${tokB}` }
  });
  assert.equal(accRes.status, 200, 'B accept friend A must succeed');

  const dmBA = await rpc(tokB, 'rpc_post_dm', { targetUserId: uidA, message: 'Chao dao huu A' });
  assert.equal(dmBA.body.ok, true, `B -> A DM after accept must succeed: ${JSON.stringify(dmBA.body)}`);
  await new Promise(r => setTimeout(r, 1600));
  const dmAB = await rpc(tokA, 'rpc_post_dm', { targetUserId: uidB, message: 'Chao dao huu B' });
  assert.equal(dmAB.body.ok, true, `A -> B DM after B accepts must ALSO succeed (symmetric mutual friend): ${JSON.stringify(dmAB.body)}`);

  // 9b. Online / Offline presence: ping A & B (online), leave C unpinged (offline)
  const pingA = await rpc(tokA, 'rpc_ping_presence', { force: true });
  assert.equal(pingA.body.ok, true);
  assert.equal(pingA.body.online, true);
  const pingB = await rpc(tokB, 'rpc_ping_presence', { force: true });
  assert.equal(pingB.body.ok, true);

  const batchPres = await rpc(tokA, 'rpc_get_public_profiles_batch', { userIds: [uidB, uidC] });
  assert.equal(batchPres.body.ok, true);
  const profB = batchPres.body.profiles.find(p => p.userId === uidB);
  const profC = batchPres.body.profiles.find(p => p.userId === uidC);
  assert.ok(profB && profB.online === true, 'Recently pinged friend B must report online: true');
  assert.ok(profC && profC.online === false, 'Unpinged user C must report online: false');

  // Inviting offline user C must be rejected cleanly with target_offline
  const duelOffline = await rpc(tokA, 'rpc_send_duel_invite', { targetUserId: uidC, challengerName: 'A', targetName: 'C' });
  assert.equal(duelOffline.body.ok, false);
  assert.equal(duelOffline.body.error, 'target_offline');

  // 9c. Duel Invite Toggle: B turns OFF invites -> A gets target_duel_disabled; B turns ON -> succeeds
  const prefOff = await rpc(tokB, 'rpc_set_duel_preference', { allowDuelInvites: false });
  assert.equal(prefOff.body.ok, true);
  assert.equal(prefOff.body.allowDuelInvites, false);

  const duelDisabled = await rpc(tokA, 'rpc_send_duel_invite', { targetUserId: uidB, challengerName: 'A', targetName: 'B' });
  assert.equal(duelDisabled.body.ok, false);
  assert.equal(duelDisabled.body.error, 'target_duel_disabled');

  const prefOn = await rpc(tokB, 'rpc_set_duel_preference', { allowDuelInvites: true });
  assert.equal(prefOn.body.ok, true);
  assert.equal(prefOn.body.allowDuelInvites, true);

  // 9d. Strict 20s pending lock + 5s post-decline cooldown gap
  await rpc(tokC, 'rpc_ping_presence', { force: true });
  // C sends duel invite to B -> succeeds!
  const invC = await rpc(tokC, 'rpc_send_duel_invite', { targetUserId: uidB, challengerName: 'C', targetName: 'B' });
  assert.equal(invC.body.ok, true, 'First invite to online enabled target B must succeed');
  assert.ok(invC.body.inviteId);

  // Mutual friend A tries to invite B while C's 20s invite is still pending -> MUST fail with target_busy!
  const invAWhileBusy = await rpc(tokA, 'rpc_send_duel_invite', { targetUserId: uidB, challengerName: 'A', targetName: 'B' });
  assert.equal(invAWhileBusy.body.ok, false, 'Even a mutual friend must be blocked while target already has a pending 20s duel invite');
  assert.equal(invAWhileBusy.body.error, 'target_busy');
  assert.ok(String(invAWhileBusy.body.message || '').includes('đối phương đang có lời mời tỷ thí từ người khác'));

  // B declines C's invite -> triggers 5s breathing gap before next invite can arrive!
  const decB = await rpc(tokB, 'rpc_respond_duel_invite', { inviteId: invC.body.inviteId, accept: false });
  assert.equal(decB.body.ok, true);
  assert.equal(decB.body.status, 'declined');

  const invADuringGap = await rpc(tokA, 'rpc_send_duel_invite', { targetUserId: uidB, challengerName: 'A', targetName: 'B' });
  assert.equal(invADuringGap.body.ok, false, 'Invites within 5s after decline must be blocked by target_cooldown_gap');
  assert.equal(invADuringGap.body.error, 'target_cooldown_gap');
});

test('AuthRateLimiter stays O(1) bounded under 20k unique spoofed IPs and isolates cross-IP login locks', () => {
  const lim = new AuthRateLimiter();
  const t0 = Date.now();
  for (let i = 0; i < 20000; i++) {
    lim.allowRequest(`flood:${i}`, 10, 60_000);
  }
  const elapsed = Date.now() - t0;
  assert.ok(elapsed < 500, `20k unique-IP rate hits took ${elapsed}ms (expected O(1) < 500ms)`);
  assert.ok(lim.ipBuckets.size <= 8000, `ipBuckets.size=${lim.ipBuckets.size} must stay capped <= 8000`);

  // Cross-IP lockout griefing immunity: 5 failed tries from attacker IP must NOT lock victim on different IP
  for (let i = 0; i < 6; i++) lim.recordLoginFailure('198.51.100.1', 'victim_player');
  const attackerLock = lim.checkLoginLock('198.51.100.1', 'victim_player');
  const victimLock = lim.checkLoginLock('203.0.113.55', 'victim_player');
  assert.equal(attackerLock.locked, true, 'Attacker IP must be locked');
  assert.equal(victimLock.locked, false, 'Legitimate player on different IP must NOT be locked by 5 tries');
});

test('AuthRateLimiter._prune evicts stale non-locked failState entries (no memory leak)', () => {
  const lim = new AuthRateLimiter();
  const staleAt = Date.now() - 2 * 3600_000;
  lim.failState.set('ip:1.1.1.1', { fails: 2, lockedUntil: 0, lastAt: staleAt });
  lim.failState.set('ip:2.2.2.2', { fails: 1, lockedUntil: 0, lastAt: Date.now() });
  lim._prune(lim.failState, 1);
  assert.equal(lim.failState.has('ip:1.1.1.1'), false, 'Stale non-locked entry must be pruned');
  assert.equal(lim.failState.has('ip:2.2.2.2'), true, 'Recent entry must remain');
});

test('Lua fold_vietnamese_ascii uses single-pass UTF-8 gsub table lookup and slots_v2 key', () => {
  const lua = fs.readFileSync(path.join(__dirname, 'nakama-modules', 'khivanchitu.lua'), 'utf8');
  assert.ok(lua.includes('string.gsub(out, "[\\194-\\244][\\128-\\191]+", VN_MAP)'), 'Expected single-pass UTF-8 Vietnamese folding');
  assert.equal(lua.includes('"slots_v3"'), false, 'Typo key slots_v3 must not exist in khivanchitu.lua');
});
