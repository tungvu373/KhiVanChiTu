import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const REPO_ROOT = path.resolve(__dirname, '..', '..');
const LOCAL_DATA = path.join(process.env.LOCALAPPDATA || path.join(os.homedir(), 'AppData', 'Local'), 'KhiVanChiTu', 'LocalServer');
const NAKAMA_EXE = path.join(LOCAL_DATA, 'nakama.exe');
const BASE_URL = 'http://127.0.0.1:8080';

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

test('C# RemakeTextSanitizer and Nakama Lua dictionaries stay 100% in sync', () => {
  const cs = fs.readFileSync(path.join(REPO_ROOT, 'Assets', '_Game', 'Scripts', 'Core', 'RemakeTextSanitizer.cs'), 'utf8');
  const lua = fs.readFileSync(path.join(__dirname, 'nakama-modules', 'khivanchitu.lua'), 'utf8');

  assert.deepEqual(new Set(extractCSharpArray(cs, 'ExactBadWords')), new Set(extractLuaArray(lua, 'BAD_WORDS_EXACT')));
  assert.deepEqual(new Set(extractCSharpArray(cs, 'AccentedVnBadWords')), new Set(extractLuaArray(lua, 'BAD_WORDS_VN_ACCENTED')));
  assert.deepEqual(new Set(extractCSharpArray(cs, 'CompactBadPhrases')), new Set(extractLuaArray(lua, 'BAD_PHRASES_COMPACT')));
  assert.deepEqual(new Set(extractCSharpArray(cs, 'ReservedSystemPrefixes')), new Set(extractLuaArray(lua, 'RESERVED_NAMES')));
});

