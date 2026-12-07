import { createHash, randomBytes, randomInt, timingSafeEqual } from 'node:crypto';
import { existsSync, realpathSync } from 'node:fs';
import { readFile, writeFile } from 'node:fs/promises';
import net from 'node:net';
import tls from 'node:tls';
import { isAbsolute, join, relative, resolve, sep } from 'node:path';

// Keep 100% in sync with Assets/_Game/Scripts/Core/RemakeTextSanitizer.cs & khivanchitu.lua
const BAD_WORDS_EXACT = new Set([
  'dm', 'dmm', 'dkm', 'dcm', 'dcmm', 'vcl', 'vl', 'vkl', 'clgt', 'cc', 'loz', 'l0n',
  'c4c', 'cak', 'dit', 'djt', 'd3o', 'cave', 'occho',
  'fuck', 'fck', 'shit', 'bitch', 'asshole', 'dick', 'pussy', 'cunt', 'bastard'
]);
const BAD_WORDS_VN_ACCENTED = [
  'cặc', 'lồn', 'đĩ', 'đụ', 'đéo', 'buồi', 'địt', 'lìn'
];
const BAD_PHRASES_COMPACT = [
  'ditme', 'djtme', 'duma', 'dume', 'concho', 'occho', 'vailon', 'vaicac', 'caiconcac',
  'conmemay', 'chchet', 'motherfucker', 'fuckyou'
];
const RESERVED_NAMES = [
  'admin', 'administrator', 'gm', 'gamemaster', 'moderator', 'hethong', 'thiendao', 'system', 'support', 'dev'
];
const WEAK_PASSWORDS = new Set([
  '123456', '1234567', '12345678', '123456789', '1234567890', '000000', '111111', '666666', '888888',
  'abcdef', 'abc123', 'qwerty', 'qwerty123', 'password', 'password1', 'pass123', 'admin123', 'khivanchitu'
]);

const EMAIL_RE = /^[a-z0-9._%+\-]+@[a-z0-9.\-]+\.[a-z]{2,24}$/;
const RECOVERY_CODE_RE = /^KVCT-[A-Z0-9]{4}-[A-Z0-9]{4}-[A-Z0-9]{4}$/;

export function stripInvisible(s) {
  return String(s ?? '')
    .normalize('NFC')
    .replace(/[\u200B-\u200F\u202A-\u202E\u2060\uFEFF]/g, '');
}

function foldVietnameseAscii(s) {
  return stripInvisible(s)
    .replace(/đ/g, 'd')
    .replace(/Đ/g, 'd')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase();
}

const BAD_WORDS_VN_ACCENTED_SET = new Set(BAD_WORDS_VN_ACCENTED);

export function containsBadWord(text) {
  const clean = stripInvisible(text);
  if (!clean) return false;
  const lo = clean.toLowerCase();
  for (const tok of lo.split(/[\s.,!?;:()[\]{}\-_*+~|/\\"'`]+/)) {
    if (tok && BAD_WORDS_VN_ACCENTED_SET.has(tok)) return true;
  }
  const ascii = foldVietnameseAscii(clean);
  const norm = ascii
    .replace(/0/g, 'o').replace(/1/g, 'i').replace(/3/g, 'e').replace(/4/g, 'a')
    .replace(/[.\-_*+~|/\\!?,;:()[\]{}]/g, ' ');
  for (const tok of norm.split(/\s+/)) {
    if (tok && BAD_WORDS_EXACT.has(tok)) return true;
  }
  const compact = norm.replace(/\s+/g, '');
  for (const p of BAD_PHRASES_COMPACT) {
    if (compact.includes(p)) return true;
  }
  return false;
}

export function sanitizeAccountDisplayName(raw) {
  const clean = stripInvisible(raw)
    .replace(/[<>]/g, '')
    .replace(/[\r\n\0\x01-\x1F\x7F]/g, '')
    .replace(/\s+/g, ' ')
    .trim()
    .slice(0, 24);
  if (!clean) return { ok: false, message: 'Tên hiển thị không hợp lệ.' };
  const compact = foldVietnameseAscii(clean).replace(/[^a-z0-9]/g, '');
  for (const res of RESERVED_NAMES) {
    if (compact === res || compact.startsWith(res)) {
      return { ok: false, message: 'Tên hiển thị thuộc danh xưng hệ thống.' };
    }
  }
  if (containsBadWord(clean)) {
    return { ok: false, message: 'Tên hiển thị chứa từ ngữ không phù hợp.' };
  }
  return { ok: true, value: clean };
}

export function authError(code, field, message, extra = {}) {
  return { ok: false, code, field, message, retryAfterSec: 0, ...extra };
}

export function validateUsername(raw, { allowLegacyDot = false } = {}) {
  const trimmed = stripInvisible(raw).trim().toLowerCase();
  if (!trimmed) {
    return { ok: false, err: authError('AUTH_USERNAME_EMPTY', 'username', 'Vui lòng nhập tên tài khoản.') };
  }
  if (trimmed.length < 4 || trimmed.length > 20) {
    return { ok: false, err: authError('AUTH_USERNAME_LENGTH', 'username', 'Tên tài khoản phải dài từ 4 đến 20 ký tự.') };
  }
  const charRe = allowLegacyDot ? /^[a-z0-9_.]+$/ : /^[a-z0-9_]+$/;
  if (!charRe.test(trimmed)) {
    return {
      ok: false,
      err: authError(
        'AUTH_USERNAME_INVALID_CHARS',
        'username',
        'Tên tài khoản chỉ dùng chữ thường không dấu (a-z), số (0-9) và dấu gạch dưới (_).'
      )
    };
  }
  if (!allowLegacyDot) {
    const compact = trimmed.replace(/_/g, '');
    for (const res of RESERVED_NAMES) {
      if (compact === res || compact.startsWith(res)) {
        return {
          ok: false,
          err: authError('AUTH_USERNAME_RESERVED', 'username', 'Tên tài khoản này thuộc danh xưng hệ thống, vui lòng chọn tên khác.')
        };
      }
    }
    if (containsBadWord(trimmed)) {
      return {
        ok: false,
        err: authError('AUTH_USERNAME_PROFANITY', 'username', 'Tên tài khoản chứa từ ngữ không phù hợp thuần phong mỹ tục.')
      };
    }
  }
  return { ok: true, value: trimmed };
}

export function validateEmail(raw) {
  const trimmed = stripInvisible(raw).trim().toLowerCase();
  if (!trimmed) {
    return { ok: false, err: authError('AUTH_EMAIL_EMPTY', 'email', 'Vui lòng nhập Email để khôi phục khi quên mật khẩu.') };
  }
  if (trimmed.length > 120 || !EMAIL_RE.test(trimmed) || trimmed.endsWith('@kvct.local')) {
    return { ok: false, err: authError('AUTH_EMAIL_INVALID', 'email', 'Địa chỉ Email không hợp lệ (ví dụ: tenban@gmail.com).') };
  }
  return { ok: true, value: trimmed };
}

export function validatePassword(raw, { username = '', email = '', confirmPassword = undefined, checkWeak = true } = {}) {
  const pw = String(raw ?? '');
  if (!pw) {
    return { ok: false, err: authError('AUTH_PASSWORD_EMPTY', 'password', 'Vui lòng nhập mật khẩu.') };
  }
  if (pw.length < 6 || pw.length > 64) {
    return { ok: false, err: authError('AUTH_PASSWORD_LENGTH', 'password', 'Mật khẩu phải dài từ 6 đến 64 ký tự.') };
  }
  if (!pw.trim() || /[\r\n\0\x01-\x1F\x7F]/.test(pw)) {
    return { ok: false, err: authError('AUTH_PASSWORD_INVALID', 'password', 'Mật khẩu không được chỉ gồm khoảng trắng hoặc ký tự điều khiển.') };
  }
  if (checkWeak) {
    const lo = pw.toLowerCase();
    const uLo = String(username || '').toLowerCase();
    const eLocal = String(email || '').toLowerCase().split('@')[0] || '';
    const allSame = /^(.)\1+$/.test(pw);
    if (allSame || WEAK_PASSWORDS.has(lo) || (uLo && lo === uLo) || (eLocal && eLocal.length >= 4 && lo === eLocal)) {
      return {
        ok: false,
        err: authError('AUTH_PASSWORD_TOO_WEAK', 'password', 'Mật khẩu quá đơn giản (không trùng tên tài khoản hoặc dãy số/chữ dễ đoán).')
      };
    }
  }
  if (confirmPassword !== undefined && String(confirmPassword) !== pw) {
    return { ok: false, err: authError('AUTH_PASSWORD_MISMATCH', 'confirm', 'Mật khẩu nhập lại không khớp.') };
  }
  return { ok: true, value: pw };
}

export function maskEmail(email) {
  const e = String(email || '').trim();
  if (!e || e.endsWith('@kvct.local')) return '';
  const at = e.indexOf('@');
  if (at <= 0) return '***';
  const local = e.slice(0, at);
  const domain = e.slice(at);
  if (local.length <= 2) return local[0] + '***' + domain;
  return local.slice(0, 2) + '***' + local.slice(-1) + domain;
}

export function computeLegacyCustomAuthId(normUser, password) {
  // Byte-for-byte match with C# RemakeTextSanitizer.ComputeAccountCustomAuthId ("kvacc-" + first 24 bytes = 48 hex chars)
  const digest = createHash('sha256').update(`kvct-auth-v1:${normUser}:${password}`, 'utf8').digest('hex');
  return 'kvacc-' + digest.slice(0, 48);
}

export function hashSecretWithSalt(secret, salt) {
  return createHash('sha256').update(`${salt}:${secret}`, 'utf8').digest('hex');
}

export function generateRecoveryCode() {
  const alphabet = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
  const seg = () => Array.from({ length: 4 }, () => alphabet[randomInt(0, alphabet.length)]).join('');
  return `KVCT-${seg()}-${seg()}-${seg()}`;
}

export function generateOtp6() {
  return String(randomInt(100000, 1000000));
}

// =========================================================
// SAFE WINDOWS / POSIX STATIC PATH GUARD (BLOCKS \\?\, UNC, CROSS-DRIVE)
// =========================================================
export function resolveSafeGameFile(gameDir, rawUrlPathname) {
  if (typeof rawUrlPathname !== 'string') return null;
  // Block encoded backslashes, colons, nulls, or parent traversal BEFORE decoding
  if (/%5c|%2f%2e%2e|%00|\\|:|\0/i.test(rawUrlPathname)) return null;
  let decoded;
  try {
    decoded = decodeURIComponent(rawUrlPathname);
  } catch {
    return null;
  }
  if (!decoded.startsWith('/game/')) return null;
  const relRaw = decoded.slice('/game/'.length) || 'index.html';
  if (!relRaw || relRaw.includes('\\') || relRaw.includes(':') || relRaw.includes('\0')) return null;
  const segments = relRaw.split('/');
  for (const s of segments) {
    if (s === '..' || s === '.') return null;
  }

  let canonicalRoot;
  try {
    canonicalRoot = existsSync(gameDir) ? realpathSync(gameDir) : resolve(gameDir);
  } catch {
    canonicalRoot = resolve(gameDir);
  }
  const target = resolve(canonicalRoot, ...segments.filter(Boolean));
  const rel = relative(canonicalRoot, target);
  if (!rel || isAbsolute(rel) || rel.startsWith('..') || resolve(canonicalRoot, rel) !== target) {
    return null;
  }
  const rootPrefix = canonicalRoot.endsWith(sep) ? canonicalRoot : canonicalRoot + sep;
  if (process.platform === 'win32') {
    if (!target.toLowerCase().startsWith(rootPrefix.toLowerCase())) return null;
  } else {
    if (!target.startsWith(rootPrefix)) return null;
  }
  return target;
}

// =========================================================
// PROGRESSIVE BRUTE-FORCE & O(1) HARD-CAPPED PER-IP RATE LIMITER
// =========================================================
export class AuthRateLimiter {
  constructor() {
    this.ipBuckets = new Map();
    this.failState = new Map();
    this.forgotState = new Map();
    this.revokedUserExp = new Map();
    this.revokedTokenIds = new Map();
    this.allowedFreshTids = new Map();
    this._lastPruneAt = 0;
  }

  _decodeJwtPayload(token) {
    if (!token || typeof token !== 'string') return null;
    const parts = token.split('.');
    if (parts.length !== 3) return null;
    try {
      return JSON.parse(Buffer.from(parts[1], 'base64url').toString('utf8'));
    } catch {
      return null;
    }
  }

  _capFifo(map, maxEntries = 10000) {
    while (map.size >= maxEntries) {
      const oldest = map.keys().next().value;
      if (oldest === undefined) break;
      map.delete(oldest);
    }
  }

  allowFreshSessionToken(token) {
    const p = this._decodeJwtPayload(token);
    if (!p?.tid) return;
    this._capFifo(this.allowedFreshTids, 10000);
    this.allowedFreshTids.set(String(p.tid), Date.now() + 15_000);
  }

  revokeSingleSessionToken(token) {
    const p = this._decodeJwtPayload(token);
    if (!p?.tid) return;
    this._capFifo(this.revokedTokenIds, 10000);
    const expMs = Number(p.exp) ? Number(p.exp) * 1000 : Date.now() + 86400_000;
    this.revokedTokenIds.set(String(p.tid), expMs);
  }

  revokeUserSessions(userId, allowFreshToken = null, tokenExpirySec = 86400) {
    if (!userId) return;
    this._capFifo(this.revokedUserExp, 10000);
    const cutoff = Math.floor(Date.now() / 1000) + tokenExpirySec;
    const prev = this.revokedUserExp.get(userId) || 0;
    this.revokedUserExp.set(userId, Math.max(prev, cutoff));
    if (allowFreshToken) this.allowFreshSessionToken(allowFreshToken);
  }

  isTokenRevoked(token) {
    const p = this._decodeJwtPayload(token);
    if (!p) return false;
    const now = Date.now();
    if (p.tid) {
      const tid = String(p.tid);
      const revExp = this.revokedTokenIds.get(tid);
      if (revExp && revExp > now) return true;
      const freshUntil = this.allowedFreshTids.get(tid);
      if (freshUntil && freshUntil > now) return false;
    }
    if (p.uid && p.exp) {
      const cutoff = this.revokedUserExp.get(String(p.uid));
      if (cutoff && Number(p.exp) <= cutoff) return true;
    }
    return false;
  }

  _prune(map, maxSize = 4000, hardCap = 8000) {
    const now = Date.now();
    if (map.size > maxSize && (now - this._lastPruneAt) >= 5000) {
      this._lastPruneAt = now;
      for (const [k, v] of map) {
        if ((v.resetAt && v.resetAt < now) ||
            (v.lastAt && (!v.lockedUntil || v.lockedUntil < now) && v.lastAt + 3600_000 < now)) {
          map.delete(k);
        }
      }
    }
    // O(1) FIFO eviction under distributed DDoS so Map size & CPU stay strictly bounded!
    while (map.size >= hardCap) {
      const oldestKey = map.keys().next().value;
      if (oldestKey === undefined) break;
      map.delete(oldestKey);
    }
  }

  allowRequest(bucketKey, limit, windowMs) {
    const now = Date.now();
    let rec = this.ipBuckets.get(bucketKey);
    if (!rec || rec.resetAt <= now) {
      if (!rec) this._prune(this.ipBuckets);
      rec = { count: 0, resetAt: now + windowMs };
      this.ipBuckets.set(bucketKey, rec);
    }
    rec.count += 1;
    if (rec.count > limit) {
      return { allowed: false, retryAfterSec: Math.max(1, Math.ceil((rec.resetAt - now) / 1000)) };
    }
    return { allowed: true, retryAfterSec: 0 };
  }

  checkLoginLock(ip, identifier) {
    const now = Date.now();
    const idLo = identifier ? identifier.toLowerCase() : '';
    // Lock by IP and (IP + identifier) pair so an attacker on IP A cannot grief-lock a victim on IP B;
    // keep a high-threshold distributed safety valve (id-dist) against multi-IP credential stuffing.
    const keys = [
      `ip:${ip}`,
      idLo ? `pair:${ip}:${idLo}` : null,
      idLo ? `id-dist:${idLo}` : null
    ].filter(Boolean);
    let maxLockMs = 0;
    for (const k of keys) {
      const rec = this.failState.get(k);
      if (rec && rec.lockedUntil > now) {
        maxLockMs = Math.max(maxLockMs, rec.lockedUntil - now);
      }
    }
    if (maxLockMs > 0) {
      return { locked: true, retryAfterSec: Math.max(1, Math.ceil(maxLockMs / 1000)) };
    }
    return { locked: false, retryAfterSec: 0 };
  }

  recordLoginFailure(ip, identifier) {
    this._prune(this.failState);
    const now = Date.now();
    const idLo = identifier ? identifier.toLowerCase() : '';
    const primaryKeys = [`ip:${ip}`, idLo ? `pair:${ip}:${idLo}` : null].filter(Boolean);
    let minRemaining = 5;
    let lockedSec = 0;

    for (const k of primaryKeys) {
      let rec = this.failState.get(k);
      if (!rec || (now - rec.lastAt) > 15 * 60_000) {
        rec = { fails: 0, lockedUntil: 0, lastAt: now };
        this.failState.set(k, rec);
      }
      rec.fails += 1;
      rec.lastAt = now;
      if (rec.fails >= 11) {
        rec.lockedUntil = now + 900_000;
        lockedSec = Math.max(lockedSec, 900);
        minRemaining = 0;
      } else if (rec.fails >= 8) {
        rec.lockedUntil = now + 300_000;
        lockedSec = Math.max(lockedSec, 300);
        minRemaining = 0;
      } else if (rec.fails >= 5) {
        rec.lockedUntil = now + 60_000;
        lockedSec = Math.max(lockedSec, 60);
        minRemaining = 0;
      } else {
        minRemaining = Math.min(minRemaining, Math.max(1, 5 - rec.fails));
      }
    }

    if (idLo) {
      const distKey = `id-dist:${idLo}`;
      let distRec = this.failState.get(distKey);
      if (!distRec || (now - distRec.lastAt) > 15 * 60_000) {
        distRec = { fails: 0, lockedUntil: 0, lastAt: now };
        this.failState.set(distKey, distRec);
      }
      distRec.fails += 1;
      distRec.lastAt = now;
      if (distRec.fails >= 25) {
        distRec.lockedUntil = now + 60_000;
        lockedSec = Math.max(lockedSec, 60);
        minRemaining = 0;
      }
    }

    return { lockedSec, remainingAttempts: minRemaining };
  }

  clearLoginFailure(ip, identifier) {
    const idLo = identifier ? identifier.toLowerCase() : '';
    if (ip && idLo) this.failState.delete(`pair:${ip}:${idLo}`);
    if (ip) this.failState.delete(`ip:${ip}`);
    if (idLo) this.failState.delete(`id-dist:${idLo}`);
  }

  checkForgotCooldown(ip, identifier) {
    this._prune(this.forgotState);
    const now = Date.now();
    const ipLimit = this.allowRequest(`forgot-hr:${ip}`, 5, 3600_000);
    if (!ipLimit.allowed) return { allowed: false, retryAfterSec: ipLimit.retryAfterSec };
    const idKey = `forgot-cd:${String(identifier || '').toLowerCase()}`;
    const prev = this.forgotState.get(idKey);
    if (prev && prev.nextAt > now) {
      return { allowed: false, retryAfterSec: Math.max(1, Math.ceil((prev.nextAt - now) / 1000)) };
    }
    this.forgotState.set(idKey, { nextAt: now + 60_000, resetAt: now + 60_000 });
    return { allowed: true, retryAfterSec: 0 };
  }
}

// =========================================================
// LIGHTWEIGHT ZERO-DEPENDENCY SMTP CLIENT (TLS / STARTTLS)
// =========================================================
export async function loadSmtpConfig(localData) {
  const envHost = process.env.KHIVANTU_SMTP_HOST;
  if (envHost) {
    return {
      host: envHost,
      port: Number(process.env.KHIVANTU_SMTP_PORT || 587),
      secure: process.env.KHIVANTU_SMTP_SECURE === '1' || Number(process.env.KHIVANTU_SMTP_PORT) === 465,
      user: process.env.KHIVANTU_SMTP_USER || '',
      pass: process.env.KHIVANTU_SMTP_PASS || '',
      from: process.env.KHIVANTU_SMTP_FROM || process.env.KHIVANTU_SMTP_USER || ''
    };
  }
  const p = join(localData, 'smtp.json');
  if (!existsSync(p)) return null;
  try {
    const parsed = JSON.parse(await readFile(p, 'utf8'));
    if (!parsed?.host || !parsed?.user || !parsed?.pass) return null;
    return {
      host: String(parsed.host).trim(),
      port: Number(parsed.port || 587),
      secure: Boolean(parsed.secure || Number(parsed.port) === 465),
      user: String(parsed.user).trim(),
      pass: String(parsed.pass),
      from: String(parsed.from || parsed.user).trim()
    };
  } catch {
    return null;
  }
}

export async function sendSmtpMail(cfg, { to, subject, text }) {
  if (!cfg?.host || !cfg?.user || !cfg?.pass) throw new Error('SMTP chưa được cấu hình.');
  const connectRaw = () => new Promise((accept, reject) => {
    const sock = cfg.secure
      ? tls.connect({ host: cfg.host, port: cfg.port, servername: cfg.host, timeout: 8000 }, () => accept(sock))
      : net.connect({ host: cfg.host, port: cfg.port, timeout: 8000 }, () => accept(sock));
    sock.once('error', reject);
    sock.once('timeout', () => { sock.destroy(); reject(new Error('SMTP timeout')); });
  });

  let sock = await connectRaw();
  let buf = '';
  const readReply = () => new Promise((accept, reject) => {
    const onData = chunk => {
      buf += chunk.toString('utf8');
      const lines = buf.split('\r\n');
      for (let i = 0; i < lines.length - 1; i++) {
        if (/^\d{3} /.test(lines[i])) {
          const code = Number(lines[i].slice(0, 3));
          const full = lines.slice(0, i + 1).join('\n');
          buf = lines.slice(i + 1).join('\r\n');
          cleanup();
          return accept({ code, text: full });
        }
      }
    };
    const onErr = err => { cleanup(); reject(err); };
    const cleanup = () => {
      sock.off('data', onData);
      sock.off('error', onErr);
      sock.off('close', onErr);
    };
    sock.on('data', onData);
    sock.once('error', onErr);
    sock.once('close', onErr);
  });

  const cmd = async (line, expectCodes) => {
    sock.write(line + '\r\n');
    const r = await readReply();
    if (!expectCodes.includes(r.code)) {
      throw new Error(`SMTP ${r.code}: ${r.text}`);
    }
    return r;
  };

  try {
    const greet = await readReply();
    if (greet.code !== 220) throw new Error(`SMTP greet ${greet.code}`);
    await cmd('EHLO khivanchitu.local', [250]);
    if (!cfg.secure) {
      await cmd('STARTTLS', [220]);
      sock = await new Promise((accept, reject) => {
        const up = tls.connect({ socket: sock, servername: cfg.host, timeout: 8000 }, () => accept(up));
        up.once('error', reject);
        up.once('timeout', () => { up.destroy(); reject(new Error('SMTP STARTTLS timeout')); });
      });
      buf = '';
      await cmd('EHLO khivanchitu.local', [250]);
    }
    await cmd('AUTH LOGIN', [334]);
    await cmd(Buffer.from(cfg.user, 'utf8').toString('base64'), [334]);
    await cmd(Buffer.from(cfg.pass, 'utf8').toString('base64'), [235]);
    await cmd(`MAIL FROM:<${cfg.from}>`, [250]);
    await cmd(`RCPT TO:<${to}>`, [250, 251]);
    await cmd('DATA', [354]);
    const subjB64 = `=?UTF-8?B?${Buffer.from(subject, 'utf8').toString('base64')}?=`;
    const body = [
      `From: "Khí Vận Chi Tử" <${cfg.from}>`,
      `To: <${to}>`,
      `Subject: ${subjB64}`,
      'MIME-Version: 1.0',
      'Content-Type: text/plain; charset=UTF-8',
      'Content-Transfer-Encoding: base64',
      '',
      Buffer.from(text, 'utf8').toString('base64').replace(/.{1,76}/g, '$&\r\n'),
      '.'
    ].join('\r\n');
    await cmd(body, [250]);
    try { await cmd('QUIT', [221, 250]); } catch {}
  } finally {
    try { sock.end(); sock.destroy(); } catch {}
  }
}

let pendingGmResetWriteQueue = Promise.resolve();
function recordPendingGmReset(localData, entry) {
  const task = pendingGmResetWriteQueue.then(async () => {
    const filePath = join(localData, 'pending_resets.json');
    let list = [];
    if (existsSync(filePath)) {
      try { list = JSON.parse(await readFile(filePath, 'utf8')); } catch { list = []; }
    }
    const now = Date.now();
    list = (Array.isArray(list) ? list : []).filter(x => (x.expiresAtMs || 0) > now);
    list.unshift(entry);
    if (list.length > 30) list = list.slice(0, 30);
    await writeFile(filePath, JSON.stringify(list, null, 2), { encoding: 'utf8', mode: 0o600 });
  });
  pendingGmResetWriteQueue = task.catch(() => {});
  return task;
}

// =========================================================
// HTTP BODY READER WITH STRICT SIZE CAP
// =========================================================
export function readJsonBody(req, maxBytes = 16384, timeoutMs = 15000) {
  return new Promise((accept, reject) => {
    const chunks = [];
    let total = 0;
    let settled = false;
    const finishErr = err => {
      if (settled) return;
      settled = true;
      clearTimeout(timer);
      reject(err);
    };
    const timer = setTimeout(() => {
      try { req.destroy(); } catch {}
      finishErr(Object.assign(new Error('REQUEST_TIMEOUT'), { statusCode: 408 }));
    }, timeoutMs);
    req.on('data', chunk => {
      if (settled) return;
      total += chunk.length;
      if (total > maxBytes) {
        req.pause();
        return finishErr(Object.assign(new Error('PAYLOAD_TOO_LARGE'), { statusCode: 413 }));
      }
      chunks.push(chunk);
    });
    req.on('end', () => {
      if (settled) return;
      settled = true;
      clearTimeout(timer);
      try {
        const raw = Buffer.concat(chunks).toString('utf8').trim();
        if (!raw) return accept({});
        const parsed = JSON.parse(raw);
        if (typeof parsed !== 'object' || parsed === null || Array.isArray(parsed)) {
          return reject(Object.assign(new Error('INVALID_JSON'), { statusCode: 400 }));
        }
        accept(parsed);
      } catch {
        reject(Object.assign(new Error('INVALID_JSON'), { statusCode: 400 }));
      }
    });
    req.on('error', finishErr);
    req.on('aborted', () => finishErr(Object.assign(new Error('REQUEST_ABORTED'), { statusCode: 400 })));
  });
}

// =========================================================
// STRUCTURED /api/auth/* GATEWAY HANDLER
// =========================================================
export function createAuthGateway({ backend, keys, localData, limiter, sendJson: rawSendJson }) {
  const basicAuth = 'Basic ' + Buffer.from(`${keys.api}:`).toString('base64');

  async function callInternalRpc(rpcId, payloadObj) {
    const url = `${backend}/v2/rpc/${rpcId}?http_key=${encodeURIComponent(keys.runtime)}&unwrap`;
    const res = await fetch(url, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payloadObj ?? {}),
      signal: AbortSignal.timeout(6000)
    });
    const text = await res.text();
    let parsed = null;
    try { parsed = JSON.parse(text); } catch {}
    if (!res.ok) {
      throw Object.assign(new Error(parsed?.message || `RPC ${rpcId} HTTP ${res.status}`), { httpStatus: res.status, body: parsed });
    }
    return parsed ?? {};
  }

  async function nakamaRequest(path, method, headers, bodyObj) {
    const res = await fetch(`${backend}${path}`, {
      method,
      headers: { 'Content-Type': 'application/json', ...headers },
      body: bodyObj !== undefined ? JSON.stringify(bodyObj) : undefined,
      signal: AbortSignal.timeout(6000)
    });
    const text = await res.text();
    let json = null;
    try { json = JSON.parse(text); } catch {}
    return { ok: res.ok, status: res.status, json, text };
  }

  function extractBearer(req) {
    const h = String(req.headers.authorization || '');
    return h.startsWith('Bearer ') ? h.slice(7).trim() : '';
  }

  async function getAuthedUser(req) {
    const token = extractBearer(req);
    if (!token || limiter.isTokenRevoked(token)) return null;
    const acc = await nakamaRequest('/v2/account', 'GET', { Authorization: `Bearer ${token}` });
    if (!acc.ok || !acc.json?.user?.id) return null;
    return { token, user: acc.json.user };
  }

  async function verifyCurrentPassword(userId, password, guestUnsupportedMsg, clientIp = '127.0.0.1') {
    const lockKey = `pw:${userId}`;
    const lock = limiter.checkLoginLock(clientIp, lockKey);
    if (lock.locked) {
      return { ok: false, status: 429, err: authError('AUTH_RATE_LIMITED', 'password', `Nhập sai mật khẩu hiện tại quá nhiều lần. Vui lòng thử lại sau ${lock.retryAfterSec} giây.`, { retryAfterSec: lock.retryAfterSec }) };
    }
    const info = await callInternalRpc('rpc_internal_get_account_status', { userId });
    if (!info.ok || !info.email) {
      return { ok: false, status: 400, err: authError('AUTH_GUEST_UNSUPPORTED', 'general', guestUnsupportedMsg) };
    }
    const checkOld = await nakamaRequest(
      '/v2/account/authenticate/email?create=false',
      'POST',
      { Authorization: basicAuth },
      { email: info.email, password }
    );
    if (!checkOld.ok) {
      const fail = limiter.recordLoginFailure(clientIp, lockKey);
      if (fail.lockedSec > 0) {
        return { ok: false, status: 429, err: authError('AUTH_RATE_LIMITED', 'password', `Nhập sai mật khẩu quá nhiều lần. Vui lòng thử lại sau ${fail.lockedSec} giây.`, { retryAfterSec: fail.lockedSec, remainingAttempts: 0 }) };
      }
      return { ok: false, status: 401, err: authError('AUTH_WRONG_PASSWORD', 'password', 'Mật khẩu hiện tại không chính xác.', { remainingAttempts: fail.remainingAttempts }) };
    }
    limiter.clearLoginFailure(clientIp, lockKey);
    return { ok: true, info };
  }

  return async function handleAuthRoute(req, res, pathname, clientIp, corsHeaders = {}) {
    const sendJson = (r, code, obj) => rawSendJson(r, code, obj, corsHeaders);
    if (req.method !== 'POST') {
      return sendJson(res, 405, authError('METHOD_NOT_ALLOWED', 'general', 'Phương thức không được hỗ trợ.'));
    }

    const reqLim = limiter.allowRequest(`auth-api:${clientIp}`, 30, 60_000);
    if (!reqLim.allowed) {
      return sendJson(res, 429, authError('AUTH_RATE_LIMITED', 'general', `Thao tác quá nhanh. Vui lòng thử lại sau ${reqLim.retryAfterSec} giây.`, { retryAfterSec: reqLim.retryAfterSec }));
    }

    let body;
    try {
      body = await readJsonBody(req, 16384);
    } catch (e) {
      if (e.statusCode === 413) {
        return sendJson(res, 413, authError('PAYLOAD_TOO_LARGE', 'general', 'Dữ liệu gửi lên quá lớn.'));
      }
      if (e.statusCode === 408) {
        return sendJson(res, 408, authError('REQUEST_TIMEOUT', 'general', 'Kết nối gửi dữ liệu quá chậm, vui lòng thử lại.'));
      }
      return sendJson(res, 400, authError('INVALID_JSON', 'general', 'Dữ liệu gửi lên không hợp lệ.'));
    }

    // -------------------------------------------------------
    // 1. POST /api/auth/register (Username + Real Email + Password)
    // -------------------------------------------------------
    if (pathname === '/api/auth/register') {
      const uVal = validateUsername(body.username);
      if (!uVal.ok) return sendJson(res, 400, uVal.err);
      const eVal = validateEmail(body.email);
      if (!eVal.ok) return sendJson(res, 400, eVal.err);
      const pVal = validatePassword(body.password, {
        username: uVal.value,
        email: eVal.value,
        confirmPassword: body.confirmPassword,
        checkWeak: true
      });
      if (!pVal.ok) return sendJson(res, 400, pVal.err);

      try {
        const avail = await callInternalRpc('rpc_internal_check_availability', {
          username: uVal.value,
          email: eVal.value
        });
        if (!avail.ok) {
          return sendJson(res, 409, authError(avail.code || 'AUTH_USERNAME_TAKEN', avail.field || 'username', avail.message || 'Tên tài khoản hoặc Email đã tồn tại!'));
        }

        const authRes = await nakamaRequest(
          `/v2/account/authenticate/email?create=true&username=${encodeURIComponent(uVal.value)}`,
          'POST',
          { Authorization: basicAuth },
          { email: eVal.value, password: pVal.value }
        );
        if (!authRes.ok || !authRes.json?.token) {
          const msgLo = String(authRes.text || '').toLowerCase();
          if (authRes.status === 409 || msgLo.includes('already') || msgLo.includes('exists')) {
            const isEmailDup = msgLo.includes('email');
            return sendJson(res, 409, authError(
              isEmailDup ? 'AUTH_EMAIL_TAKEN' : 'AUTH_USERNAME_TAKEN',
              isEmailDup ? 'email' : 'username',
              isEmailDup
                ? 'Email này đã được đăng ký! Hãy dùng Email khác hoặc bấm Quên mật khẩu.'
                : 'Tên tài khoản đã tồn tại! Hãy chọn tên khác hoặc chuyển sang tab Đăng Nhập.'
            ));
          }
          return sendJson(res, 400, authError('AUTH_REGISTER_FAILED', 'general', 'Đăng ký thất bại, vui lòng thử lại sau giây lát.'));
        }

        const acc = await nakamaRequest('/v2/account', 'GET', { Authorization: `Bearer ${authRes.json.token}` });
        const userId = acc.json?.user?.id || '';
        const recoveryCode = generateRecoveryCode();
        const salt = randomBytes(16).toString('hex');
        const recoveryHash = hashSecretWithSalt(recoveryCode, salt);

        const metaRes = await callInternalRpc('rpc_internal_register_meta', {
          userId,
          username: uVal.value,
          email: eVal.value,
          hasRealEmail: true,
          recoverySalt: salt,
          recoveryHash
        });
        if (!metaRes.ok) {
          return sendJson(res, 409, authError(metaRes.code || 'AUTH_USERNAME_TAKEN', metaRes.field || 'username', metaRes.message || 'Tên tài khoản vừa có người đăng ký!'));
        }

        return sendJson(res, 200, {
          ok: true,
          token: authRes.json.token,
          refresh_token: authRes.json.refresh_token || '',
          userId,
          username: uVal.value,
          email: eVal.value,
          maskedEmail: maskEmail(eVal.value),
          hasRealEmail: true,
          recoveryCode
        });
      } catch (err) {
        return sendJson(res, 503, authError('AUTH_SERVER_UNREACHABLE', 'general', 'Máy chủ đăng nhập đang bận, vui lòng thử lại sau giây lát.'));
      }
    }

    // -------------------------------------------------------
    // 2. POST /api/auth/login (Username OR Email + Legacy Auto-Upgrade)
    // -------------------------------------------------------
    if (pathname === '/api/auth/login') {
      const rawId = stripInvisible(body.identifier ?? body.username ?? '').trim().toLowerCase();
      if (!rawId) {
        return sendJson(res, 400, authError('AUTH_USERNAME_EMPTY', 'username', 'Vui lòng nhập tên tài khoản hoặc Email.'));
      }
      const pVal = validatePassword(body.password, { checkWeak: false });
      if (!pVal.ok) return sendJson(res, 400, pVal.err);

      const lock = limiter.checkLoginLock(clientIp, rawId);
      if (lock.locked) {
        return sendJson(res, 429, authError('AUTH_RATE_LIMITED', 'password', `Nhập sai quá nhiều lần. Vui lòng thử lại sau ${lock.retryAfterSec} giây.`, { retryAfterSec: lock.retryAfterSec, remainingAttempts: 0 }));
      }

      try {
        const resolved = await callInternalRpc('rpc_internal_resolve_login', { identifier: rawId });
        if (!resolved.found) {
          const fail = limiter.recordLoginFailure(clientIp, rawId);
          if (fail.lockedSec > 0) {
            return sendJson(res, 429, authError('AUTH_RATE_LIMITED', 'username', `Thao tác sai quá nhiều lần. Vui lòng thử lại sau ${fail.lockedSec} giây.`, { retryAfterSec: fail.lockedSec, remainingAttempts: 0 }));
          }
          return sendJson(res, 401, authError('AUTH_ACCOUNT_NOT_FOUND', 'username', 'Tài khoản/Email này chưa được đăng ký! Hãy kiểm tra lại hoặc chuyển sang tab Đăng Ký.', { remainingAttempts: fail.remainingAttempts }));
        }

        if (resolved.banned) {
          return sendJson(res, 403, authError('AUTH_ACCOUNT_BANNED', 'general', `Tài khoản đang bị tạm khóa${resolved.banReason ? ` (${resolved.banReason})` : ''}.`));
        }

        const canonicalUser = resolved.username || rawId;
        const loginEmail = resolved.email || `${canonicalUser}@kvct.local`;
        let authRes = null;
        let upgradedLegacy = false;

        if (resolved.email) {
          authRes = await nakamaRequest(
            '/v2/account/authenticate/email?create=false',
            'POST',
            { Authorization: basicAuth },
            { email: resolved.email, password: pVal.value }
          );
        }

        // Seamless zero-loss migration for pre-patch legacy custom_id SHA-256 accounts!
        if (!authRes || !authRes.ok) {
          const legacyId = computeLegacyCustomAuthId(canonicalUser, pVal.value);
          const legRes = await nakamaRequest(
            '/v2/account/authenticate/custom?create=false',
            'POST',
            { Authorization: basicAuth },
            { id: legacyId }
          );
          if (legRes.ok && legRes.json?.token) {
            authRes = legRes;
            // Upgrade account to Nakama bcrypt email auth & retire weak custom_id
            const upgradeEmail = resolved.email || `${canonicalUser}@kvct.local`;
            const upgRes = await callInternalRpc('rpc_internal_upgrade_legacy_account', {
              userId: resolved.userId,
              username: canonicalUser,
              email: upgradeEmail,
              password: pVal.value,
              legacyCustomId: legacyId
            }).catch(() => null);
            upgradedLegacy = Boolean(upgRes && upgRes.ok);
          }
        }

        if (!authRes || !authRes.ok || !authRes.json?.token) {
          const fail = limiter.recordLoginFailure(clientIp, rawId);
          if (fail.lockedSec > 0) {
            return sendJson(res, 429, authError('AUTH_RATE_LIMITED', 'password', `Nhập sai mật khẩu quá nhiều lần. Vui lòng thử lại sau ${fail.lockedSec} giây.`, { retryAfterSec: fail.lockedSec, remainingAttempts: 0 }));
          }
          return sendJson(res, 401, authError(
            'AUTH_WRONG_PASSWORD',
            'password',
            `Mật khẩu chưa đúng (còn ${fail.remainingAttempts} lần thử). Lưu ý tắt bộ gõ Tiếng Việt / Caps Lock, hoặc bấm Quên mật khẩu.`,
            { remainingAttempts: fail.remainingAttempts }
          ));
        }

        limiter.clearLoginFailure(clientIp, rawId);
        limiter.clearLoginFailure(clientIp, canonicalUser);
        limiter.allowFreshSessionToken(authRes.json.token);

        return sendJson(res, 200, {
          ok: true,
          token: authRes.json.token,
          refresh_token: authRes.json.refresh_token || '',
          userId: resolved.userId,
          username: canonicalUser,
          email: resolved.hasRealEmail ? resolved.email : '',
          maskedEmail: resolved.hasRealEmail ? maskEmail(resolved.email) : '',
          hasRealEmail: Boolean(resolved.hasRealEmail),
          upgradedLegacy
        });
      } catch (err) {
        return sendJson(res, 503, authError('AUTH_SERVER_UNREACHABLE', 'general', 'Máy chủ đăng nhập đang bận hoặc không phản hồi, vui lòng thử lại sau giây lát.'));
      }
    }

    // -------------------------------------------------------
    // 3. POST /api/auth/forgot (Request 6-digit OTP via SMTP or GM fallback)
    // -------------------------------------------------------
    if (pathname === '/api/auth/forgot') {
      const rawId = stripInvisible(body.identifier ?? '').trim().toLowerCase();
      if (!rawId) {
        return sendJson(res, 400, authError('AUTH_USERNAME_EMPTY', 'username', 'Vui lòng nhập Tên tài khoản hoặc Email đã đăng ký.'));
      }
      const cd = limiter.checkForgotCooldown(clientIp, rawId);
      if (!cd.allowed) {
        return sendJson(res, 429, authError('AUTH_RATE_LIMITED', 'general', `Bạn vừa gửi yêu cầu khôi phục. Vui lòng thử lại sau ${cd.retryAfterSec} giây.`, { retryAfterSec: cd.retryAfterSec }));
      }

      try {
        const resolved = await callInternalRpc('rpc_internal_resolve_login', { identifier: rawId });
        if (!resolved.found) {
          return sendJson(res, 404, authError('AUTH_ACCOUNT_NOT_FOUND', 'username', 'Không tìm thấy tài khoản hoặc Email này trên máy chủ.'));
        }
        const otp = generateOtp6();
        const salt = randomBytes(16).toString('hex');
        const otpHash = hashSecretWithSalt(otp, salt);
        const expiresAtMs = Date.now() + 10 * 60_000;

        await callInternalRpc('rpc_internal_set_otp', {
          userId: resolved.userId,
          otpSalt: salt,
          otpHash,
          expiresAtMs
        });

        const smtpCfg = await loadSmtpConfig(localData);
        if (smtpCfg && resolved.hasRealEmail && resolved.email) {
          try {
            await sendSmtpMail(smtpCfg, {
              to: resolved.email,
              subject: '[Khí Vận Chi Tử] Mã xác nhận đặt lại mật khẩu',
              text: [
                `Đạo hữu ${resolved.username} thân mến,`,
                '',
                `Mã xác nhận (OTP) để đặt lại mật khẩu của bạn là: ${otp}`,
                'Mã có hiệu lực trong 10 phút (tối đa 5 lần nhập sai).',
                '',
                'Nếu bạn không thực hiện yêu cầu này, hãy bỏ qua thư này.'
              ].join('\n')
            });
            return sendJson(res, 200, {
              ok: true,
              delivery: 'email',
              username: resolved.username,
              maskedEmail: maskEmail(resolved.email),
              expiresInSec: 600,
              message: `Đã gửi mã xác nhận 6 số tới Email ${maskEmail(resolved.email)} (hiệu lực 10 phút).`
            });
          } catch (mailErr) {
            console.error('[AuthGateway] SMTP send failed:', mailErr.message);
          }
        }

        // GM Manual Fallback (never leaks OTP to HTTP client; Admin views it in Control Console)
        await recordPendingGmReset(localData, {
          username: resolved.username,
          userId: resolved.userId,
          maskedEmail: resolved.hasRealEmail ? maskEmail(resolved.email) : '(Chưa gắn Email)',
          otp,
          createdAtIso: new Date().toISOString(),
          expiresAtMs
        });

        return sendJson(res, 200, {
          ok: true,
          delivery: 'gm_manual',
          username: resolved.username,
          maskedEmail: resolved.hasRealEmail ? maskEmail(resolved.email) : '',
          expiresInSec: 600,
          message: resolved.hasRealEmail
            ? 'Máy chủ chưa bật gửi Email tự động — liên hệ Admin kèm tên tài khoản để nhận mã 6 số, hoặc nhập Mã Khôi Phục 1 Lần.'
            : 'Tài khoản chưa gắn Email — hãy nhập Mã Khôi Phục 1 Lần (KVCT-...) hoặc liên hệ Admin để nhận mã xác nhận 6 số.'
        });
      } catch {
        return sendJson(res, 503, authError('AUTH_SERVER_UNREACHABLE', 'general', 'Không thể kết nối máy chủ khôi phục lúc này.'));
      }
    }

    // -------------------------------------------------------
    // 4. POST /api/auth/reset (Confirm OTP or Recovery Code + Set New Password)
    // -------------------------------------------------------
    if (pathname === '/api/auth/reset') {
      const rawId = stripInvisible(body.identifier ?? '').trim().toLowerCase();
      const rawCode = stripInvisible(body.code ?? body.otp ?? '').trim();
      if (!rawId) {
        return sendJson(res, 400, authError('AUTH_USERNAME_EMPTY', 'username', 'Vui lòng nhập Tên tài khoản hoặc Email.'));
      }
      if (!rawCode) {
        return sendJson(res, 400, authError('AUTH_OTP_INVALID', 'otp', 'Vui lòng nhập mã xác nhận 6 số hoặc Mã Khôi Phục 1 Lần.'));
      }
      const resetLockKey = `reset:${rawId}`;
      const resetLock = limiter.checkLoginLock(clientIp, resetLockKey);
      if (resetLock.locked) {
        return sendJson(res, 429, authError('AUTH_RATE_LIMITED', 'otp', `Nhập sai mã khôi phục quá nhiều lần. Vui lòng thử lại sau ${resetLock.retryAfterSec} giây.`, { retryAfterSec: resetLock.retryAfterSec }));
      }

      try {
        const resolved = await callInternalRpc('rpc_internal_resolve_login', { identifier: rawId });
        if (!resolved.found) {
          limiter.recordLoginFailure(clientIp, resetLockKey);
          return sendJson(res, 404, authError('AUTH_ACCOUNT_NOT_FOUND', 'username', 'Không tìm thấy tài khoản hoặc Email này.'));
        }
        const pVal = validatePassword(body.newPassword, {
          username: resolved.username,
          email: resolved.email,
          confirmPassword: body.confirmPassword,
          checkWeak: true
        });
        if (!pVal.ok) return sendJson(res, 400, pVal.err);

        const isRecovery = RECOVERY_CODE_RE.test(rawCode.toUpperCase());
        const resetRes = await callInternalRpc('rpc_internal_confirm_reset', {
          userId: resolved.userId,
          code: isRecovery ? rawCode.toUpperCase() : rawCode,
          isRecoveryCode: isRecovery,
          newPassword: pVal.value
        });
        if (!resetRes.ok) {
          limiter.recordLoginFailure(clientIp, resetLockKey);
          return sendJson(res, 400, authError(resetRes.code || 'AUTH_OTP_INVALID', resetRes.field || 'otp', resetRes.message || 'Mã xác nhận không đúng hoặc đã hết hạn.', { remainingAttempts: resetRes.remainingAttempts }));
        }

        limiter.clearLoginFailure(clientIp, resetLockKey);
        limiter.clearLoginFailure(clientIp, rawId);
        limiter.clearLoginFailure(clientIp, resolved.username);
        limiter.revokeUserSessions(resolved.userId);
        return sendJson(res, 200, {
          ok: true,
          username: resolved.username,
          message: 'Đặt lại mật khẩu thành công! Tất cả phiên đăng nhập cũ đã được đăng xuất. Vui lòng đăng nhập lại.'
        });
      } catch {
        return sendJson(res, 503, authError('AUTH_SERVER_UNREACHABLE', 'general', 'Không thể đặt lại mật khẩu lúc này, vui lòng thử lại sau.'));
      }
    }

    // -------------------------------------------------------
    // 5. POST /api/auth/link-guest (Atomic Guest -> Email Account + Device Unlink)
    // -------------------------------------------------------
    if (pathname === '/api/auth/link-guest') {
      const authed = await getAuthedUser(req);
      if (!authed) return sendJson(res, 401, authError('AUTH_SESSION_EXPIRED', 'general', 'Phiên Khách không hợp lệ hoặc đã hết hạn.'));

      const uVal = validateUsername(body.username);
      if (!uVal.ok) return sendJson(res, 400, uVal.err);
      const eVal = validateEmail(body.email);
      if (!eVal.ok) return sendJson(res, 400, eVal.err);
      const pVal = validatePassword(body.password, {
        username: uVal.value,
        email: eVal.value,
        confirmPassword: body.confirmPassword,
        checkWeak: true
      });
      if (!pVal.ok) return sendJson(res, 400, pVal.err);

      try {
        const avail = await callInternalRpc('rpc_internal_check_availability', {
          username: uVal.value,
          email: eVal.value,
          excludeUserId: authed.user.id
        });
        if (!avail.ok) {
          return sendJson(res, 409, authError(avail.code || 'AUTH_USERNAME_TAKEN', avail.field || 'username', avail.message || 'Tên tài khoản hoặc Email đã tồn tại!'));
        }

        const recoveryCode = generateRecoveryCode();
        const salt = randomBytes(16).toString('hex');
        const recoveryHash = hashSecretWithSalt(recoveryCode, salt);

        const linkRes = await callInternalRpc('rpc_internal_link_guest', {
          userId: authed.user.id,
          username: uVal.value,
          email: eVal.value,
          password: pVal.value,
          guestDeviceId: String(body.guestDeviceId || ''),
          recoverySalt: salt,
          recoveryHash
        });
        if (!linkRes.ok) {
          return sendJson(res, 409, authError(linkRes.code || 'AUTH_LINK_FAILED', linkRes.field || 'general', linkRes.message || 'Không thể liên kết tài khoản lúc này.'));
        }

        // Issue fresh token pair for the newly linked account
        const loginRes = await nakamaRequest(
          '/v2/account/authenticate/email?create=false',
          'POST',
          { Authorization: basicAuth },
          { email: eVal.value, password: pVal.value }
        );

        return sendJson(res, 200, {
          ok: true,
          token: loginRes.json?.token || authed.token,
          refresh_token: loginRes.json?.refresh_token || '',
          userId: authed.user.id,
          username: uVal.value,
          email: eVal.value,
          maskedEmail: maskEmail(eVal.value),
          hasRealEmail: true,
          recoveryCode,
          message: `Liên kết thành công tài khoản '${uVal.value}'! Hãy lưu Mã Khôi Phục khẩn cấp.`
        });
      } catch {
        return sendJson(res, 503, authError('AUTH_SERVER_UNREACHABLE', 'general', 'Không thể liên kết tài khoản lúc này.'));
      }
    }

    // -------------------------------------------------------
    // 6. POST /api/auth/change-password (Authenticated)
    // -------------------------------------------------------
    if (pathname === '/api/auth/change-password') {
      const authed = await getAuthedUser(req);
      if (!authed) return sendJson(res, 401, authError('AUTH_SESSION_EXPIRED', 'general', 'Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.'));

      const oldPw = String(body.currentPassword ?? '');
      if (!oldPw) return sendJson(res, 400, authError('AUTH_PASSWORD_EMPTY', 'password', 'Vui lòng nhập mật khẩu hiện tại.'));

      try {
        const verified = await verifyCurrentPassword(authed.user.id, oldPw, 'Tài khoản Khách cần liên kết tài khoản trước khi đổi mật khẩu.', clientIp);
        if (!verified.ok) return sendJson(res, verified.status, verified.err);
        const { info } = verified;

        const pVal = validatePassword(body.newPassword, {
          username: info.username,
          email: info.email,
          confirmPassword: body.confirmPassword,
          checkWeak: true
        });
        if (!pVal.ok) return sendJson(res, 400, pVal.err);

        const chg = await callInternalRpc('rpc_internal_change_password', {
          userId: authed.user.id,
          newPassword: pVal.value
        });
        if (!chg.ok) {
          return sendJson(res, 400, authError(chg.code || 'AUTH_CHANGE_FAILED', 'general', chg.message || 'Không thể đổi mật khẩu.'));
        }

        const fresh = await nakamaRequest(
          '/v2/account/authenticate/email?create=false',
          'POST',
          { Authorization: basicAuth },
          { email: info.email, password: pVal.value }
        );
        limiter.revokeUserSessions(authed.user.id, fresh.json?.token || null);
        return sendJson(res, 200, {
          ok: true,
          token: fresh.json?.token || '',
          refresh_token: fresh.json?.refresh_token || '',
          message: 'Đổi mật khẩu thành công! Các thiết bị cũ đã được tự động đăng xuất.'
        });
      } catch {
        return sendJson(res, 503, authError('AUTH_SERVER_UNREACHABLE', 'general', 'Máy chủ đang bận, vui lòng thử lại sau.'));
      }
    }

    // -------------------------------------------------------
    // 7. POST /api/auth/update-email (Bind / Change Recovery Email)
    // -------------------------------------------------------
    if (pathname === '/api/auth/update-email') {
      const authed = await getAuthedUser(req);
      if (!authed) return sendJson(res, 401, authError('AUTH_SESSION_EXPIRED', 'general', 'Phiên đăng nhập đã hết hạn.'));

      const eVal = validateEmail(body.email);
      if (!eVal.ok) return sendJson(res, 400, eVal.err);
      const pw = String(body.currentPassword ?? '');
      if (!pw) return sendJson(res, 400, authError('AUTH_PASSWORD_EMPTY', 'password', 'Vui lòng nhập mật khẩu hiện tại để xác minh.'));

      try {
        const verified = await verifyCurrentPassword(authed.user.id, pw, 'Hãy liên kết tài khoản trước khi gắn Email.', clientIp);
        if (!verified.ok) return sendJson(res, verified.status, verified.err);

        const upd = await callInternalRpc('rpc_internal_update_email', {
          userId: authed.user.id,
          newEmail: eVal.value,
          password: pw
        });
        if (!upd.ok) {
          return sendJson(res, 409, authError(upd.code || 'AUTH_EMAIL_TAKEN', upd.field || 'email', upd.message || 'Email này đã được sử dụng bởi tài khoản khác.'));
        }
        return sendJson(res, 200, {
          ok: true,
          email: eVal.value,
          maskedEmail: maskEmail(eVal.value),
          hasRealEmail: true,
          message: `Đã gắn Email khôi phục ${maskEmail(eVal.value)} thành công!`
        });
      } catch {
        return sendJson(res, 503, authError('AUTH_SERVER_UNREACHABLE', 'general', 'Không thể cập nhật Email lúc này.'));
      }
    }

    // -------------------------------------------------------
    // 8. POST /api/auth/recovery-code (Generate/Rotate One-Time Backup Code)
    // -------------------------------------------------------
    if (pathname === '/api/auth/recovery-code') {
      const authed = await getAuthedUser(req);
      if (!authed) return sendJson(res, 401, authError('AUTH_SESSION_EXPIRED', 'general', 'Phiên đăng nhập đã hết hạn.'));
      const pw = String(body.currentPassword ?? '');
      if (!pw) return sendJson(res, 400, authError('AUTH_PASSWORD_EMPTY', 'password', 'Vui lòng nhập mật khẩu hiện tại để tạo Mã Khôi Phục mới.'));

      try {
        const verified = await verifyCurrentPassword(authed.user.id, pw, 'Hãy liên kết tài khoản trước khi tạo Mã Khôi Phục.', clientIp);
        if (!verified.ok) return sendJson(res, verified.status, verified.err);
        const recoveryCode = generateRecoveryCode();
        const salt = randomBytes(16).toString('hex');
        const recoveryHash = hashSecretWithSalt(recoveryCode, salt);
        await callInternalRpc('rpc_internal_rotate_recovery_code', {
          userId: authed.user.id,
          recoverySalt: salt,
          recoveryHash
        });
        return sendJson(res, 200, {
          ok: true,
          recoveryCode,
          message: 'Đã tạo Mã Khôi Phục 1 Lần mới (mã cũ đã bị hủy). Hãy lưu lại nơi an toàn!'
        });
      } catch {
        return sendJson(res, 503, authError('AUTH_SERVER_UNREACHABLE', 'general', 'Không thể tạo Mã Khôi Phục lúc này.'));
      }
    }

    // -------------------------------------------------------
    // 9. POST /api/auth/logout & /api/auth/logout-all
    // -------------------------------------------------------
    if (pathname === '/api/auth/logout') {
      const token = extractBearer(req);
      const refreshToken = String(body.refresh_token || '');
      if (token) {
        limiter.revokeSingleSessionToken(token);
        await nakamaRequest('/v2/session/logout', 'POST', { Authorization: `Bearer ${token}` }, {
          token,
          refresh_token: refreshToken
        }).catch(() => {});
      }
      return sendJson(res, 200, { ok: true, message: 'Đã đăng xuất an toàn.' });
    }

    if (pathname === '/api/auth/logout-all') {
      const authed = await getAuthedUser(req);
      if (!authed) return sendJson(res, 401, authError('AUTH_SESSION_EXPIRED', 'general', 'Phiên đăng nhập đã hết hạn.'));
      try {
        await callInternalRpc('rpc_internal_logout_all', { userId: authed.user.id });
        limiter.revokeUserSessions(authed.user.id);
        return sendJson(res, 200, { ok: true, message: 'Đã thu hồi toàn bộ phiên đăng nhập trên tất cả thiết bị!' });
      } catch {
        return sendJson(res, 503, authError('AUTH_SERVER_UNREACHABLE', 'general', 'Không thể đăng xuất các thiết bị lúc này.'));
      }
    }

    // -------------------------------------------------------
    // 10. POST /api/auth/status (Masked email + recovery status)
    // -------------------------------------------------------
    if (pathname === '/api/auth/status') {
      const authed = await getAuthedUser(req);
      if (!authed) return sendJson(res, 401, authError('AUTH_SESSION_EXPIRED', 'general', 'Phiên đăng nhập đã hết hạn.'));
      try {
        const info = await callInternalRpc('rpc_internal_get_account_status', { userId: authed.user.id });
        return sendJson(res, 200, {
          ok: true,
          userId: authed.user.id,
          username: info.username || authed.user.username || '',
          hasRealEmail: Boolean(info.hasRealEmail),
          maskedEmail: info.hasRealEmail ? maskEmail(info.email) : '',
          hasRecoveryCode: Boolean(info.hasRecoveryCode)
        });
      } catch {
        return sendJson(res, 503, authError('AUTH_SERVER_UNREACHABLE', 'general', 'Không thể kiểm tra thông tin tài khoản.'));
      }
    }

    return sendJson(res, 404, authError('NOT_FOUND', 'general', 'Endpoint xác thực không tồn tại.'));
  };
}