test('Live LocalServer + Nakama RPCs (auth, privacy, OCC concurrency, name guard, gateway)', async (t) => {
  if (!fs.existsSync(NAKAMA_EXE)) {
    t.skip('nakama.exe is not installed in LOCALAPPDATA yet');
    return;
  }

  // Ensure 8080 isn't already held by an external stale instance before launching fresh code
  const alreadyUp = await fetch(`${BASE_URL}/healthcheck`).then(r => r.ok).catch(() => false);
  assert.equal(alreadyUp, false, 'Port 8080 is already in use; stop existing server before running tests');

  const srv = spawn(process.execPath, ['server.mjs'], {
    cwd: __dirname,
    env: { ...process.env },
    stdio: ['ignore', 'pipe', 'pipe'],
    windowsHide: true
  });

  t.after(async () => {
    if (srv.exitCode === null) {
      srv.kill('SIGTERM');
      await new Promise((resolve) => {
        const timer = setTimeout(() => { try { srv.kill(); } catch {} resolve(); }, 5000);
        srv.once('exit', () => { clearTimeout(timer); resolve(); });
      });
    }
  });

  let ready = false;
  for (let i = 0; i < 60; i++) {
    if (srv.exitCode !== null) break;
    ready = await fetch(`${BASE_URL}/healthcheck`).then(r => r.ok).catch(() => false);
    if (ready) break;
    await new Promise(r => setTimeout(r, 400));
  }
  assert.equal(ready, true, 'server.mjs failed to become healthy within 24s');

  const cfgRes = await fetch(`${BASE_URL}/api/config`);
  assert.equal(cfgRes.status, 200);
  const { key: serverKey } = await cfgRes.json();
  assert.ok(serverKey);
  const basicAuth = 'Basic ' + Buffer.from(`${serverKey}:`).toString('base64');

  // 1. Gateway security & CORS/HEAD checks
  const optRes = await fetch(`${BASE_URL}/v2/account/authenticate/device`, {
    method: 'OPTIONS',
    headers: { Origin: 'https://test.trycloudflare.com', 'Access-Control-Request-Headers': 'Authorization, Content-Type' }
  });
  assert.equal(optRes.status, 204);
  assert.equal(optRes.headers.get('access-control-allow-origin'), 'https://test.trycloudflare.com');

  const travRes = await fetch(`${BASE_URL}/game/../../package.json`);
  assert.ok(travRes.status === 404 || travRes.status === 400);

  if (fs.existsSync(path.join(REPO_ROOT, 'Builds', 'LocalWeb', 'Build', 'LocalWeb.wasm.gz'))) {
    const headWasm = await fetch(`${BASE_URL}/game/Build/LocalWeb.wasm.gz`, { method: 'HEAD' });
    assert.equal(headWasm.status, 200);
    assert.match(headWasm.headers.get('cache-control') || '', /no-transform/);
  }

  async function authDevice(suffix) {
    const r = await fetch(`${BASE_URL}/v2/account/authenticate/device?create=true`, {
      method: 'POST',
      headers: { Authorization: basicAuth, 'Content-Type': 'application/json' },
      body: JSON.stringify({ id: `qa-audit-${Date.now()}-${suffix}` })
    });
    assert.equal(r.status, 200);
    const j = await r.json();
    const acc = await fetch(`${BASE_URL}/v2/account`, { headers: { Authorization: `Bearer ${j.token}` } }).then(x => x.json());
    return { token: j.token, userId: acc.user.id };
  }

  async function rpc(token, id, payload) {
    const r = await fetch(`${BASE_URL}/v2/rpc/${id}`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' },
      body: JSON.stringify(JSON.stringify(payload))
    });
    assert.equal(r.status, 200, `RPC ${id} HTTP ${r.status}`);
    const env = await r.json();
    return JSON.parse(env.payload);
  }

  const [uA, uB, uC, uD] = await Promise.all([authDevice('a'), authDevice('b'), authDevice('c'), authDevice('d')]);
  const tag = String(Date.now()).slice(-6);

  // 2. checkOnly=true must NOT reserve username
  const uname = `audit${tag}`;
  const chk = await rpc(uA.token, 'rpc_register_account_meta', { username: uname, checkOnly: true });
  assert.equal(chk.ok, true);
  assert.equal(chk.available, true);
  const claimByB = await rpc(uB.token, 'rpc_register_account_meta', { username: uname });
  assert.equal(claimByB.ok, true, 'User B should still be able to claim username after User A checkOnly');

  // 3. Failed rename must NOT drop User A's previous DaoName
  const nameA = `KiemA${tag}`;
  const nameB = `KiemB${tag}`;
  assert.equal((await rpc(uA.token, 'rpc_claim_dao_name', { slotIndex: 0, daoName: nameA })).ok, true);
  assert.equal((await rpc(uB.token, 'rpc_claim_dao_name', { slotIndex: 0, daoName: nameB })).ok, true);
  const failedRename = await rpc(uA.token, 'rpc_claim_dao_name', { slotIndex: 0, daoName: nameB, previousDaoName: nameA });
  assert.equal(failedRename.ok, false);
  const stealOld = await rpc(uC.token, 'rpc_claim_dao_name', { slotIndex: 0, daoName: nameA });
  assert.equal(stealOld.ok, false, 'Old DaoName must remain protected after failed rename');

  // 4. Private DMs must have permission_read=0 (unreadable via /v2/storage by third party) & sanitize sender
  const dmRes = await rpc(uA.token, 'rpc_post_dm', { targetUserId: uB.userId, daoName: 'dm', message: 'Xin chao dao huu' });
  assert.equal(dmRes.ok, true);
  assert.equal(dmRes.items[dmRes.items.length - 1].fromName, 'Đạo Hữu');
  const dmKey = uA.userId < uB.userId ? `dm_${uA.userId}_${uB.userId}` : `dm_${uB.userId}_${uA.userId}`;
  const snoopRes = await fetch(`${BASE_URL}/v2/storage/khivan_social/${dmKey}`, {
    headers: { Authorization: `Bearer ${uC.token}` }
  });
  const snoopJson = snoopRes.ok ? await snoopRes.json() : { objects: [] };
  assert.equal((snoopJson.objects || []).length, 0, 'Third user must NOT be able to read private DM via /v2/storage');

  // 5. Concurrent OCC: 3 Ho Phap assists + 3 World Chat posts in parallel without lost updates
  const assistResults = await Promise.all([
    rpc(uB.token, 'rpc_assist_hophap', { targetUserId: uA.userId }),
    rpc(uC.token, 'rpc_assist_hophap', { targetUserId: uA.userId }),
    rpc(uD.token, 'rpc_assist_hophap', { targetUserId: uA.userId })
  ]);
  for (const ar of assistResults) assert.equal(ar.ok, true);
  const hpState = await rpc(uA.token, 'rpc_get_my_hophap', {});
  assert.equal(hpState.count, 3, 'All 3 concurrent Ho Phap assists must persist via OCC retry');

  const chatTokens = [`msgB_${tag}`, `msgC_${tag}`, `msgD_${tag}`];
  const chatPosts = await Promise.all([
    rpc(uB.token, 'rpc_post_world_chat', { daoName: 'B', kind: 'chat', message: chatTokens[0] }),
    rpc(uC.token, 'rpc_post_world_chat', { daoName: 'C', kind: 'chat', message: chatTokens[1] }),
    rpc(uD.token, 'rpc_post_world_chat', { daoName: 'D', kind: 'chat', message: chatTokens[2] })
  ]);
  for (const cp of chatPosts) assert.equal(cp.ok, true);
  const worldChat = await rpc(uA.token, 'rpc_get_world_chat', {});
  const textJoined = (worldChat.items || []).map(x => x.message).join(' ');
  for (const tok of chatTokens) {
    assert.ok(textJoined.includes(tok), `World chat missing concurrent message ${tok}`);
  }

  // 6. Rate-limit blocks rapid second chat from same user
  const rapid = await rpc(uB.token, 'rpc_post_world_chat', { daoName: 'B', kind: 'chat', message: 'spam fast' });
  assert.equal(rapid.ok, false);
  assert.equal(rapid.error, 'rate_limited');
});
