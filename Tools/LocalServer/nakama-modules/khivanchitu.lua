local nk = require("nakama")

local SYSTEM_USER_ID = "00000000-0000-0000-0000-000000000000"
local COLLECTION_SOCIAL        = "khivan_social"
local COLLECTION_NAMES         = "khivan_names"
local COLLECTION_CLOUD         = "khivan_cloud_saves"
local COLLECTION_CLOUD_HISTORY = "khivan_cloud_history"
local COLLECTION_CLOUD_TRASH   = "khivan_cloud_trash"
local COLLECTION_PROFILE       = "khivan_profiles"
local COLLECTION_AUTH          = "khivan_accounts"
local COLLECTION_EMAIL         = "khivan_emails"
local COLLECTION_USER_META     = "khivan_user_meta"

local CHAT_RATE_LIMIT_MS         = 2500
local DM_RATE_LIMIT_MS           = 1500
local MAX_SLOT_BYTES             = 131072
local SNAPSHOT_INTERVAL_MS       = 30 * 60 * 1000
local MAX_ROLLING_SNAPSHOTS      = 5
local TRASH_RETENTION_MS         = 7 * 24 * 60 * 60 * 1000
local MAX_HOPHAP_DAILY_ASSISTS   = 15
local ONLINE_PRESENCE_TTL_MS     = 35000
local PRESENCE_WRITE_THROTTLE_MS = 10000
local DUEL_TARGET_COOLDOWN_GAP_MS = 5000

-- =========================================================
-- 1. LEADERBOARDS (AUTHORITATIVE SERVER-VALIDATED BOARDS)
-- =========================================================
local function ensure_leaderboards()
    local boards = {
        { id = "luc_chien",    sort = "desc", operator = "set" },
        { id = "thien_kieu",   sort = "desc", operator = "set" },
        { id = "van_yeu_thap", sort = "desc", operator = "set" },
        { id = "tram_yeu",     sort = "desc", operator = "set" },
        { id = "dan_tong",     sort = "desc", operator = "set" }
    }
    for _, b in ipairs(boards) do
        pcall(function()
            -- authoritative = true so only server RPC rpc_submit_leaderboards can write records
            nk.leaderboard_create(b.id, true, b.sort, b.operator, nil, { game = "KhiVanChiTu" })
        end)
    end
end

local function read_storage_full(collection, key, user_id)
    local objs = nk.storage_read({{ collection = collection, key = key, user_id = user_id or SYSTEM_USER_ID }})
    if objs and #objs > 0 then
        return objs[1].value, objs[1].version
    end
    return nil, nil
end

local function read_storage(collection, key, user_id)
    local val, _ = read_storage_full(collection, key, user_id)
    return val
end

local function write_storage(collection, key, value, user_id, perm_read, version)
    nk.storage_write({{
        collection = collection,
        key = key,
        user_id = user_id or SYSTEM_USER_ID,
        value = value,
        version = version,
        permission_read = perm_read ~= nil and perm_read or 0,
        permission_write = 0
    }})
end

local function update_storage_atomic(collection, key, user_id, perm_read, mutator, max_retries)
    local retries = max_retries or 4
    for _ = 1, retries do
        local current, ver = read_storage_full(collection, key, user_id)
        local next_val, ok_flag, err_or_meta = mutator(current)
        if ok_flag == false then
            return false, err_or_meta, next_val
        end
        local write_ok = pcall(function()
            write_storage(collection, key, next_val, user_id, perm_read, ver or "*")
        end)
        if write_ok then
            return true, err_or_meta, next_val
        end
    end
    return false, "concurrent_conflict", nil
end

local function is_valid_uuid(s)
    if type(s) ~= "string" then return false end
    return string.match(s, "^%x%x%x%x%x%x%x%x%-%x%x%x%x%-%x%x%x%x%-%x%x%x%x%-%x%x%x%x%x%x%x%x%x%x%x%x$") ~= nil
end

local function require_internal_only(context)
    if context and context.user_id and context.user_id ~= "" then
        return false
    end
    return true
end

local function check_and_mark_chat_cooldown(user_id, cooldown_ms)
    if not user_id or user_id == "" then return false, 0 end
    local now_ms = nk.time()
    local cd, ver = read_storage_full(COLLECTION_SOCIAL, "chat_cooldown", user_id)
    local prev_ms = (cd and tonumber(cd.ts)) or 0
    if (now_ms - prev_ms) < cooldown_ms then
        return false, now_ms
    end
    local write_ok = pcall(function()
        write_storage(COLLECTION_SOCIAL, "chat_cooldown", { ts = now_ms }, user_id, 0, ver or "*")
    end)
    if not write_ok then
        -- Concurrent request won the OCC race; deny to prevent rate-limit bypass
        return false, now_ms
    end
    return true, now_ms
end

-- =========================================================
-- 2. VIETNAMESE DIACRITIC FOLDING, UNICODE GUARD & PROFANITY
-- =========================================================
local VN_MAP = {
    ["à"]="a",["á"]="a",["ạ"]="a",["ả"]="a",["ã"]="a",["â"]="a",["ầ"]="a",["ấ"]="a",["ậ"]="a",["ẩ"]="a",["ẫ"]="a",["ă"]="a",["ằ"]="a",["ắ"]="a",["ặ"]="a",["ẳ"]="a",["ẵ"]="a",
    ["À"]="a",["Á"]="a",["Ạ"]="a",["Ả"]="a",["Ã"]="a",["Â"]="a",["Ầ"]="a",["Ấ"]="a",["Ậ"]="a",["Ẩ"]="a",["Ẫ"]="a",["Ă"]="a",["Ằ"]="a",["Ắ"]="a",["Ặ"]="a",["Ẳ"]="a",["Ẵ"]="a",
    ["è"]="e",["é"]="e",["ẹ"]="e",["ẻ"]="e",["ẽ"]="e",["ê"]="e",["ề"]="e",["ế"]="e",["ệ"]="e",["ể"]="e",["ễ"]="e",
    ["È"]="e",["É"]="e",["Ẹ"]="e",["Ẻ"]="e",["Ẽ"]="e",["Ê"]="e",["Ề"]="e",["Ế"]="e",["Ệ"]="e",["Ể"]="e",["Ễ"]="e",
    ["ì"]="i",["í"]="i",["ị"]="i",["ỉ"]="i",["ĩ"]="i",["Ì"]="i",["Í"]="i",["Ị"]="i",["Ỉ"]="i",["Ĩ"]="i",
    ["ò"]="o",["ó"]="o",["ọ"]="o",["ỏ"]="o",["õ"]="o",["ô"]="o",["ồ"]="o",["ố"]="o",["ộ"]="o",["ổ"]="o",["ỗ"]="o",["ơ"]="o",["ờ"]="o",["ớ"]="o",["ợ"]="o",["ở"]="o",["ỡ"]="o",
    ["Ò"]="o",["Ó"]="o",["Ọ"]="o",["Ỏ"]="o",["Õ"]="o",["Ô"]="o",["Ồ"]="o",["Ố"]="o",["Ộ"]="o",["Ổ"]="o",["Ỗ"]="o",["Ơ"]="o",["Ờ"]="o",["Ớ"]="o",["Ợ"]="o",["Ở"]="o",["Ỡ"]="o",
    ["ù"]="u",["ú"]="u",["ụ"]="u",["ủ"]="u",["ũ"]="u",["ư"]="u",["ừ"]="u",["ứ"]="u",["ự"]="u",["ử"]="u",["ữ"]="u",
    ["Ù"]="u",["Ú"]="u",["Ụ"]="u",["Ủ"]="u",["Ũ"]="u",["Ư"]="u",["Ừ"]="u",["Ứ"]="u",["Ự"]="u",["Ử"]="u",["Ữ"]="u",
    ["ỳ"]="y",["ý"]="y",["ỵ"]="y",["ỷ"]="y",["ỹ"]="y",["Ỳ"]="y",["Ý"]="y",["Ỵ"]="y",["Ỷ"]="y",["Ỹ"]="y",
    ["đ"]="d",["Đ"]="d"
}

-- Strip zero-width format chars, BiDi overrides, combining diacritical marks (NFD bypass), control chars, and UI Toolkit Rich Text angle brackets
local function strip_invisible_and_controls(s)
    if not s or s == "" then return "" end
    local out = tostring(s)
    -- UTF-8 sequences for U+200B..U+200F, U+202A..U+202E, U+2060, U+FEFF
    out = string.gsub(out, "\226\128[\139-\143]", "")
    out = string.gsub(out, "\226\128[\170-\174]", "")
    out = string.gsub(out, "\226\129\160", "")
    out = string.gsub(out, "\239\187\191", "")
    -- Strip C0 control chars except space
    out = string.gsub(out, "[%z\1-\8\11\12\14-\31\127]", "")
    return out
end

local function strip_rich_text_tags(s)
    local out = strip_invisible_and_controls(s)
    out = string.gsub(out, "[<>]", "")
    return out
end

local function fold_vietnamese_ascii(s)
    if not s or s == "" then return "" end
    local out = strip_invisible_and_controls(s)
    -- Strip NFD combining marks (U+0300..U+036F -> UTF-8 \204[\128-\191] and \205[\128-\175])
    out = string.gsub(out, "\204[\128-\191]", "")
    out = string.gsub(out, "\205[\128-\175]", "")
    -- Single-pass UTF-8 codepoint table lookup (replaces 134 sequential string.gsub scans!)
    out = string.gsub(out, "[\194-\244][\128-\191]+", VN_MAP)
    return string.lower(out)
end

local function trim_collapse_spaces(s)
    if not s then return "" end
    s = strip_invisible_and_controls(s)
    s = string.gsub(s, "^%s+", "")
    s = string.gsub(s, "%s+$", "")
    s = string.gsub(s, "%s+", " ")
    return s
end

local function utf8_len_approx(s)
    local _, count = string.gsub(s, "[^\128-\193]", "")
    return count
end

local function utf8_truncate(s, max_chars)
    if not s or s == "" then return "" end
    local count = 0
    local i = 1
    local len = #s
    while i <= len do
        local b = string.byte(s, i)
        local step = 1
        if b >= 240 then step = 4
        elseif b >= 224 then step = 3
        elseif b >= 192 then step = 2
        end
        count = count + 1
        if count > max_chars then
            return string.sub(s, 1, i - 1)
        end
        i = i + step
    end
    return s
end

-- Normalized ASCII bad-word roots & abbreviations (synced with RemakeTextSanitizer.cs)
local BAD_WORDS_EXACT = {
    "dm", "dmm", "dkm", "dcm", "dcmm", "vcl", "vl", "vkl", "clgt", "cc", "loz", "l0n",
    "c4c", "cak", "dit", "djt", "d3o", "cave", "occho",
    "fuck", "fck", "shit", "bitch", "asshole", "dick", "pussy", "cunt", "bastard"
}

local BAD_WORDS_VN_ACCENTED = {
    "cặc", "CẶC", "Cặc", "lồn", "LỒN", "Lồn", "đĩ", "ĐĨ", "Đĩ", "đụ", "ĐỤ", "Đụ",
    "đéo", "ĐÉO", "Đéo", "buồi", "BUỒI", "Buồi", "địt", "ĐỊT", "Địt", "lìn", "LÌN"
}

local BAD_PHRASES_COMPACT = {
    "ditme", "djtme", "duma", "dume", "concho", "occho", "vailon", "vaicac", "caiconcac",
    "conmemay", "chchet", "motherfucker", "fuckyou"
}

local RESERVED_NAMES = {
    "admin", "administrator", "gm", "gamemaster", "moderator", "hethong", "thiendao", "system", "support", "dev"
}

local BAD_SET = {}
for _, w in ipairs(BAD_WORDS_EXACT) do BAD_SET[w] = true end

local BAD_VN_SET = {}
for _, vw in ipairs(BAD_WORDS_VN_ACCENTED) do BAD_VN_SET[vw] = true end

local function contains_bad_word(text)
    local clean = strip_invisible_and_controls(text)
    if clean == "" then return false end
    -- Match accented Vietnamese profanity on whole word tokens so normal words ("đụng", "đục", "đĩa", "lồng") are never blocked
    local vn_spaced = string.gsub(clean, "[%s%.,%!%?%;%:%(%)[%]%{%}%-%_%*%+%~%|%/%\\%\"%'`]+", " ")
    for tok in string.gmatch(vn_spaced, "%S+") do
        if BAD_VN_SET[tok] then return true end
    end
    local ascii = fold_vietnamese_ascii(clean)
    local norm = string.gsub(ascii, "0", "o")
    norm = string.gsub(norm, "1", "i")
    norm = string.gsub(norm, "3", "e")
    norm = string.gsub(norm, "4", "a")
    norm = string.gsub(norm, "[%.%-%_%*%+%~%|%/%\\%!%?%,%;%:%(%)%[%]%{%}]", " ")
    for token in string.gmatch(norm, "%w+") do
        if BAD_SET[token] then return true end
    end
    for alpha in string.gmatch(ascii, "%a+") do
        if BAD_SET[alpha] then return true end
    end
    local compact = string.gsub(norm, "%s+", "")
    for _, p in ipairs(BAD_PHRASES_COMPACT) do
        if string.find(compact, p, 1, true) then return true end
    end
    if string.find(" " .. norm .. " ", " d m ", 1, true) or
       string.find(" " .. norm .. " ", " v l ", 1, true) or
       string.find(" " .. norm .. " ", " v c l ", 1, true) or
       string.find(" " .. norm .. " ", " d k m ", 1, true) then
        return true
    end
    return false
end

local function sanitize_chat_message(raw)
    local msg = trim_collapse_spaces(strip_rich_text_tags(tostring(raw or "")))
    if msg == "" then return "", true, "empty_message" end
    msg = utf8_truncate(msg, 180)

    local ascii_check = fold_vietnamese_ascii(msg)
    if string.find(ascii_check, "(.)%1%1%1%1%1%1") then
        return "", true, "spam_repeated_chars"
    end

    local words = {}
    local masked_count = 0
    local total_words = 0
    for tok in string.gmatch(msg, "%S+") do
        total_words = total_words + 1
        if contains_bad_word(tok) then
            table.insert(words, "***")
            masked_count = masked_count + 1
        else
            table.insert(words, tok)
        end
    end
    local rebuilt = table.concat(words, " ")

    if contains_bad_word(rebuilt) then
        if total_words <= 3 then
            return "***", true, "profanity_blocked"
        end
        rebuilt = string.gsub(rebuilt, "[dđDĐ]%s*[%.%-%_]*%s*[mM]", "***")
        rebuilt = string.gsub(rebuilt, "[vV]%s*[%.%-%_]*%s*[lL]", "***")
        if contains_bad_word(rebuilt) then
            return "***", true, "profanity_blocked"
        end
    end

    if total_words > 0 and (masked_count == total_words or (total_words <= 3 and masked_count >= 2)) then
        return "***", true, "profanity_blocked"
    end
    return rebuilt, false, nil
end

local function validate_dao_name(raw_name)
    local clean = trim_collapse_spaces(strip_rich_text_tags(tostring(raw_name or "")))
    local ulen = utf8_len_approx(clean)
    if ulen < 3 then
        return nil, nil, "Đạo hiệu phải có tối thiểu 3 ký tự."
    end
    if ulen > 16 then
        return nil, nil, "Đạo hiệu tối đa 16 ký tự."
    end

    local ascii = fold_vietnamese_ascii(clean)
    if string.find(ascii, "[^a-z0-9 ]") then
        return nil, nil, "Đạo hiệu không được chứa ký tự đặc biệt."
    end

    local _, letter_count = string.gsub(ascii, "[a-z]", "")
    if letter_count < 2 then
        return nil, nil, "Đạo hiệu phải có ít nhất 2 chữ cái hợp nghĩa."
    end

    if string.find(ascii, "^%d+$") then
        return nil, nil, "Đạo hiệu không được chỉ gồm chữ số."
    end

    local nospace = string.gsub(ascii, "%s+", "")
    if string.find(nospace, "(.)%1%1%1") then
        return nil, nil, "Đạo hiệu chứa ký tự lặp vô nghĩa."
    end

    for _, res in ipairs(RESERVED_NAMES) do
        if nospace == res or string.find(nospace, res, 1, true) == 1 then
            return nil, nil, "Đạo hiệu này thuộc danh xưng hệ thống, không thể đặt."
        end
    end

    if contains_bad_word(clean) then
        return nil, nil, "Đạo hiệu chứa từ ngữ không phù hợp thuần phong mỹ tục."
    end

    local name_key = "name_" .. nospace
    return clean, name_key, nil
end

-- =========================================================
-- 3. INTERNAL SERVER-ONLY AUTH, EMAIL, OTP & RECOVERY RPCS
-- =========================================================
local function lookup_user_sql(identifier)
    local rows = nil
    pcall(function()
        rows = nk.sql_query(
            "SELECT id, username, COALESCE(email, '') AS email, CASE WHEN disable_time > '1970-01-01 00:00:00+00' THEN 1 ELSE 0 END AS banned FROM users WHERE LOWER(username) = $1 OR LOWER(email) = $1 LIMIT 1",
            { identifier }
        )
    end)
    if rows and #rows > 0 then
        return rows[1]
    end
    return nil
end

local function lookup_user_by_id_sql(user_id)
    local rows = nil
    pcall(function()
        rows = nk.sql_query(
            "SELECT id, username, COALESCE(email, '') AS email, CASE WHEN disable_time > '1970-01-01 00:00:00+00' THEN 1 ELSE 0 END AS banned FROM users WHERE id = $1 LIMIT 1",
            { user_id }
        )
    end)
    if rows and #rows > 0 then
        return rows[1]
    end
    return nil
end

local function rpc_internal_check_availability(context, payload)
    if not require_internal_only(context) then
        return nk.json_encode({ ok = false, error = "forbidden" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" then
        return nk.json_encode({ ok = false, code = "INVALID_PAYLOAD", field = "general", message = "Dữ liệu không hợp lệ." })
    end
    local uname = string.lower(trim_collapse_spaces(tostring(req.username or "")))
    local email = string.lower(trim_collapse_spaces(tostring(req.email or "")))
    local exclude = tostring(req.excludeUserId or "")

    if uname ~= "" then
        local existingAcc = read_storage(COLLECTION_AUTH, "acc_" .. uname, SYSTEM_USER_ID)
        if existingAcc and existingAcc.ownerId and existingAcc.ownerId ~= exclude then
            return nk.json_encode({ ok = false, code = "AUTH_USERNAME_TAKEN", field = "username", message = "Tên tài khoản đã tồn tại! Hãy chọn tên khác hoặc chuyển sang tab Đăng Nhập." })
        end
        local uRow = lookup_user_sql(uname)
        if uRow and uRow.id ~= exclude then
            return nk.json_encode({ ok = false, code = "AUTH_USERNAME_TAKEN", field = "username", message = "Tên tài khoản đã tồn tại! Hãy chọn tên khác hoặc chuyển sang tab Đăng Nhập." })
        end
    end

    if email ~= "" then
        local existingEmail = read_storage(COLLECTION_EMAIL, "email_" .. email, SYSTEM_USER_ID)
        if existingEmail and existingEmail.ownerId and existingEmail.ownerId ~= exclude then
            return nk.json_encode({ ok = false, code = "AUTH_EMAIL_TAKEN", field = "email", message = "Email này đã được đăng ký! Hãy dùng Email khác hoặc bấm Quên mật khẩu." })
        end
        local eRow = lookup_user_sql(email)
        if eRow and eRow.id ~= exclude then
            return nk.json_encode({ ok = false, code = "AUTH_EMAIL_TAKEN", field = "email", message = "Email này đã được đăng ký! Hãy dùng Email khác hoặc bấm Quên mật khẩu." })
        end
    end

    return nk.json_encode({ ok = true })
end

local function rpc_internal_register_meta(context, payload)
    if not require_internal_only(context) then
        return nk.json_encode({ ok = false, error = "forbidden" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.userId) then
        return nk.json_encode({ ok = false, code = "INVALID_PAYLOAD", field = "general", message = "Dữ liệu tài khoản không hợp lệ." })
    end

    local user_id = req.userId
    local uname = string.lower(trim_collapse_spaces(tostring(req.username or "")))
    local email = string.lower(trim_collapse_spaces(tostring(req.email or "")))
    local has_real_email = req.hasRealEmail == true and email ~= "" and not string.find(email, "@kvct%.local$")

    local acc_key = "acc_" .. uname
    local existingAcc = read_storage(COLLECTION_AUTH, acc_key, SYSTEM_USER_ID)
    if existingAcc and existingAcc.ownerId and existingAcc.ownerId ~= user_id then
        return nk.json_encode({ ok = false, code = "AUTH_USERNAME_TAKEN", field = "username", message = "Tên tài khoản vừa có người đăng ký!" })
    end

    local write_ok = pcall(function()
        if not existingAcc then
            write_storage(COLLECTION_AUTH, acc_key, { ownerId = user_id, username = uname, createdAt = nk.time() }, SYSTEM_USER_ID, 0, "*")
        end
        if has_real_email then
            local em_key = "email_" .. email
            local existingEm = read_storage(COLLECTION_EMAIL, em_key, SYSTEM_USER_ID)
            if not existingEm then
                write_storage(COLLECTION_EMAIL, em_key, { ownerId = user_id, username = uname, email = email, createdAt = nk.time() }, SYSTEM_USER_ID, 0, "*")
            end
        end
        local prevMeta = read_storage(COLLECTION_USER_META, "meta", user_id) or {}
        prevMeta.username = uname
        prevMeta.email = email
        prevMeta.hasRealEmail = has_real_email
        if req.recoveryHash and req.recoveryHash ~= "" then
            prevMeta.recoverySalt = tostring(req.recoverySalt or "")
            prevMeta.recoveryHash = tostring(req.recoveryHash or "")
        end
        prevMeta.minSessionEpoch = tonumber(prevMeta.minSessionEpoch) or 1
        prevMeta.updatedAtMs = nk.time()
        write_storage(COLLECTION_USER_META, "meta", prevMeta, user_id, 0)
    end)

    if not write_ok then
        return nk.json_encode({ ok = false, code = "AUTH_USERNAME_TAKEN", field = "username", message = "Tên tài khoản hoặc Email vừa được người khác đăng ký!" })
    end
    return nk.json_encode({ ok = true, userId = user_id, username = uname })
end

local function rpc_internal_resolve_login(context, payload)
    if not require_internal_only(context) then
        return nk.json_encode({ ok = false, error = "forbidden" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" then
        return nk.json_encode({ found = false })
    end
    local ident = string.lower(trim_collapse_spaces(tostring(req.identifier or "")))
    if ident == "" then return nk.json_encode({ found = false }) end

    local user_id = nil
    local username = ""
    local email = ""
    local banned = false

    -- 1. Check COLLECTION_EMAIL if looks like email
    if string.find(ident, "@", 1, true) then
        local emRec = read_storage(COLLECTION_EMAIL, "email_" .. ident, SYSTEM_USER_ID)
        if emRec and emRec.ownerId then
            user_id = emRec.ownerId
            username = emRec.username or ""
            email = emRec.email or ident
        end
    else
        local accRec = read_storage(COLLECTION_AUTH, "acc_" .. ident, SYSTEM_USER_ID)
        if accRec and accRec.ownerId then
            user_id = accRec.ownerId
            username = accRec.username or ident
        end
    end

    -- 2. Verify/hydrate against Nakama users SQL table (handles legacy accounts too)
    local row = user_id and lookup_user_by_id_sql(user_id) or lookup_user_sql(ident)
    if not row then
        return nk.json_encode({ found = false })
    end

    user_id = row.id
    if username == "" then username = row.username or "" end
    if row.email and row.email ~= "" then email = string.lower(row.email) end
    banned = (tonumber(row.banned) or 0) == 1

    local meta = read_storage(COLLECTION_USER_META, "meta", user_id)
    if meta then
        if meta.username and meta.username ~= "" then username = meta.username end
        if meta.email and meta.email ~= "" and email == "" then email = string.lower(meta.email) end
    end

    local has_real_email = (email ~= "" and not string.find(email, "@kvct%.local$"))
    return nk.json_encode({
        found = true,
        userId = user_id,
        username = username,
        email = email,
        hasRealEmail = has_real_email,
        banned = banned
    })
end

local function rpc_internal_upgrade_legacy_account(context, payload)
    if not require_internal_only(context) then
        return nk.json_encode({ ok = false, error = "forbidden" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.userId) then
        return nk.json_encode({ ok = false })
    end
    local uid = req.userId
    local uname = string.lower(trim_collapse_spaces(tostring(req.username or "")))
    local email = string.lower(trim_collapse_spaces(tostring(req.email or "")))
    local pw = tostring(req.password or "")
    local legacy_id = tostring(req.legacyCustomId or "")

    local link_ok = pcall(function()
        nk.link_email(uid, email, pw)
    end)
    if link_ok then
        if uname ~= "" then
            pcall(function() nk.account_update_id(uid, nil, uname) end)
        end
        if legacy_id ~= "" then
            pcall(function() nk.unlink_custom(uid, legacy_id) end)
        end
        local meta = read_storage(COLLECTION_USER_META, "meta", uid) or {}
        meta.username = uname
        meta.email = email
        meta.hasRealEmail = not string.find(email, "@kvct%.local$")
        meta.upgradedFromLegacyAt = nk.time()
        write_storage(COLLECTION_USER_META, "meta", meta, uid, 0)
        return nk.json_encode({ ok = true })
    end
    return nk.json_encode({ ok = false })
end

local function rpc_internal_link_guest(context, payload)
    if not require_internal_only(context) then
        return nk.json_encode({ ok = false, error = "forbidden" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.userId) then
        return nk.json_encode({ ok = false, code = "INVALID_PAYLOAD", field = "general", message = "Dữ liệu liên kết không hợp lệ." })
    end

    local uid = req.userId
    local uname = string.lower(trim_collapse_spaces(tostring(req.username or "")))
    local email = string.lower(trim_collapse_spaces(tostring(req.email or "")))
    local pw = tostring(req.password or "")
    local guest_dev = tostring(req.guestDeviceId or "")

    -- Step 1: Link bcrypt email to existing Guest user
    local linked = pcall(function()
        nk.link_email(uid, email, pw)
    end)
    if not linked then
        return nk.json_encode({ ok = false, code = "AUTH_EMAIL_TAKEN", field = "email", message = "Email này đã được liên kết với tài khoản khác!" })
    end

    -- Step 2: Update Nakama username (rollback email link if username collision)
    local old_acc = nil
    pcall(function() old_acc = nk.account_get_id(uid) end)
    local old_uname = (old_acc and old_acc.user and old_acc.user.username) or nil
    local renamed = pcall(function()
        nk.account_update_id(uid, nil, uname)
    end)
    if not renamed then
        pcall(function() nk.unlink_email(uid, email) end)
        return nk.json_encode({ ok = false, code = "AUTH_USERNAME_TAKEN", field = "username", message = "Tên tài khoản này đã có người sử dụng!" })
    end

    -- Step 3: Reserve account + email metadata (rollback username, auth records & email link on race)
    local wrote_acc = false
    local wrote_email = false
    local meta_ok = pcall(function()
        write_storage(COLLECTION_AUTH, "acc_" .. uname, { ownerId = uid, username = uname, createdAt = nk.time() }, SYSTEM_USER_ID, 0, "*")
        wrote_acc = true
        write_storage(COLLECTION_EMAIL, "email_" .. email, { ownerId = uid, username = uname, email = email, createdAt = nk.time() }, SYSTEM_USER_ID, 0, "*")
        wrote_email = true
        write_storage(COLLECTION_USER_META, "meta", {
            username = uname,
            email = email,
            hasRealEmail = true,
            recoverySalt = tostring(req.recoverySalt or ""),
            recoveryHash = tostring(req.recoveryHash or ""),
            minSessionEpoch = 1,
            updatedAtMs = nk.time()
        }, uid, 0)
    end)
    if not meta_ok then
        if wrote_email then
            pcall(function() nk.storage_delete({{ collection = COLLECTION_EMAIL, key = "email_" .. email, user_id = SYSTEM_USER_ID }}) end)
        end
        if wrote_acc then
            pcall(function() nk.storage_delete({{ collection = COLLECTION_AUTH, key = "acc_" .. uname, user_id = SYSTEM_USER_ID }}) end)
        end
        if old_uname and old_uname ~= "" then
            pcall(function() nk.account_update_id(uid, nil, old_uname) end)
        end
        pcall(function() nk.unlink_email(uid, email) end)
        return nk.json_encode({ ok = false, code = "AUTH_USERNAME_TAKEN", field = "username", message = "Tên tài khoản hoặc Email vừa có người khác đăng ký!" })
    end

    -- Step 4: CRITICAL — Unlink ALL device IDs (and explicit guestDeviceId) so Guest button can NEVER hijack the linked account!
    if guest_dev ~= "" then
        pcall(function() nk.unlink_device(uid, guest_dev) end)
    end
    pcall(function()
        local acc = nk.account_get_id(uid)
        if acc and acc.devices then
            for _, dev in ipairs(acc.devices) do
                if dev.id and dev.id ~= "" then
                    pcall(function() nk.unlink_device(uid, dev.id) end)
                end
            end
        end
    end)

    return nk.json_encode({ ok = true, userId = uid, username = uname, email = email })
end

local function rpc_internal_set_otp(context, payload)
    if not require_internal_only(context) then
        return nk.json_encode({ ok = false, error = "forbidden" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.userId) then
        return nk.json_encode({ ok = false })
    end
    local otp_salt = tostring(req.otpSalt or "")
    local otp_hash = tostring(req.otpHash or "")
    local otp_exp = tonumber(req.expiresAtMs) or (nk.time() + 600000)
    update_storage_atomic(COLLECTION_USER_META, "meta", req.userId, 0, function(meta)
        local m = meta or {}
        m.otpSalt = otp_salt
        m.otpHash = otp_hash
        m.otpExpiresAtMs = otp_exp
        m.otpAttemptsLeft = 5
        return m, true, nil
    end)
    return nk.json_encode({ ok = true })
end

local function update_user_email_password(uid, new_email, new_password)
    local row = lookup_user_by_id_sql(uid)
    local old_email = row and row.email or ""
    local target_email = (new_email and new_email ~= "") and new_email or old_email
    if target_email == "" then
        local uname = (row and row.username) or uid
        target_email = string.lower(uname) .. "@kvct.local"
    end
    -- Guard BEFORE unlinking old email so a duplicate target email can never lock out the account
    if target_email ~= old_email then
        local existing_owner = read_storage(COLLECTION_EMAIL, "email_" .. target_email, SYSTEM_USER_ID)
        if existing_owner and existing_owner.ownerId and existing_owner.ownerId ~= uid then
            return false, target_email, old_email
        end
        local sql_ok, sql_rows = pcall(function()
            return nk.sql_query("SELECT id FROM users WHERE email = $1 LIMIT 1", { target_email })
        end)
        if sql_ok and sql_rows and #sql_rows > 0 and sql_rows[1].id ~= uid then
            return false, target_email, old_email
        end
    end
    if old_email ~= "" then
        pcall(function() nk.unlink_email(uid, old_email) end)
    end
    local ok_link = pcall(function()
        nk.link_email(uid, target_email, new_password)
    end)
    return ok_link, target_email, old_email
end

local function rpc_internal_confirm_reset(context, payload)
    if not require_internal_only(context) then
        return nk.json_encode({ ok = false, error = "forbidden" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.userId) then
        return nk.json_encode({ ok = false, code = "INVALID_PAYLOAD", field = "otp", message = "Yêu cầu không hợp lệ." })
    end

    local uid = req.userId
    local code = tostring(req.code or "")
    local is_rec = req.isRecoveryCode == true
    local new_pw = tostring(req.newPassword or "")
    local now_ms = nk.time()

    -- Atomic OCC verification & burn: eliminates concurrent OTP brute-force race beyond 5 attempts!
    -- Return error table via update_storage_atomic's 3rd value so uncommitted OCC retries NEVER leak AUTH_OTP_INVALID!
    local target_email_hint = nil
    local atomic_ok, err_or_meta = update_storage_atomic(COLLECTION_USER_META, "meta", uid, 0, function(cur_meta)
        target_email_hint = nil
        local m = cur_meta or {}
        if is_rec then
            if not m.recoveryHash or m.recoveryHash == "" then
                return m, false, { ok = false, code = "AUTH_OTP_INVALID", field = "otp", message = "Tài khoản này chưa có Mã Khôi Phục 1 Lần." }
            end
            local cand = nk.sha256_hash((m.recoverySalt or "") .. ":" .. code)
            if cand ~= m.recoveryHash then
                return m, false, { ok = false, code = "AUTH_OTP_INVALID", field = "otp", message = "Mã Khôi Phục 1 Lần không chính xác." }
            end
            m.recoveryHash = ""
            m.recoverySalt = ""
            target_email_hint = m.email
            return m, true, nil
        else
            local exp = tonumber(m.otpExpiresAtMs) or 0
            local left = tonumber(m.otpAttemptsLeft) or 0
            if not m.otpHash or m.otpHash == "" or exp <= now_ms or left <= 0 then
                return m, false, { ok = false, code = "AUTH_OTP_EXPIRED", field = "otp", message = "Mã xác nhận 6 số đã hết hạn hoặc vượt quá 5 lần nhập sai. Hãy yêu cầu mã mới." }
            end
            local cand = nk.sha256_hash((m.otpSalt or "") .. ":" .. code)
            if cand ~= m.otpHash then
                local next_left = math.max(0, left - 1)
                m.otpAttemptsLeft = next_left
                if next_left <= 0 then
                    m.otpHash = ""
                    m.otpSalt = ""
                    m.otpExpiresAtMs = 0
                end
                -- MUST commit decremented attempt counter via OCC so parallel guesses cannot bypass 5-try cap!
                return m, true, {
                    ok = false,
                    code = "AUTH_OTP_INVALID",
                    field = "otp",
                    remainingAttempts = next_left,
                    message = "Mã xác nhận 6 số chưa đúng (còn " .. tostring(next_left) .. " lần thử)."
                }
            end
            m.otpHash = ""
            m.otpSalt = ""
            m.otpExpiresAtMs = 0
            m.otpAttemptsLeft = 0
            target_email_hint = m.email
            return m, true, nil
        end
    end, 16)

    if type(err_or_meta) == "table" then
        return nk.json_encode(err_or_meta)
    end
    if not atomic_ok then
        return nk.json_encode({ ok = false, code = "AUTH_OTP_EXPIRED", field = "otp", message = "Yêu cầu khôi phục đang xung đột, vui lòng thử lại sau giây lát." })
    end

    local updated, target_email = update_user_email_password(uid, target_email_hint, new_pw)
    if not updated then
        return nk.json_encode({ ok = false, code = "AUTH_RESET_FAILED", field = "general", message = "Không thể cập nhật mật khẩu lúc này." })
    end

    -- Retire any legacy custom_id & revoke all active sessions on every device
    pcall(function()
        local acc = nk.account_get_id(uid)
        if acc and acc.custom_id and acc.custom_id ~= "" then
            pcall(function() nk.unlink_custom(uid, acc.custom_id) end)
        end
    end)
    pcall(function() nk.session_logout(uid) end)

    update_storage_atomic(COLLECTION_USER_META, "meta", uid, 0, function(cur_meta)
        local m = cur_meta or {}
        m.email = target_email
        m.minSessionEpoch = (tonumber(m.minSessionEpoch) or 1) + 1
        m.updatedAtMs = nk.time()
        return m, true, nil
    end)

    return nk.json_encode({ ok = true })
end

local function rpc_internal_change_password(context, payload)
    if not require_internal_only(context) then
        return nk.json_encode({ ok = false, error = "forbidden" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.userId) then
        return nk.json_encode({ ok = false })
    end
    local uid = req.userId
    local updated = update_user_email_password(uid, nil, tostring(req.newPassword or ""))
    if not updated then
        return nk.json_encode({ ok = false, code = "AUTH_CHANGE_FAILED", message = "Không thể cập nhật mật khẩu." })
    end
    pcall(function() nk.session_logout(uid) end)
    update_storage_atomic(COLLECTION_USER_META, "meta", uid, 0, function(meta)
        local m = meta or {}
        m.minSessionEpoch = (tonumber(m.minSessionEpoch) or 1) + 1
        m.updatedAtMs = nk.time()
        return m, true, nil
    end)
    return nk.json_encode({ ok = true })
end

local function rpc_internal_update_email(context, payload)
    if not require_internal_only(context) then
        return nk.json_encode({ ok = false, error = "forbidden" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.userId) then
        return nk.json_encode({ ok = false })
    end
    local uid = req.userId
    local new_email = string.lower(trim_collapse_spaces(tostring(req.newEmail or "")))
    local pw = tostring(req.password or "")

    local existingEm = read_storage(COLLECTION_EMAIL, "email_" .. new_email, SYSTEM_USER_ID)
    if existingEm and existingEm.ownerId and existingEm.ownerId ~= uid then
        return nk.json_encode({ ok = false, code = "AUTH_EMAIL_TAKEN", field = "email", message = "Email này đã được gắn cho tài khoản khác!" })
    end
    local rowCheck = lookup_user_sql(new_email)
    if rowCheck and rowCheck.id ~= uid then
        return nk.json_encode({ ok = false, code = "AUTH_EMAIL_TAKEN", field = "email", message = "Email này đã được gắn cho tài khoản khác!" })
    end

    local meta = read_storage(COLLECTION_USER_META, "meta", uid) or {}
    local reserved_new = false
    if not existingEm then
        local reserve_ok = pcall(function()
            write_storage(COLLECTION_EMAIL, "email_" .. new_email, {
                ownerId = uid,
                username = meta.username or "",
                email = new_email,
                createdAt = nk.time()
            }, SYSTEM_USER_ID, 0, "*")
        end)
        if not reserve_ok then
            return nk.json_encode({ ok = false, code = "AUTH_EMAIL_TAKEN", field = "email", message = "Email này vừa được tài khoản khác sử dụng!" })
        end
        reserved_new = true
    end

    local updated, _, old_email = update_user_email_password(uid, new_email, pw)
    if not updated then
        if reserved_new then
            pcall(function()
                nk.storage_delete({{ collection = COLLECTION_EMAIL, key = "email_" .. new_email, user_id = SYSTEM_USER_ID }})
            end)
        end
        return nk.json_encode({ ok = false, code = "AUTH_EMAIL_TAKEN", field = "email", message = "Không thể cập nhật Email này." })
    end

    if old_email and old_email ~= "" and old_email ~= new_email then
        pcall(function()
            nk.storage_delete({{ collection = COLLECTION_EMAIL, key = "email_" .. old_email, user_id = SYSTEM_USER_ID }})
        end)
    end
    update_storage_atomic(COLLECTION_USER_META, "meta", uid, 0, function(cur_meta)
        local m = cur_meta or {}
        m.email = new_email
        m.hasRealEmail = true
        m.updatedAtMs = nk.time()
        return m, true, nil
    end)
    return nk.json_encode({ ok = true, email = new_email })
end

local function rpc_internal_rotate_recovery_code(context, payload)
    if not require_internal_only(context) then
        return nk.json_encode({ ok = false, error = "forbidden" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.userId) then
        return nk.json_encode({ ok = false })
    end
    local r_salt = tostring(req.recoverySalt or "")
    local r_hash = tostring(req.recoveryHash or "")
    update_storage_atomic(COLLECTION_USER_META, "meta", req.userId, 0, function(meta)
        local m = meta or {}
        m.recoverySalt = r_salt
        m.recoveryHash = r_hash
        m.updatedAtMs = nk.time()
        return m, true, nil
    end)
    return nk.json_encode({ ok = true })
end

local function rpc_internal_logout_all(context, payload)
    if not require_internal_only(context) then
        return nk.json_encode({ ok = false, error = "forbidden" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.userId) then
        return nk.json_encode({ ok = false })
    end
    pcall(function() nk.session_logout(req.userId) end)
    update_storage_atomic(COLLECTION_USER_META, "meta", req.userId, 0, function(meta)
        local m = meta or {}
        m.minSessionEpoch = (tonumber(m.minSessionEpoch) or 1) + 1
        m.updatedAtMs = nk.time()
        return m, true, nil
    end)
    return nk.json_encode({ ok = true })
end

local function rpc_internal_get_account_status(context, payload)
    if not require_internal_only(context) then
        return nk.json_encode({ ok = false, error = "forbidden" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.userId) then
        return nk.json_encode({ ok = false })
    end
    local row = lookup_user_by_id_sql(req.userId)
    local meta = read_storage(COLLECTION_USER_META, "meta", req.userId) or {}
    local email = (row and row.email and row.email ~= "") and string.lower(row.email) or (meta.email or "")
    local has_real = email ~= "" and not string.find(email, "@kvct%.local$")
    return nk.json_encode({
        ok = true,
        userId = req.userId,
        username = (meta.username and meta.username ~= "") and meta.username or (row and row.username or ""),
        email = email,
        hasRealEmail = has_real,
        hasRecoveryCode = (meta.recoveryHash ~= nil and meta.recoveryHash ~= "")
    })
end

-- =========================================================
-- 4. ACCOUNT REGISTRY METADATA & UNIQUE DAO NAME LOCK (HARDENED)
-- =========================================================
local function rpc_register_account_meta(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" then
        return nk.json_encode({ ok = false, error = "invalid_payload" })
    end
    local uname = string.lower(trim_collapse_spaces(tostring(req.username or "")))
    if #uname < 4 or #uname > 20 or string.find(uname, "[^a-z0-9_]") then
        return nk.json_encode({ ok = false, error = "Tên tài khoản cần 4–20 ký tự (a-z, 0-9, _)." })
    end
    local compact_uname = string.gsub(uname, "_", "")
    for _, res in ipairs(RESERVED_NAMES) do
        if compact_uname == res or string.find(compact_uname, res, 1, true) == 1 then
            return nk.json_encode({ ok = false, error = "Tên tài khoản này thuộc danh xưng hệ thống, không thể đăng ký." })
        end
    end
    if contains_bad_word(uname) then
        return nk.json_encode({ ok = false, error = "Tên tài khoản chứa từ ngữ không phù hợp thuần phong mỹ tục." })
    end

    local acc_key = "acc_" .. uname
    local existing = read_storage(COLLECTION_AUTH, acc_key, SYSTEM_USER_ID)
    if existing and existing.ownerId and existing.ownerId ~= context.user_id then
        return nk.json_encode({ ok = false, error = "Tên tài khoản này đã tồn tại! Vui lòng chọn tên khác hoặc chuyển sang Đăng Nhập." })
    end
    local sql_user = lookup_user_sql(uname)
    if sql_user and sql_user.id ~= context.user_id then
        return nk.json_encode({ ok = false, error = "Tên tài khoản này đã tồn tại! Vui lòng chọn tên khác hoặc chuyển sang Đăng Nhập." })
    end
    if req.checkOnly == true then
        return nk.json_encode({ ok = true, available = true, username = uname })
    end

    -- Enforce max 1 username per user_id (anti-squatting)
    local meta = read_storage(COLLECTION_USER_META, "meta", context.user_id)
    if meta and meta.username and meta.username ~= "" and meta.username ~= uname then
        return nk.json_encode({ ok = false, error = "Tài khoản này đã đăng ký tên '" .. meta.username .. "'." })
    end

    local write_ok = pcall(function()
        if not existing then
            write_storage(COLLECTION_AUTH, acc_key, { ownerId = context.user_id, username = uname, createdAt = nk.time() }, SYSTEM_USER_ID, 0, "*")
        end
        local m = meta or {}
        m.username = uname
        m.updatedAtMs = nk.time()
        write_storage(COLLECTION_USER_META, "meta", m, context.user_id, 0)
    end)
    if not write_ok then
        return nk.json_encode({ ok = false, error = "Tên tài khoản này vừa được người khác đăng ký!" })
    end
    return nk.json_encode({ ok = true, username = uname, userId = context.user_id })
end

local function rpc_claim_dao_name(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" then
        return nk.json_encode({ ok = false, error = "Dữ liệu đặt tên không hợp lệ." })
    end

    local slot_idx = math.floor(tonumber(req.slotIndex) or 0)
    if slot_idx < 0 or slot_idx > 2 then
        return nk.json_encode({ ok = false, error = "Ô nhân vật không hợp lệ (0..2)." })
    end

    local clean_name, name_key, val_err = validate_dao_name(req.daoName)
    if val_err then
        return nk.json_encode({ ok = false, error = val_err })
    end

    local existing, ver = read_storage_full(COLLECTION_NAMES, name_key, SYSTEM_USER_ID)
    if existing then
        if existing.ownerId == context.user_id and tonumber(existing.slotIndex) == slot_idx then
            return nk.json_encode({ ok = true, daoName = clean_name })
        end
        return nk.json_encode({ ok = false, error = "Đạo hiệu '" .. clean_name .. "' đã có đạo hữu khác sử dụng!" })
    end

    -- Atomic conditional claim FIRST (permission_read = 0 prevents scraping)
    local claim_ok = pcall(function()
        write_storage(COLLECTION_NAMES, name_key, {
            ownerId = context.user_id,
            slotIndex = slot_idx,
            daoName = clean_name,
            claimedAt = nk.time()
        }, SYSTEM_USER_ID, 0, ver or "*")
    end)
    if not claim_ok then
        return nk.json_encode({ ok = false, error = "Đạo hiệu '" .. clean_name .. "' vừa có đạo hữu khác đăng ký!" })
    end

    -- Auto-release previous name bound to this (user_id, slot_idx) so no user can squat >3 names
    local slot_owner_key = "slot_name_" .. tostring(slot_idx)
    local prev_slot_rec = read_storage(COLLECTION_NAMES, slot_owner_key, context.user_id)
    local prev_key_to_drop = (prev_slot_rec and prev_slot_rec.nameKey) or nil
    if not prev_key_to_drop and req.previousDaoName and req.previousDaoName ~= "" then
        local _, pk, _ = validate_dao_name(req.previousDaoName)
        prev_key_to_drop = pk
    end
    if prev_key_to_drop and prev_key_to_drop ~= name_key then
        local prev_val = read_storage(COLLECTION_NAMES, prev_key_to_drop, SYSTEM_USER_ID)
        if prev_val and prev_val.ownerId == context.user_id and tonumber(prev_val.slotIndex) == slot_idx then
            pcall(function()
                nk.storage_delete({{ collection = COLLECTION_NAMES, key = prev_key_to_drop, user_id = SYSTEM_USER_ID }})
            end)
        end
    end
    pcall(function()
        write_storage(COLLECTION_NAMES, slot_owner_key, { nameKey = name_key, daoName = clean_name, updatedAt = nk.time() }, context.user_id, 0)
    end)

    return nk.json_encode({ ok = true, daoName = clean_name })
end

local function rpc_release_dao_name(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not req.daoName then
        return nk.json_encode({ ok = false })
    end
    local slot_idx = math.floor(tonumber(req.slotIndex) or 0)
    if slot_idx < 0 or slot_idx > 2 then return nk.json_encode({ ok = false }) end
    local _, name_key, _ = validate_dao_name(req.daoName)
    if not name_key then return nk.json_encode({ ok = false }) end

    local existing = read_storage(COLLECTION_NAMES, name_key, SYSTEM_USER_ID)
    if existing and existing.ownerId == context.user_id and tonumber(existing.slotIndex) == slot_idx then
        pcall(function()
            nk.storage_delete({{ collection = COLLECTION_NAMES, key = name_key, user_id = SYSTEM_USER_ID }})
            nk.storage_delete({{ collection = COLLECTION_NAMES, key = "slot_name_" .. tostring(slot_idx), user_id = context.user_id }})
        end)
    end
    return nk.json_encode({ ok = true })
end

-- =========================================================
-- 5. 5-LAYER CLOUD SAVE (slots_v2 OCC + ANTI-WIPE + 5 ROLLING SNAPSHOTS + 7-DAY TRASH)
-- =========================================================
local function read_cloud_v2_or_migrate(user_id)
    local v2, ver = read_storage_full(COLLECTION_CLOUD, "slots_v2", user_id)
    if v2 then return v2, ver, false end
    local v1 = read_storage(COLLECTION_CLOUD, "slots_v1", user_id)
    if not v1 then return nil, nil, false end
    local converted = {
        cloudSeq = 1,
        activeSlot = math.max(0, math.min(2, math.floor(tonumber(v1.activeSlot) or 0))),
        updatedAtMs = tonumber(v1.updatedAtMs) or nk.time(),
        lastDevice = "Legacy",
        lastSessionNonce = "",
        slots = {
            { rev = (v1.slot0 and v1.slot0 ~= "") and 1 or 0, deletedAtMs = 0, json = tostring(v1.slot0 or "") },
            { rev = (v1.slot1 and v1.slot1 ~= "") and 1 or 0, deletedAtMs = 0, json = tostring(v1.slot1 or "") },
            { rev = (v1.slot2 and v1.slot2 ~= "") and 1 or 0, deletedAtMs = 0, json = tostring(v1.slot2 or "") }
        }
    }
    return converted, nil, true
end

local function summarize_slot_json(raw_json)
    if not raw_json or raw_json == "" then
        return { occupied = false, daoName = "", realmIndex = 0, subStage = 1, stageCode = "" }
    end
    local ok, d = pcall(nk.json_decode, raw_json)
    if not ok or type(d) ~= "table" then
        return { occupied = true, daoName = "Nhân Vật", realmIndex = 0, subStage = 1, stageCode = "" }
    end
    return {
        occupied = d.hasCreatedCharacter ~= false,
        daoName = strip_rich_text_tags(tostring(d.daoName or "Tu Sĩ")),
        realmIndex = math.max(0, math.min(8, math.floor(tonumber(d.realmIndex) or 0))),
        subStage = math.max(1, math.min(10, math.floor(tonumber(d.subStage) or 1))),
        stageCode = tostring((tonumber(d.activeAct) or 0) + 1) .. "-" .. tostring(tonumber(d.activeStage) or 1)
    }
end

local function build_cloud_summary(rec)
    local sums = {}
    local occupied_count = 0
    for i = 1, 3 do
        local s = (rec.slots and rec.slots[i]) or { json = "", rev = 0, deletedAtMs = 0 }
        local info = summarize_slot_json(s.json)
        if info.occupied then occupied_count = occupied_count + 1 end
        sums[i] = info
    end
    return { occupiedCount = occupied_count, slots = sums }
end

local OVERWRITE_SNAPSHOT_COOLDOWN_MS = 60 * 1000

local function push_rolling_snapshot(user_id, rec, reason, now_ms)
    if not rec or type(rec.slots) ~= "table" then return end
    local hist = read_storage(COLLECTION_CLOUD_HISTORY, "snapshots", user_id) or { items = {}, lastAutoAtMs = 0, lastOverwriteAtMs = 0 }
    local items = hist.items or {}
    if reason == "auto" and (now_ms - (tonumber(hist.lastAutoAtMs) or 0)) < SNAPSHOT_INTERVAL_MS then
        return
    end
    if reason == "before_overwrite" and (now_ms - (tonumber(hist.lastOverwriteAtMs) or 0)) < OVERWRITE_SNAPSHOT_COOLDOWN_MS then
        return
    end
    table.insert(items, 1, {
        id = nk.uuid_v4(),
        createdAtMs = now_ms,
        reason = reason,
        cloudSeq = tonumber(rec.cloudSeq) or 0,
        device = tostring(rec.lastDevice or ""),
        summary = build_cloud_summary(rec),
        activeSlot = tonumber(rec.activeSlot) or 0,
        slots = rec.slots
    })
    while #items > MAX_ROLLING_SNAPSHOTS do
        table.remove(items)
    end
    if reason == "auto" then hist.lastAutoAtMs = now_ms end
    if reason == "before_overwrite" then hist.lastOverwriteAtMs = now_ms end
    hist.items = items
    pcall(function()
        write_storage(COLLECTION_CLOUD_HISTORY, "snapshots", hist, user_id, 0)
    end)
end

local function archive_deleted_slot(user_id, slot_idx_0, prev_json, now_ms)
    if not prev_json or prev_json == "" then return end
    local trash = read_storage(COLLECTION_CLOUD_TRASH, "deleted_slots", user_id) or { items = {} }
    local kept = {}
    for _, it in ipairs(trash.items or {}) do
        if (tonumber(it.expiresAtMs) or 0) > now_ms then
            table.insert(kept, it)
        end
    end
    table.insert(kept, 1, {
        id = nk.uuid_v4(),
        slotIndex = slot_idx_0,
        deletedAtMs = now_ms,
        expiresAtMs = now_ms + TRASH_RETENTION_MS,
        summary = summarize_slot_json(prev_json),
        json = prev_json
    })
    while #kept > 9 do table.remove(kept) end
    pcall(function()
        write_storage(COLLECTION_CLOUD_TRASH, "deleted_slots", { items = kept }, user_id, 0)
    end)
end

local function compute_realm_power_ceiling(realm_idx)
    local r = math.max(0, math.min(8, math.floor(tonumber(realm_idx) or 0)))
    -- Realistic upper bound per realm (Luyen Khi ~25K -> Dai Thua ~6.45e11) to block forged 1e14..1e15 numbers
    return math.floor(25000 * (8.5 ^ r))
end

local function inspect_active_save_plausibility(slot_tbl)
    if type(slot_tbl) ~= "table" or slot_tbl.hasCreatedCharacter == false then
        return { hasChar = false, suspect = false, realm = 0, sub = 1, tower = 0, kills = 0, alchLv = 1, alchXp = 0, bestSword = 1 }
    end
    local realm = math.max(0, math.min(8, math.floor(tonumber(slot_tbl.realmIndex) or 0)))
    local sub = math.max(1, math.min(10, math.floor(tonumber(slot_tbl.subStage) or 1)))
    local tower = math.max(0, math.min(500, math.floor(tonumber(slot_tbl.demonTowerHighestFloor) or 0)))
    local kills = math.max(0, math.min(100000000, math.floor(tonumber(slot_tbl.totalKills) or 0)))
    local alch_lv = math.max(1, math.min(100, math.floor(tonumber(slot_tbl.alchemistRank) or 1)))
    local alch_xp = math.max(0, math.min(100000000, math.floor(tonumber(slot_tbl.alchemistXp) or 0)))
    local save_rev = math.max(0, math.floor(tonumber(slot_tbl.saveRevision) or 0))
    local linh_thach = tonumber(slot_tbl.linhThach) or 0
    local tu_vi = tonumber(slot_tbl.tuVi) or 0
    local best_sword = 1
    if type(slot_tbl.equippedSwordLevels) == "table" then
        for _, lv in ipairs(slot_tbl.equippedSwordLevels) do
            local n = math.floor(tonumber(lv) or 1)
            if n > best_sword then best_sword = math.min(10, n) end
        end
    end

    -- Detect blatant client-side save tampering (impossible currency/realm at low revision or astronomical numbers)
    local suspect = false
    if linh_thach >= 1e11 or tu_vi >= 1e14 or linh_thach < 0 or tu_vi < 0 then
        suspect = true
    elseif save_rev <= 8 and (realm >= 4 or tower >= 50 or kills >= 10000) then
        suspect = true
    end
    return {
        hasChar = true,
        suspect = suspect,
        realm = realm,
        sub = sub,
        tower = tower,
        kills = kills,
        alchLv = alch_lv,
        alchXp = alch_xp,
        bestSword = best_sword
    }
end

local function sanitize_public_profile(raw_profile, user_id, now_ms, verified_save)
    if type(raw_profile) ~= "table" then return nil end
    local dao_name = utf8_truncate(trim_collapse_spaces(strip_rich_text_tags(tostring(raw_profile.daoName or "Tu Sĩ"))), 24)
    if dao_name == "" or contains_bad_word(dao_name) then dao_name = "Tu Sĩ" end
    local form_name = utf8_truncate(trim_collapse_spaces(strip_rich_text_tags(tostring(raw_profile.formationName or "Chưa khai trận"))), 32)
    local stage_code = utf8_truncate(trim_collapse_spaces(strip_rich_text_tags(tostring(raw_profile.stageCode or "1-1"))), 24)

    local realm = math.max(0, math.min(8, math.floor(tonumber(raw_profile.realmIndex) or 0)))
    local sub = math.max(1, math.min(10, math.floor(tonumber(raw_profile.subStage) or 1)))
    local tower = math.max(0, math.min(500, math.floor(tonumber(raw_profile.towerFloor) or 0)))
    local best_sword = math.max(1, math.min(10, math.floor(tonumber(raw_profile.bestSwordLevel) or 1)))
    if verified_save and verified_save.hasChar then
        if verified_save.suspect then
            -- Clamp suspect/forged saves to starter baseline so they cannot one-shot legitimate players in PvP
            realm = 0
            sub = 1
            tower = 0
            best_sword = 1
        else
            realm = math.min(realm, verified_save.realm)
            sub = (realm == verified_save.realm) and math.min(sub, verified_save.sub) or sub
            tower = math.min(tower, verified_save.tower)
            best_sword = math.min(best_sword, verified_save.bestSword)
        end
    end

    local max_pwr = compute_realm_power_ceiling(realm)
    local power = math.max(100, math.min(max_pwr, tonumber(raw_profile.combatPower) or 100))
    local max_hp_cap = math.max(500, power * 4.0)
    local max_atk_cap = math.max(60, power * 0.35)

    return {
        userId = user_id,
        daoName = dao_name,
        realmIndex = realm,
        subStage = sub,
        gender = math.max(0, math.min(1, math.floor(tonumber(raw_profile.gender) or 0))),
        avatarId = math.max(0, math.min(20, math.floor(tonumber(raw_profile.avatarId) or 0))),
        avatarFrame = math.max(0, math.min(20, math.floor(tonumber(raw_profile.avatarFrame) or 0))),
        hairStyleId = math.max(0, math.min(10, math.floor(tonumber(raw_profile.hairStyleId) or 0))),
        hairColorId = math.max(0, math.min(12, math.floor(tonumber(raw_profile.hairColorId) or 0))),
        faceStyleId = math.max(0, math.min(10, math.floor(tonumber(raw_profile.faceStyleId) or 0))),
        gearAuraTier = math.max(0, math.min(4, math.floor(tonumber(raw_profile.gearAuraTier) or 0))),
        gearSetId = math.max(0, math.min(3, math.floor(tonumber(raw_profile.gearSetId) or 0))),
        combatPower = power,
        stageCode = stage_code,
        formationName = form_name,
        bestSwordLevel = best_sword,
        towerFloor = tower,
        pvpMaxHp = math.max(100, math.min(max_hp_cap, tonumber(raw_profile.pvpMaxHp) or 220)),
        pvpAtk = math.max(10, math.min(max_atk_cap, tonumber(raw_profile.pvpAtk) or 28)),
        pvpDefPct = math.max(0, math.min(0.80, tonumber(raw_profile.pvpDefPct) or 0)),
        pvpCritChance = math.max(0.05, math.min(0.95, tonumber(raw_profile.pvpCritChance) or 0.08)),
        pvpCritMult = math.max(1.2, math.min(5.0, tonumber(raw_profile.pvpCritMult) or 1.6)),
        pvpSpeed = math.max(0.5, math.min(5.0, tonumber(raw_profile.pvpSpeed) or 1.0)),
        pvpArmorPen = math.max(0, math.min(0.85, tonumber(raw_profile.pvpArmorPen) or 0)),
        pvpSwordCount = math.max(1, math.min(8, math.floor(tonumber(raw_profile.pvpSwordCount) or 1))),
        loiPhatLv = math.max(0, math.min(50, math.floor(tonumber(raw_profile.loiPhatLv) or 1))),
        yinYangLv = math.max(0, math.min(50, math.floor(tonumber(raw_profile.yinYangLv) or 0))),
        swordRainLv = math.max(0, math.min(50, math.floor(tonumber(raw_profile.swordRainLv) or 0))),
        palmLv = math.max(0, math.min(50, math.floor(tonumber(raw_profile.palmLv) or 0))),
        updatedAtMs = now_ms
    }
end

local function rpc_save_cloud_slots(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, code = "UNAUTHORIZED", error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" then
        return nk.json_encode({ ok = false, code = "INVALID_CLOUD_PAYLOAD", error = "invalid_cloud_payload" })
    end

    local now_ms = nk.time()
    local prev, prev_ver = read_cloud_v2_or_migrate(context.user_id)
    local prev_seq = (prev and tonumber(prev.cloudSeq)) or 0
    local expected_seq = req.expectedCloudSeq ~= nil and tonumber(req.expectedCloudSeq) or nil
    local force_overwrite = req.forceOverwrite == true

    -- Build normalized incoming 3-slot array (accepts both v2 slots[] and legacy slot0/1/2)
    local incoming_slots = {}
    local decoded_slots = {}
    for i = 1, 3 do
        local src = (type(req.slots) == "table" and type(req.slots[i]) == "table") and req.slots[i] or nil
        local raw_json = src and tostring(src.json or "") or tostring(req["slot" .. tostring(i - 1)] or "")
        if #raw_json > MAX_SLOT_BYTES then
            return nk.json_encode({ ok = false, code = "SLOT_TOO_LARGE", error = "slot_too_large" })
        end
        if raw_json ~= "" then
            local dec_ok, dec_val = pcall(nk.json_decode, raw_json)
            if not dec_ok or type(dec_val) ~= "table" then
                return nk.json_encode({ ok = false, code = "INVALID_SLOT_JSON", error = "invalid_slot_json" })
            end
            decoded_slots[i] = dec_val
        end
        incoming_slots[i] = {
            rev = math.max(0, math.floor(tonumber(src and src.rev) or 0)),
            deletedAtMs = math.max(0, math.floor(tonumber(src and src.deletedAtMs) or 0)),
            json = raw_json
        }
    end

    -- LAYER 3A: ANTI-WIPE GUARD — block unintentional empty overwrite of an occupied Cloud slot
    if prev and type(prev.slots) == "table" and not force_overwrite then
        for i = 1, 3 do
            local prev_s = prev.slots[i] or { json = "", deletedAtMs = 0 }
            local inc_s = incoming_slots[i]
            if prev_s.json and prev_s.json ~= "" and inc_s.json == "" and inc_s.deletedAtMs <= 0 then
                return nk.json_encode({
                    ok = false,
                    code = "CLOUD_EMPTY_OVERWRITE_BLOCKED",
                    error = "cloud_empty_overwrite_blocked",
                    serverSeq = prev_seq,
                    serverDevice = prev.lastDevice or "",
                    updatedAtMs = prev.updatedAtMs or 0,
                    activeSlot = prev.activeSlot or 0,
                    slots = prev.slots,
                    slot0 = prev.slots[1].json or "",
                    slot1 = prev.slots[2].json or "",
                    slot2 = prev.slots[3].json or ""
                })
            end
        end
    end

    -- LAYER 3B: OCC CONFLICT CHECK — another device pushed a newer cloudSeq
    local req_nonce = utf8_truncate(tostring(req.sessionNonce or ""), 48)
    local same_session_continuation = prev ~= nil
        and req_nonce ~= ""
        and prev.lastSessionNonce ~= nil
        and prev.lastSessionNonce ~= ""
        and req_nonce == prev.lastSessionNonce
        and expected_seq ~= nil
        and (expected_seq + 1 == prev_seq)

    if prev and expected_seq ~= nil and prev_seq > expected_seq and not force_overwrite and not same_session_continuation then
        return nk.json_encode({
            ok = false,
            code = "CLOUD_CONFLICT",
            error = "cloud_conflict",
            serverSeq = prev_seq,
            serverDevice = prev.lastDevice or "",
            updatedAtMs = prev.updatedAtMs or 0,
            activeSlot = prev.activeSlot or 0,
            summary = build_cloud_summary(prev),
            slots = prev.slots,
            slot0 = prev.slots[1].json or "",
            slot1 = prev.slots[2].json or "",
            slot2 = prev.slots[3].json or ""
        })
    end

    local next_seq = prev_seq + 1
    local device_label = utf8_truncate(trim_collapse_spaces(strip_rich_text_tags(tostring(req.deviceLabel or ""))), 40)
    local record = {
        cloudSeq = next_seq,
        activeSlot = math.max(0, math.min(2, math.floor(tonumber(req.activeSlot) or 0))),
        updatedAtMs = now_ms,
        lastDevice = device_label,
        lastSessionNonce = req_nonce,
        slots = incoming_slots
    }

    -- Commit OCC primary write FIRST so a concurrent CLOUD_CONFLICT never writes orphan trash or snapshots!
    local write_ok = pcall(function()
        write_storage(COLLECTION_CLOUD, "slots_v2", record, context.user_id, 1, prev_ver or "*")
    end)
    if not write_ok then
        local fresh = read_storage(COLLECTION_CLOUD, "slots_v2", context.user_id)
        return nk.json_encode({
            ok = false,
            code = "CLOUD_CONFLICT",
            error = "cloud_conflict",
            serverSeq = (fresh and tonumber(fresh.cloudSeq)) or next_seq,
            serverDevice = (fresh and fresh.lastDevice) or "",
            updatedAtMs = (fresh and fresh.updatedAtMs) or now_ms,
            activeSlot = (fresh and fresh.activeSlot) or 0,
            slots = (fresh and fresh.slots) or incoming_slots
        })
    end

    -- LAYER 4: Snapshots & 7-Day Soft-Delete Trash AFTER primary OCC commit succeeds
    local had_deletion = false
    if prev and type(prev.slots) == "table" then
        for i = 1, 3 do
            local prev_s = prev.slots[i] or { json = "" }
            local inc_s = incoming_slots[i]
            if prev_s.json and prev_s.json ~= "" and inc_s.json == "" and inc_s.deletedAtMs > 0 then
                had_deletion = true
                pcall(archive_deleted_slot, context.user_id, i - 1, prev_s.json, now_ms)
            end
        end
        if force_overwrite then
            pcall(push_rolling_snapshot, context.user_id, prev, "before_overwrite", now_ms)
        elseif had_deletion then
            pcall(push_rolling_snapshot, context.user_id, prev, "before_delete", now_ms)
        else
            pcall(push_rolling_snapshot, context.user_id, prev, "auto", now_ms)
        end
    end

    local active_slot_0 = math.max(0, math.min(2, math.floor(tonumber(req.activeSlot) or 0)))
    local verified_save = inspect_active_save_plausibility(decoded_slots[active_slot_0 + 1])
    local clean_card = sanitize_public_profile(req.publicProfile, context.user_id, now_ms, verified_save)
    if clean_card then
        pcall(function()
            write_storage(COLLECTION_PROFILE, "card", clean_card, context.user_id, 2)
        end)
    end

    return nk.json_encode({
        ok = true,
        cloudSeq = next_seq,
        updatedAtMs = now_ms,
        serverTimeMs = now_ms
    })
end

local function rpc_load_cloud_slots(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local now_ms = nk.time()
    local data = read_cloud_v2_or_migrate(context.user_id)
    if not data then
        return nk.json_encode({ ok = true, hasCloud = false, cloudSeq = 0, serverTimeMs = now_ms })
    end
    local slots = data.slots or { { rev = 0, deletedAtMs = 0, json = "" }, { rev = 0, deletedAtMs = 0, json = "" }, { rev = 0, deletedAtMs = 0, json = "" } }
    return nk.json_encode({
        ok = true,
        hasCloud = true,
        cloudSeq = tonumber(data.cloudSeq) or 1,
        lastDevice = data.lastDevice or "",
        slots = slots,
        slot0 = (slots[1] and slots[1].json) or "",
        slot1 = (slots[2] and slots[2].json) or "",
        slot2 = (slots[3] and slots[3].json) or "",
        activeSlot = data.activeSlot or 0,
        updatedAtMs = data.updatedAtMs or 0,
        serverTimeMs = now_ms
    })
end

local function rpc_list_cloud_backups(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local hist = read_storage(COLLECTION_CLOUD_HISTORY, "snapshots", context.user_id) or { items = {} }
    local out = {}
    for _, it in ipairs(hist.items or {}) do
        table.insert(out, {
            id = it.id,
            createdAtMs = it.createdAtMs,
            reason = it.reason,
            cloudSeq = it.cloudSeq,
            device = it.device or "",
            summary = it.summary
        })
    end
    local trash = read_storage(COLLECTION_CLOUD_TRASH, "deleted_slots", context.user_id) or { items = {} }
    local now_ms = nk.time()
    local deleted = {}
    for _, tr in ipairs(trash.items or {}) do
        if (tonumber(tr.expiresAtMs) or 0) > now_ms then
            table.insert(deleted, {
                id = tr.id,
                slotIndex = tr.slotIndex,
                deletedAtMs = tr.deletedAtMs,
                expiresAtMs = tr.expiresAtMs,
                summary = tr.summary
            })
        end
    end
    return nk.json_encode({ ok = true, snapshots = out, deletedSlots = deleted, serverTimeMs = now_ms })
end

local function rpc_restore_cloud_backup(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not req.snapshotId then
        return nk.json_encode({ ok = false, error = "missing_snapshot_id" })
    end
    local now_ms = nk.time()
    local hist = read_storage(COLLECTION_CLOUD_HISTORY, "snapshots", context.user_id) or { items = {} }
    local target = nil
    for _, it in ipairs(hist.items or {}) do
        if it.id == req.snapshotId then target = it; break end
    end
    if not target or type(target.slots) ~= "table" then
        return nk.json_encode({ ok = false, error = "snapshot_not_found" })
    end
    local prev, prev_ver = read_cloud_v2_or_migrate(context.user_id)
    local next_seq = ((prev and tonumber(prev.cloudSeq)) or 0) + 1
    local restored = {
        cloudSeq = next_seq,
        activeSlot = target.activeSlot or 0,
        updatedAtMs = now_ms,
        lastDevice = "CloudRestore",
        lastSessionNonce = "",
        slots = target.slots
    }
    local write_ok = pcall(function()
        write_storage(COLLECTION_CLOUD, "slots_v2", restored, context.user_id, 1, prev_ver or "*")
    end)
    if not write_ok then
        return nk.json_encode({ ok = false, error = "restore_conflict", message = "Dữ liệu đang được cập nhật từ thiết bị khác — vui lòng thử khôi phục lại!" })
    end
    if prev then pcall(push_rolling_snapshot, context.user_id, prev, "before_restore", now_ms) end
    return nk.json_encode({ ok = true, cloudSeq = next_seq, updatedAtMs = now_ms, slots = restored.slots, activeSlot = restored.activeSlot })
end

local function rpc_restore_deleted_slot(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not req.trashId then
        return nk.json_encode({ ok = false, error = "missing_trash_id" })
    end
    local now_ms = nk.time()
    local trash = read_storage(COLLECTION_CLOUD_TRASH, "deleted_slots", context.user_id) or { items = {} }
    local found = nil
    local remaining = {}
    for _, tr in ipairs(trash.items or {}) do
        if tr.id == req.trashId and (tonumber(tr.expiresAtMs) or 0) > now_ms then
            found = tr
        elseif (tonumber(tr.expiresAtMs) or 0) > now_ms then
            table.insert(remaining, tr)
        end
    end
    if not found then
        return nk.json_encode({ ok = false, error = "trash_not_found_or_expired" })
    end

    local prev, prev_ver = read_cloud_v2_or_migrate(context.user_id)
    local slots = (prev and prev.slots) or {
        { rev = 0, deletedAtMs = 0, json = "" },
        { rev = 0, deletedAtMs = 0, json = "" },
        { rev = 0, deletedAtMs = 0, json = "" }
    }
    local target_idx = req.targetSlotIndex ~= nil and (math.max(0, math.min(2, math.floor(tonumber(req.targetSlotIndex)))) + 1) or nil
    if not target_idx then
        local pref = math.max(0, math.min(2, math.floor(tonumber(found.slotIndex) or 0))) + 1
        if not slots[pref].json or slots[pref].json == "" then
            target_idx = pref
        else
            for i = 1, 3 do
                if not slots[i].json or slots[i].json == "" then target_idx = i; break end
            end
        end
    end
    if not target_idx then
        return nk.json_encode({ ok = false, error = "all_slots_occupied", message = "Cả 3 ô nhân vật đều đang có người — hãy chọn ô cần thay thế." })
    end
    slots[target_idx] = {
        rev = (tonumber(slots[target_idx].rev) or 0) + 1,
        deletedAtMs = 0,
        json = found.json
    }
    local next_seq = ((prev and tonumber(prev.cloudSeq)) or 0) + 1
    local rec = {
        cloudSeq = next_seq,
        activeSlot = target_idx - 1,
        updatedAtMs = now_ms,
        lastDevice = "TrashRestore",
        lastSessionNonce = "",
        slots = slots
    }
    local write_ok = pcall(function()
        write_storage(COLLECTION_CLOUD, "slots_v2", rec, context.user_id, 1, prev_ver or "*")
    end)
    if not write_ok then
        return nk.json_encode({ ok = false, error = "restore_conflict", message = "Dữ liệu đang được cập nhật từ thiết bị khác — vui lòng thử lại!" })
    end
    if prev then pcall(push_rolling_snapshot, context.user_id, prev, "before_trash_restore", now_ms) end
    pcall(write_storage, COLLECTION_CLOUD_TRASH, "deleted_slots", { items = remaining }, context.user_id, 0)
    return nk.json_encode({ ok = true, cloudSeq = next_seq, restoredSlotIndex = target_idx - 1, slots = slots })
end

local function is_presence_online(last_seen_ms, now_ms)
    local ts = tonumber(last_seen_ms) or 0
    return ts > 0 and (now_ms - ts) <= ONLINE_PRESENCE_TTL_MS
end

local function touch_user_presence(user_id, now_ms, cached_last_ms, force_write)
    if not is_valid_uuid(user_id) then return end
    local ts = now_ms or nk.time()
    local prev_ms = cached_last_ms
    if not force_write then
        if prev_ms == nil then
            local p = read_storage(COLLECTION_SOCIAL, "presence_" .. user_id, SYSTEM_USER_ID)
            prev_ms = p and tonumber(p.lastSeenMs) or 0
        end
        if prev_ms > 0 and (ts - prev_ms) < PRESENCE_WRITE_THROTTLE_MS then
            return
        end
    end
    pcall(write_storage, COLLECTION_SOCIAL, "presence_" .. user_id, { lastSeenMs = ts }, SYSTEM_USER_ID, 0)
end

local function read_duel_preference(user_id)
    if not is_valid_uuid(user_id) then return true end
    local prefs = read_storage(COLLECTION_USER_META, "social_prefs", user_id)
    if type(prefs) == "table" and prefs.allowDuelInvites == false then
        return false
    end
    return true
end

local function rpc_ping_presence(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local now_ms = nk.time()
    local force = false
    if payload and payload ~= "" and payload ~= "{}" then
        local ok, req = pcall(nk.json_decode, payload)
        if ok and type(req) == "table" and req.force == true then force = true end
    end
    touch_user_presence(context.user_id, now_ms, nil, force)
    local allow_duel = read_duel_preference(context.user_id)
    return nk.json_encode({ ok = true, serverNowMs = now_ms, online = true, allowDuelInvites = allow_duel })
end

local function rpc_set_duel_preference(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" then
        return nk.json_encode({ ok = false, error = "invalid_payload" })
    end
    local allow = (req.allowDuelInvites ~= false)
    local now_ms = nk.time()
    pcall(write_storage, COLLECTION_USER_META, "social_prefs", { allowDuelInvites = allow, updatedAtMs = now_ms }, context.user_id, 0)
    touch_user_presence(context.user_id, now_ms, nil, false)
    return nk.json_encode({ ok = true, allowDuelInvites = allow })
end

local function rpc_get_duel_preference(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    return nk.json_encode({ ok = true, allowDuelInvites = read_duel_preference(context.user_id) })
end

local function rpc_get_public_profile(context, payload)
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.targetUserId) then
        return nk.json_encode({ ok = false })
    end
    local now_ms = nk.time()
    local target_uid = req.targetUserId
    local objs = nk.storage_read({
        { collection = COLLECTION_PROFILE, key = "card", user_id = target_uid },
        { collection = COLLECTION_SOCIAL, key = "presence_" .. target_uid, user_id = SYSTEM_USER_ID },
        { collection = COLLECTION_USER_META, key = "social_prefs", user_id = target_uid }
    })
    local card = nil
    local last_seen = 0
    local allow_duel = true
    if objs then
        for _, obj in ipairs(objs) do
            if obj and type(obj.value) == "table" then
                if obj.collection == COLLECTION_PROFILE and obj.key == "card" then
                    card = obj.value
                elseif obj.collection == COLLECTION_SOCIAL and obj.key == ("presence_" .. target_uid) then
                    last_seen = tonumber(obj.value.lastSeenMs) or 0
                elseif obj.collection == COLLECTION_USER_META and obj.key == "social_prefs" then
                    if obj.value.allowDuelInvites == false then allow_duel = false end
                end
            end
        end
    end
    if not card then
        return nk.json_encode({ ok = false })
    end
    card.online = is_presence_online(last_seen, now_ms)
    card.lastSeenMs = last_seen
    card.allowDuelInvites = allow_duel
    return nk.json_encode({ ok = true, profile = card })
end

local function rpc_get_public_profiles_batch(context, payload)
    if not context.user_id or context.user_id == "" then
        return '{"ok":false,"profiles":[]}'
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or type(req.userIds) ~= "table" then
        return '{"ok":true,"profiles":[]}'
    end
    local now_ms = nk.time()
    touch_user_presence(context.user_id, now_ms, nil, false)
    local reads = {}
    local ordered_uids = {}
    local seen = {}
    for _, uid in ipairs(req.userIds) do
        if #ordered_uids >= 40 then break end
        if is_valid_uuid(uid) and not seen[uid] then
            seen[uid] = true
            table.insert(ordered_uids, uid)
            table.insert(reads, { collection = COLLECTION_PROFILE, key = "card", user_id = uid })
            table.insert(reads, { collection = COLLECTION_SOCIAL, key = "presence_" .. uid, user_id = SYSTEM_USER_ID })
            table.insert(reads, { collection = COLLECTION_USER_META, key = "social_prefs", user_id = uid })
        end
    end
    if #ordered_uids == 0 then
        return '{"ok":true,"profiles":[]}'
    end
    local objs = nk.storage_read(reads)
    local cards_by_uid = {}
    local presence_by_uid = {}
    local allow_duel_by_uid = {}
    if objs then
        for _, obj in ipairs(objs) do
            if obj and type(obj.value) == "table" then
                if obj.collection == COLLECTION_PROFILE and obj.key == "card" then
                    cards_by_uid[obj.user_id] = obj.value
                elseif obj.collection == COLLECTION_SOCIAL and type(obj.key) == "string" and string.sub(obj.key, 1, 9) == "presence_" then
                    local puid = string.sub(obj.key, 10)
                    presence_by_uid[puid] = tonumber(obj.value.lastSeenMs) or 0
                elseif obj.collection == COLLECTION_USER_META and obj.key == "social_prefs" then
                    allow_duel_by_uid[obj.user_id] = (obj.value.allowDuelInvites ~= false)
                end
            end
        end
    end
    local out = {}
    for _, uid in ipairs(ordered_uids) do
        local card = cards_by_uid[uid] or { userId = uid }
        if not card.userId or card.userId == "" then card.userId = uid end
        local last_seen = presence_by_uid[uid] or 0
        card.online = is_presence_online(last_seen, now_ms)
        card.lastSeenMs = last_seen
        card.allowDuelInvites = (allow_duel_by_uid[uid] ~= false)
        table.insert(out, card)
    end
    if #out == 0 then
        return '{"ok":true,"profiles":[]}'
    end
    return nk.json_encode({ ok = true, profiles = out, serverNowMs = now_ms })
end

-- =========================================================
-- 6. AUTHORITATIVE LEADERBOARD SUBMISSION RPC (SAVE-VERIFIED & ANTI-CHEAT)
-- =========================================================
local function rpc_submit_leaderboards(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" then
        return nk.json_encode({ ok = false, error = "invalid_payload" })
    end

    -- Verify against server-stored cloud save so a fresh Lv.1 account can NEVER forge Top #1 scores!
    local cloud = read_cloud_v2_or_migrate(context.user_id)
    local active_slot_tbl = nil
    if cloud and type(cloud.slots) == "table" then
        local idx = math.max(0, math.min(2, math.floor(tonumber(cloud.activeSlot) or 0))) + 1
        local s = cloud.slots[idx]
        if s and type(s.json) == "string" and s.json ~= "" then
            local dec_ok, dec = pcall(nk.json_decode, s.json)
            if dec_ok and type(dec) == "table" then active_slot_tbl = dec end
        end
    end
    local verified = inspect_active_save_plausibility(active_slot_tbl)
    if not verified.hasChar then
        return nk.json_encode({ ok = false, error = "save_required", message = "Cần đồng bộ nhân vật lên Đám Mây trước khi lên Bảng Xếp Hạng." })
    end
    if verified.suspect then
        return nk.json_encode({ ok = false, error = "anomalous_save_rejected", message = "Dữ liệu nhân vật bất thường, không đủ điều kiện lên Bảng Xếp Hạng." })
    end

    -- Clamp every submitted metric strictly to the server-stored save bounds!
    local realm = math.min(verified.realm, math.max(0, math.min(8, math.floor(tonumber(req.realmIndex) or 0))))
    local sub = (realm == verified.realm)
        and math.min(verified.sub, math.max(1, math.min(10, math.floor(tonumber(req.subStage) or 1))))
        or math.max(1, math.min(10, math.floor(tonumber(req.subStage) or 1)))
    local tower_floor = math.min(verified.tower, math.max(0, math.min(500, math.floor(tonumber(req.towerFloor) or 0))))
    local total_kills = math.min(verified.kills + 200, math.max(0, math.min(100000000, math.floor(tonumber(req.totalKills) or 0))))
    local alch_lv = math.min(verified.alchLv, math.max(1, math.min(100, math.floor(tonumber(req.alchemyLevel) or 1))))
    local alch_xp = math.min(verified.alchXp + 500, math.max(0, math.min(100000000, math.floor(tonumber(req.alchemyXp) or 0))))

    -- Realistic power ceiling per verified realm so forged astronomical scores are clamped
    local max_power_for_realm = compute_realm_power_ceiling(realm)
    local power = math.max(1, math.min(max_power_for_realm, math.floor(tonumber(req.powerScore) or 1)))

    local dao_name = utf8_truncate(trim_collapse_spaces(strip_rich_text_tags(tostring(req.daoName or context.username or "Tu Sĩ"))), 24)
    if dao_name == "" or contains_bad_word(dao_name) then dao_name = "Tu Sĩ" end
    local realm_text = utf8_truncate(trim_collapse_spaces(strip_rich_text_tags(tostring(req.realmText or ""))), 36)
    local stage_code = utf8_truncate(trim_collapse_spaces(strip_rich_text_tags(tostring(req.stageCode or "1-1"))), 20)

    local gender = math.max(0, math.min(1, math.floor(tonumber(req.gender) or 0)))
    local avatar_id = math.max(0, math.min(20, math.floor(tonumber(req.avatarId) or 0)))
    local avatar_frame = math.max(0, math.min(20, math.floor(tonumber(req.avatarFrame) or 0)))
    local sword_lv = math.max(1, math.min(10, math.floor(tonumber(req.bestSwordLevel) or 1)))
    local form_name = utf8_truncate(trim_collapse_spaces(strip_rich_text_tags(tostring(req.formationName or ""))), 32)

    local meta = {
        daoName = dao_name,
        realm = realm_text,
        realmIndex = realm,
        subStage = sub,
        stage = stage_code,
        power = power,
        towerFloor = tower_floor,
        totalKills = total_kills,
        alchemyLevel = alch_lv,
        gender = gender,
        avatarId = avatar_id,
        frame = avatar_frame,
        swordLv = sword_lv,
        formation = form_name
    }

    local uname = context.username or ""
    pcall(function() nk.leaderboard_record_write("luc_chien", context.user_id, uname, power, realm * 100 + sub, meta) end)
    pcall(function() nk.leaderboard_record_write("thien_kieu", context.user_id, uname, realm * 1000 + sub * 10, power, meta) end)
    pcall(function() nk.leaderboard_record_write("van_yeu_thap", context.user_id, uname, tower_floor * 1000 + realm * 10 + sub, power, meta) end)
    pcall(function() nk.leaderboard_record_write("tram_yeu", context.user_id, uname, total_kills, power, meta) end)
    pcall(function() nk.leaderboard_record_write("dan_tong", context.user_id, uname, alch_lv * 10000 + alch_xp, power, meta) end)

    return nk.json_encode({ ok = true, power = power })
end

-- =========================================================
-- 7. WORLD CHAT, DIRECT MESSAGES (MUTUAL FRIEND CHECK) & HO PHAP
-- =========================================================
local function resolve_authoritative_sender_name(user_id, fallback_raw, username)
    -- Prefer the currently active character slot's server-claimed DaoName (fixes multi-slot players always showing Slot 0!)
    local cloud_doc = read_storage(COLLECTION_CLOUD, "slots_v2", user_id)
    local active_slot = cloud_doc and tonumber(cloud_doc.activeSlot)
    if active_slot and active_slot >= 0 and active_slot <= 2 then
        local active_rec = read_storage(COLLECTION_NAMES, "slot_name_" .. tostring(math.floor(active_slot)), user_id)
        if active_rec and active_rec.daoName and active_rec.daoName ~= "" then
            return strip_rich_text_tags(active_rec.daoName)
        end
    end
    local card = read_storage(COLLECTION_PROFILE, "card", user_id)
    if card and card.daoName and card.daoName ~= "" and not contains_bad_word(card.daoName) then
        return utf8_truncate(strip_rich_text_tags(card.daoName), 24)
    end
    for s = 0, 2 do
        local rec = read_storage(COLLECTION_NAMES, "slot_name_" .. tostring(s), user_id)
        if rec and rec.daoName and rec.daoName ~= "" then
            return strip_rich_text_tags(rec.daoName)
        end
    end
    local sender = trim_collapse_spaces(strip_rich_text_tags(tostring(fallback_raw or username or "Đạo Hữu")))
    if sender == "" or contains_bad_word(sender) then
        return "Đạo Hữu"
    end
    return utf8_truncate(sender, 24)
end

local function are_mutual_friends(uid1, uid2)
    if not uid1 or not uid2 or uid1 == uid2 then return false end
    local u1 = string.lower(tostring(uid1))
    local u2 = string.lower(tostring(uid2))
    if u1 == u2 or not is_valid_uuid(u1) or not is_valid_uuid(u2) then return false end

    -- Authoritative O(1) bidirectional check directly against Nakama's user_edge table
    -- (immune to 100-friend pagination caps and automatically heals rare asymmetric 0 vs 1/2 edges!)
    local sql_ok, rows = pcall(function()
        return nk.sql_query(
            "SELECT source_id::text AS src, destination_id::text AS dst, state FROM user_edge WHERE (source_id = $1::uuid AND destination_id = $2::uuid) OR (source_id = $2::uuid AND destination_id = $1::uuid)",
            { u1, u2 }
        )
    end)
    if sql_ok and type(rows) == "table" then
        local s12, s21 = nil, nil
        for _, r in ipairs(rows) do
            local src = string.lower(tostring(r.src or ""))
            local dst = string.lower(tostring(r.dst or ""))
            local st = tonumber(r.state)
            if src == u1 and dst == u2 then s12 = st
            elseif src == u2 and dst == u1 then s21 = st end
        end
        if s12 == 0 and s21 == 0 then
            return true
        end
        -- Auto-heal asymmetric edge where one side is already mutual (0) and the other is still pending (1 or 2, never blocked=3)
        if (s12 == 0 and (s21 == 1 or s21 == 2)) or (s21 == 0 and (s12 == 1 or s12 == 2)) then
            pcall(function()
                nk.sql_exec(
                    "UPDATE user_edge SET state = 0 WHERE (source_id = $1::uuid AND destination_id = $2::uuid AND state IN (1, 2)) OR (source_id = $2::uuid AND destination_id = $1::uuid AND state IN (1, 2))",
                    { u1, u2 }
                )
            end)
            return true
        end
        if s12 ~= nil or s21 ~= nil then
            return false
        end
    end

    -- Fallback: check Nakama friends_list symmetrically from both sides
    local function list_contains_mutual(owner_id, other_id)
        local ok_l, friends = pcall(function()
            return nk.friends_list(owner_id, 100, 0) -- state 0 = mutual friend
        end)
        if not ok_l or type(friends) ~= "table" then return false end
        for _, f in ipairs(friends) do
            local fid = f.user and string.lower(tostring(f.user.user_id or f.user.id or "")) or ""
            if fid == other_id then return true end
        end
        return false
    end
    return list_contains_mutual(u1, u2) and list_contains_mutual(u2, u1)
end

local function rpc_post_world_chat(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local req = {}
    if payload and payload ~= "" then
        local ok, decoded = pcall(nk.json_decode, payload)
        if ok and type(decoded) == "table" then req = decoded end
    end

    -- SECURITY: Clients can NEVER forge system "announce" broadcasts or bypass rate-limit/filter
    if tostring(req.kind or "chat") == "announce" then
        return nk.json_encode({ ok = false, error = "forbidden_kind", message = "Không được phép gửi thông báo hệ thống từ client." })
    end

    local allowed, now_ms = check_and_mark_chat_cooldown(context.user_id, CHAT_RATE_LIMIT_MS)
    if not allowed then
        return nk.json_encode({ ok = false, error = "rate_limited", message = "Xin chờ 2.5 giây giữa mỗi tin nhắn!" })
    end
    touch_user_presence(context.user_id, now_ms, nil, false)

    local cleaned, blocked, reason = sanitize_chat_message(tostring(req.message or ""))
    if blocked then
        return nk.json_encode({ ok = false, error = reason or "profanity_blocked", message = "Tin nhắn chứa ngôn từ không phù hợp hoặc lặp ký tự!" })
    end

    local sender = resolve_authoritative_sender_name(context.user_id, req.daoName, context.username)
    local card = read_storage(COLLECTION_PROFILE, "card", context.user_id)
    local sender_gender = (req.gender ~= nil) and math.max(0, math.min(1, math.floor(tonumber(req.gender) or 0))) or ((card and tonumber(card.gender)) or 0)
    local sender_avatar = (req.avatarId ~= nil) and math.max(0, math.min(20, math.floor(tonumber(req.avatarId) or 0))) or ((card and tonumber(card.avatarId)) or 0)
    local sender_frame  = (req.avatarFrame ~= nil) and math.max(0, math.min(20, math.floor(tonumber(req.avatarFrame) or 0))) or ((card and tonumber(card.avatarFrame)) or 0)

    local write_ok, _, saved = update_storage_atomic(COLLECTION_SOCIAL, "world_chat", SYSTEM_USER_ID, 2, function(data)
        local items = (data and data.items) or {}
        table.insert(items, {
            id = nk.uuid_v4(),
            userId = context.user_id,
            daoName = sender,
            gender = sender_gender,
            avatarId = sender_avatar,
            avatarFrame = sender_frame,
            kind = "chat",
            message = cleaned,
            ts = now_ms
        })
        while #items > 60 do
            table.remove(items, 1)
        end
        return { items = items }, true, nil
    end)
    if not write_ok then
        return nk.json_encode({ ok = false, error = "chat_write_conflict", message = "Kênh chat đang bận, vui lòng thử lại!" })
    end
    return nk.json_encode({ ok = true, count = #(saved.items or {}), cleanedMessage = cleaned })
end

local function rpc_get_world_chat(context, payload)
    local since_id = ""
    if payload and payload ~= "" and payload ~= "{}" then
        local ok, req = pcall(nk.json_decode, payload)
        if ok and type(req) == "table" and type(req.sinceId) == "string" then
            since_id = req.sinceId
        end
    end
    local data = read_storage(COLLECTION_SOCIAL, "world_chat", SYSTEM_USER_ID)
    local items = data and data.items or nil
    if type(items) ~= "table" or #items == 0 then
        return '{"ok":true,"items":[]}'
    end
    if since_id ~= "" and items[#items] and items[#items].id == since_id then
        return '{"ok":true,"unchanged":true,"items":[]}'
    end
    return nk.json_encode({ ok = true, items = items })
end

local function dm_key(uid1, uid2)
    if tostring(uid1) < tostring(uid2) then
        return "dm_" .. tostring(uid1) .. "_" .. tostring(uid2)
    else
        return "dm_" .. tostring(uid2) .. "_" .. tostring(uid1)
    end
end

local function rpc_post_dm(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.targetUserId) or not req.message then
        return nk.json_encode({ ok = false, error = "invalid_dm" })
    end
    if req.targetUserId == context.user_id then
        return nk.json_encode({ ok = false, error = "cannot_dm_self" })
    end
    if not are_mutual_friends(context.user_id, req.targetUserId) then
        return nk.json_encode({ ok = false, error = "not_friends", message = "Chỉ có thể nhắn tin riêng với Đạo Hữu đã kết bạn!" })
    end

    local allowed, now_ms = check_and_mark_chat_cooldown(context.user_id, DM_RATE_LIMIT_MS)
    if not allowed then
        return nk.json_encode({ ok = false, error = "rate_limited", message = "Xin chờ 1.5 giây giữa mỗi tin nhắn riêng!" })
    end
    touch_user_presence(context.user_id, now_ms, nil, false)

    local cleaned, blocked, reason = sanitize_chat_message(req.message)
    if blocked then
        return nk.json_encode({ ok = false, error = reason or "profanity_blocked", message = "Tin nhắn chứa ngôn từ không phù hợp hoặc lặp ký tự!" })
    end

    local sender = resolve_authoritative_sender_name(context.user_id, req.daoName, context.username)
    local key = dm_key(context.user_id, req.targetUserId)
    local write_ok, _, saved = update_storage_atomic(COLLECTION_SOCIAL, key, SYSTEM_USER_ID, 0, function(data)
        local items = (data and data.items) or {}
        table.insert(items, {
            fromId = context.user_id,
            fromName = sender,
            message = cleaned,
            ts = now_ms
        })
        while #items > 40 do table.remove(items, 1) end
        return { items = items }, true, nil
    end)
    if not write_ok then
        return nk.json_encode({ ok = false, error = "dm_write_conflict", message = "Hộp thư đang bận, vui lòng thử lại!" })
    end
    return nk.json_encode({ ok = true, items = saved.items or {} })
end

local function rpc_get_dm(context, payload)
    if not context.user_id or context.user_id == "" then
        return '{"ok":false,"error":"unauthorized","items":[]}'
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.targetUserId) then
        return '{"ok":false,"items":[]}'
    end
    local key = dm_key(context.user_id, req.targetUserId)
    local data = read_storage(COLLECTION_SOCIAL, key, SYSTEM_USER_ID)
    local items = data and data.items or nil
    if type(items) ~= "table" or #items == 0 then
        return '{"ok":true,"items":[]}'
    end
    return nk.json_encode({ ok = true, items = items })
end

local function rpc_get_dm_unread_summary(context, payload)
    if not context.user_id or context.user_id == "" then
        return '{"ok":false,"items":[]}'
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or type(req.friendIds) ~= "table" then
        return '{"ok":true,"items":[]}'
    end
    local reads = {}
    local key_to_fid = {}
    for _, fid in ipairs(req.friendIds) do
        if #reads >= 40 then break end
        if is_valid_uuid(fid) and fid ~= context.user_id then
            local k = dm_key(context.user_id, fid)
            if not key_to_fid[k] then
                key_to_fid[k] = fid
                table.insert(reads, { collection = COLLECTION_SOCIAL, key = k, user_id = SYSTEM_USER_ID })
            end
        end
    end
    if #reads == 0 then
        return '{"ok":true,"items":[]}'
    end
    local objs = nk.storage_read(reads)
    local out = {}
    if objs then
        for _, obj in ipairs(objs) do
            local fid = obj and key_to_fid[obj.key]
            local items = obj and type(obj.value) == "table" and obj.value.items or nil
            if fid and type(items) == "table" and #items > 0 then
                local last = items[#items]
                table.insert(out, {
                    friendId = fid,
                    lastTs = tonumber(last.ts) or 0,
                    lastFromId = tostring(last.fromId or ""),
                    lastMsg = utf8_truncate(tostring(last.message or ""), 64)
                })
            end
        end
    end
    if #out == 0 then
        return '{"ok":true,"items":[]}'
    end
    return nk.json_encode({ ok = true, items = out })
end

local function rpc_assist_hophap(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.targetUserId) then
        return nk.json_encode({ ok = false, error = "missing_target" })
    end
    local target = req.targetUserId
    if target == context.user_id then
        return nk.json_encode({ ok = false, error = "cannot_self_assist" })
    end
    if not are_mutual_friends(context.user_id, target) then
        return nk.json_encode({ ok = false, error = "not_friends", message = "Chỉ có thể Hộ Pháp cho Đạo Hữu đã kết bạn!" })
    end

    -- Check daily assist cap (read-only first), then update target atomically, then commit daily increment so failed assists never burn quota!
    local today_key = os.date("!%Y%m%d", math.floor(nk.time() / 1000))
    local pre_daily = read_storage(COLLECTION_SOCIAL, "hophap_daily", context.user_id)
    if pre_daily and pre_daily.day == today_key and (tonumber(pre_daily.used) or 0) >= MAX_HOPHAP_DAILY_ASSISTS then
        return nk.json_encode({ ok = false, error = "daily_cap_reached", message = "Đã hết lượt Hộ Pháp hôm nay!" })
    end

    local key = "hophap_" .. target
    local write_ok, err_or_cnt, saved = update_storage_atomic(COLLECTION_SOCIAL, key, SYSTEM_USER_ID, 0, function(data)
        local helpers = (data and data.helpers) or {}
        if #helpers >= 3 then
            return { helpers = helpers, count = #helpers }, false, { err = "max_assist_reached", count = #helpers }
        end
        for _, h in ipairs(helpers) do
            if h == context.user_id then
                return { helpers = helpers, count = #helpers }, false, { err = "already_assisted", count = #helpers }
            end
        end
        table.insert(helpers, context.user_id)
        return { helpers = helpers, count = #helpers }, true, #helpers
    end)
    if not write_ok then
        if type(err_or_cnt) == "table" then
            return nk.json_encode({ ok = false, error = err_or_cnt.err, count = err_or_cnt.count })
        end
        return nk.json_encode({ ok = false, error = tostring(err_or_cnt or "assist_conflict") })
    end

    -- Commit daily assist quota after target accepted
    update_storage_atomic(COLLECTION_SOCIAL, "hophap_daily", context.user_id, 0, function(d)
        local cur = (d and d.day == today_key) and d or { day = today_key, used = 0 }
        cur.used = (tonumber(cur.used) or 0) + 1
        return cur, true, cur.used
    end)
    return nk.json_encode({ ok = true, count = (saved and saved.count) or tonumber(err_or_cnt) or 1 })
end

local function rpc_get_my_hophap(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized", count = 0 })
    end
    local key = "hophap_" .. context.user_id
    local data = read_storage(COLLECTION_SOCIAL, key, SYSTEM_USER_ID) or { helpers = {}, count = 0 }
    return nk.json_encode({ ok = true, count = #(data.helpers or {}) })
end

local function rpc_consume_hophap(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local key = "hophap_" .. context.user_id
    local consumed_count = 0
    update_storage_atomic(COLLECTION_SOCIAL, key, SYSTEM_USER_ID, 0, function(data)
        consumed_count = (data and data.helpers and #data.helpers) or 0
        return { helpers = {}, count = 0 }, true, consumed_count
    end)
    return nk.json_encode({ ok = true, consumed = consumed_count })
end

-- =========================================================================
-- PHASE 9: REAL-TIME PVP DUEL INVITE & DETERMINISTIC MATCH SYNC (20s TTL)
-- =========================================================================
local DUEL_INVITE_TTL_MS = 20000
local DUEL_STRANGER_PAIR_COOLDOWN_MS = 60000
local DUEL_DECLINED_PAIR_COOLDOWN_MS = 120000

local function sanitize_duel_snapshot_json(raw_json, user_id, fallback_name)
    local card = read_storage(COLLECTION_PROFILE, "card", user_id)
    local dec_ok, snap = pcall(nk.json_decode, (raw_json and raw_json ~= "") and raw_json or "{}")
    if not dec_ok or type(snap) ~= "table" then snap = {} end

    local max_realm = (card and tonumber(card.realmIndex)) or 0
    local realm = math.max(0, math.min(max_realm, math.floor(tonumber(snap.realmIndex) or max_realm)))
    local max_pwr = (card and tonumber(card.combatPower)) or compute_realm_power_ceiling(realm)
    local pwr = math.max(100, math.min(max_pwr, tonumber(snap.combatPower) or max_pwr))
    local max_hp_cap = (card and tonumber(card.pvpMaxHp) and tonumber(card.pvpMaxHp) * 1.15) or math.max(500, pwr * 4.0)
    local max_atk_cap = (card and tonumber(card.pvpAtk) and tonumber(card.pvpAtk) * 1.15) or math.max(60, pwr * 0.35)

    local clean_name = utf8_truncate(trim_collapse_spaces(strip_rich_text_tags(tostring(snap.daoName or (card and card.daoName) or fallback_name or "Tu Sĩ"))), 24)
    if clean_name == "" or contains_bad_word(clean_name) then clean_name = "Tu Sĩ" end

    snap.userId = user_id
    snap.daoName = clean_name
    snap.realmText = utf8_truncate(trim_collapse_spaces(strip_rich_text_tags(tostring(snap.realmText or "Luyện Khí"))), 28)
    snap.realmIndex = realm
    snap.subStage = math.max(1, math.min(10, math.floor(tonumber(snap.subStage) or (card and card.subStage) or 1)))
    snap.gender = math.max(0, math.min(1, math.floor(tonumber(snap.gender) or (card and card.gender) or 0)))
    snap.avatarId = math.max(0, math.min(20, math.floor(tonumber(snap.avatarId) or 0)))
    snap.avatarFrame = math.max(0, math.min(20, math.floor(tonumber(snap.avatarFrame) or 0)))
    snap.combatPower = pwr
    snap.maxHp = math.max(100, math.min(max_hp_cap, tonumber(snap.maxHp) or (card and card.pvpMaxHp) or 220))
    snap.atk = math.max(10, math.min(max_atk_cap, tonumber(snap.atk) or (card and card.pvpAtk) or 28))
    snap.defPct = math.max(0, math.min(0.80, tonumber(snap.defPct) or 0))
    snap.critChance = math.max(0.05, math.min(0.95, tonumber(snap.critChance) or 0.08))
    snap.critMult = math.max(1.2, math.min(5.0, tonumber(snap.critMult) or 1.6))
    snap.speed = math.max(0.5, math.min(5.0, tonumber(snap.speed) or 1.0))
    snap.armorPen = math.max(0, math.min(0.85, tonumber(snap.armorPen) or 0))
    snap.bestSwordLevel = math.max(1, math.min(10, math.floor(tonumber(snap.bestSwordLevel) or 1)))
    snap.swordCount = math.max(1, math.min(8, math.floor(tonumber(snap.swordCount) or 1)))
    return nk.json_encode(snap), pwr
end

local function rpc_send_duel_invite(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not is_valid_uuid(req.targetUserId) then
        return nk.json_encode({ ok = false, error = "invalid_target", message = "Không tìm thấy Đạo Hữu mục tiêu!" })
    end
    local target_uid = req.targetUserId
    if target_uid == context.user_id then
        return nk.json_encode({ ok = false, error = "cannot_self_duel", message = "Không thể tự tỷ thí với chính mình!" })
    end

    local now_ms = nk.time()
    touch_user_presence(context.user_id, now_ms, nil, false)

    -- Check target online presence & duel invite preference in a single batch read
    local target_objs = nk.storage_read({
        { collection = COLLECTION_SOCIAL, key = "presence_" .. target_uid, user_id = SYSTEM_USER_ID },
        { collection = COLLECTION_USER_META, key = "social_prefs", user_id = target_uid }
    })
    local target_last_seen = 0
    local target_allows_duel = true
    if target_objs then
        for _, obj in ipairs(target_objs) do
            if obj and type(obj.value) == "table" then
                if obj.collection == COLLECTION_SOCIAL and obj.key == ("presence_" .. target_uid) then
                    target_last_seen = tonumber(obj.value.lastSeenMs) or 0
                elseif obj.collection == COLLECTION_USER_META and obj.key == "social_prefs" then
                    if obj.value.allowDuelInvites == false then target_allows_duel = false end
                end
            end
        end
    end
    if not target_allows_duel then
        return nk.json_encode({ ok = false, error = "target_duel_disabled", message = "Đạo Hữu này hiện đang tắt nhận lời mời tỷ thí!" })
    end
    if not is_presence_online(target_last_seen, now_ms) then
        return nk.json_encode({ ok = false, error = "target_offline", message = "Đạo Hữu này đang ngoại tuyến, không thể gửi lời mời tỷ thí!" })
    end

    local is_friend = are_mutual_friends(context.user_id, target_uid)
    local prev_out = read_storage(COLLECTION_SOCIAL, "duel_out_" .. context.user_id, SYSTEM_USER_ID)
    if prev_out and (now_ms - (tonumber(prev_out.createdAtMs) or 0)) < 3000 then
        return nk.json_encode({ ok = false, error = "duel_cooldown", message = "Xin chờ 3 giây giữa các lời mời tỷ thí!" })
    end

    -- Anti-griefing cooldown for unsolicited stranger invites (60s normal, 120s after decline)
    local pair_key = "duel_pair_" .. context.user_id .. "_" .. target_uid
    if not is_friend then
        local pair_rec = read_storage(COLLECTION_SOCIAL, pair_key, SYSTEM_USER_ID)
        if pair_rec and (tonumber(pair_rec.blockedUntilMs) or 0) > now_ms then
            return nk.json_encode({ ok = false, error = "duel_pair_cooldown", message = "Xin chờ thêm trước khi mời lại Đạo Hữu này!" })
        end
    end

    local invite_id = "duel_" .. tostring(now_ms) .. "_" .. string.sub(context.user_id, 1, 8)
    local raw_snap_json = tostring(req.challengerSnapshotJson or "")
    if #raw_snap_json > 4096 then
        return nk.json_encode({ ok = false, error = "snapshot_too_large", message = "Dữ liệu chỉ số tỷ thí vượt giới hạn." })
    end
    local safe_snap_json, safe_power = sanitize_duel_snapshot_json(raw_snap_json, context.user_id, req.challengerName)

    local rec = {
        inviteId = invite_id,
        status = "pending",
        isMutualFriend = is_friend,
        challengerId = context.user_id,
        challengerName = resolve_authoritative_sender_name(context.user_id, req.challengerName, context.username),
        challengerRealm = utf8_truncate(trim_collapse_spaces(strip_rich_text_tags(tostring(req.challengerRealm or "Luyện Khí"))), 28),
        challengerPower = safe_power,
        challengerGender = math.max(0, math.min(1, math.floor(tonumber(req.challengerGender) or 0))),
        challengerAvatarId = math.max(0, math.min(20, math.floor(tonumber(req.challengerAvatarId) or 0))),
        challengerAvatarFrame = math.max(0, math.min(20, math.floor(tonumber(req.challengerAvatarFrame) or 0))),
        challengerSnapshotJson = safe_snap_json,
        targetUserId = target_uid,
        targetName = utf8_truncate(trim_collapse_spaces(strip_rich_text_tags(tostring(req.targetName or "Đạo Hữu"))), 24),
        defenderSnapshotJson = "",
        sharedSeed = 0,
        createdAtMs = now_ms,
        expiresAtMs = now_ms + DUEL_INVITE_TTL_MS,
        resolvedAtMs = 0
    }

    -- Strict atomic 1-at-a-time 20s pending lock + 5s post-expire/post-decline breathing gap (anti-spam!)
    local lock_err_code = nil
    local lock_err_msg = nil
    local lock_ok = update_storage_atomic(COLLECTION_SOCIAL, "duel_in_" .. target_uid, SYSTEM_USER_ID, 0, function(existing_in)
        lock_err_code = nil
        lock_err_msg = nil
        if type(existing_in) == "table" and existing_in.inviteId then
            local exp = tonumber(existing_in.expiresAtMs) or 0
            if existing_in.status == "pending" then
                if exp > now_ms then
                    if existing_in.challengerId == context.user_id then
                        lock_err_code = "already_invited"
                        lock_err_msg = "Bạn đã gửi lời mời tỷ thí tới Đạo Hữu này, vui lòng chờ đối phương phản hồi!"
                    else
                        lock_err_code = "target_busy"
                        lock_err_msg = "Vui lòng thử lại sau do đối phương đang có lời mời tỷ thí từ người khác!"
                    end
                    return existing_in, false, nil
                elseif exp > 0 and (exp + DUEL_TARGET_COOLDOWN_GAP_MS) > now_ms then
                    local wait_sec = math.max(1, math.ceil((exp + DUEL_TARGET_COOLDOWN_GAP_MS - now_ms) / 1000))
                    lock_err_code = "target_cooldown_gap"
                    lock_err_msg = "Vui lòng thử lại sau " .. tostring(wait_sec) .. " giây do đối phương vừa kết thúc lời mời tỷ thí!"
                    return existing_in, false, nil
                end
            else
                local resolved_at = tonumber(existing_in.resolvedAtMs) or 0
                if resolved_at > 0 and (resolved_at + DUEL_TARGET_COOLDOWN_GAP_MS) > now_ms then
                    local wait_sec = math.max(1, math.ceil((resolved_at + DUEL_TARGET_COOLDOWN_GAP_MS - now_ms) / 1000))
                    lock_err_code = "target_cooldown_gap"
                    lock_err_msg = "Vui lòng thử lại sau " .. tostring(wait_sec) .. " giây do đối phương vừa xử lý lời mời tỷ thí!"
                    return existing_in, false, nil
                end
            end
        end
        return rec, true, nil
    end)

    if lock_err_code then
        return nk.json_encode({ ok = false, error = lock_err_code, message = lock_err_msg })
    end
    if not lock_ok then
        return nk.json_encode({ ok = false, error = "target_busy", message = "Vui lòng thử lại sau do đối phương đang có lời mời tỷ thí từ người khác!" })
    end

    if not is_friend then
        pcall(write_storage, COLLECTION_SOCIAL, pair_key, { blockedUntilMs = now_ms + DUEL_STRANGER_PAIR_COOLDOWN_MS }, SYSTEM_USER_ID, 0)
    end
    write_storage(COLLECTION_SOCIAL, "duel_out_" .. context.user_id, rec, SYSTEM_USER_ID, 0)
    return nk.json_encode({ ok = true, inviteId = invite_id, expiresAtMs = rec.expiresAtMs, serverNowMs = now_ms })
end

local function rpc_poll_duel_invites(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local now_ms = nk.time()
    local in_key = "duel_in_" .. context.user_id
    local out_key = "duel_out_" .. context.user_id
    local pres_key = "presence_" .. context.user_id
    local objs = nk.storage_read({
        { collection = COLLECTION_SOCIAL, key = in_key, user_id = SYSTEM_USER_ID },
        { collection = COLLECTION_SOCIAL, key = out_key, user_id = SYSTEM_USER_ID },
        { collection = COLLECTION_SOCIAL, key = pres_key, user_id = SYSTEM_USER_ID },
        { collection = COLLECTION_USER_META, key = "social_prefs", user_id = context.user_id }
    })
    local incoming = nil
    local outgoing = nil
    local prev_last_seen = 0
    local allow_duel = true
    if objs then
        for _, o in ipairs(objs) do
            if o.key == in_key then incoming = o.value
            elseif o.key == out_key then outgoing = o.value
            elseif o.key == pres_key and type(o.value) == "table" then prev_last_seen = tonumber(o.value.lastSeenMs) or 0
            elseif o.collection == COLLECTION_USER_META and o.key == "social_prefs" and type(o.value) == "table" then
                if o.value.allowDuelInvites == false then allow_duel = false end
            end
        end
    end
    touch_user_presence(context.user_id, now_ms, prev_last_seen, false)

    local in_out = nil
    if incoming and type(incoming) == "table" and incoming.inviteId then
        local exp = tonumber(incoming.expiresAtMs) or 0
        if incoming.status == "pending" and exp > now_ms then
            in_out = incoming
            in_out.remainingMs = math.max(0, exp - now_ms)
        end
    end

    local out_res = nil
    if outgoing and type(outgoing) == "table" and outgoing.inviteId then
        local exp = tonumber(outgoing.expiresAtMs) or 0
        if outgoing.status == "pending" and exp <= now_ms then
            outgoing.status = "expired"
            write_storage(COLLECTION_SOCIAL, "duel_out_" .. context.user_id, outgoing, SYSTEM_USER_ID, 0)
            out_res = outgoing
        elseif outgoing.status == "pending" or outgoing.status == "accepted" or outgoing.status == "declined" then
            -- Shallow copy BEFORE mutating outgoing.status = "consumed" (fixes P0-3 Lua reference mutation bug!)
            local reply_status = outgoing.status
            out_res = {}
            for k, v in pairs(outgoing) do out_res[k] = v end
            out_res.status = reply_status
            out_res.remainingMs = math.max(0, exp - now_ms)
            -- Once challenger consumes terminal status (accepted/declined), mark delivered so it never fires twice
            if reply_status ~= "pending" then
                outgoing.status = "consumed"
                write_storage(COLLECTION_SOCIAL, "duel_out_" .. context.user_id, outgoing, SYSTEM_USER_ID, 0)
            end
        end
    end

    return nk.json_encode({
        ok = true,
        serverNowMs = now_ms,
        allowDuelInvites = allow_duel,
        incoming = in_out,
        outgoing = out_res
    })
end

local function rpc_respond_duel_invite(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not req.inviteId then
        return nk.json_encode({ ok = false, error = "invalid_request" })
    end
    local now_ms = nk.time()
    local invite_id = tostring(req.inviteId)
    local accept = (req.accept == true)
    local cancel_own = (req.cancelOwn == true)

    if cancel_own then
        local out_rec = read_storage(COLLECTION_SOCIAL, "duel_out_" .. context.user_id, SYSTEM_USER_ID)
        if out_rec and out_rec.inviteId == invite_id then
            out_rec.status = "consumed"
            write_storage(COLLECTION_SOCIAL, "duel_out_" .. context.user_id, out_rec, SYSTEM_USER_ID, 0)
            if out_rec.targetUserId then
                update_storage_atomic(COLLECTION_SOCIAL, "duel_in_" .. out_rec.targetUserId, SYSTEM_USER_ID, 0, function(t_in)
                    if t_in and t_in.inviteId == invite_id and t_in.status == "pending" then
                        t_in.status = "cancelled"
                        t_in.resolvedAtMs = now_ms
                        return t_in, true, nil
                    end
                    return t_in, false, nil
                end)
            end
        end
        return nk.json_encode({ ok = true, status = "cancelled" })
    end

    local raw_def_snap = tostring(req.defenderSnapshotJson or "")
    if accept and #raw_def_snap > 4096 then
        return nk.json_encode({ ok = false, error = "snapshot_too_large", message = "Dữ liệu chỉ số tỷ thí vượt giới hạn." })
    end
    local def_snap = accept and select(1, sanitize_duel_snapshot_json(raw_def_snap, context.user_id, context.username)) or ""
    local shared_seed = accept and ((now_ms % 2000000000) + math.random(1, 99999)) or 0
    local err_code = nil
    local err_msg = nil
    local committed_rec = nil

    local write_ok = update_storage_atomic(COLLECTION_SOCIAL, "duel_in_" .. context.user_id, SYSTEM_USER_ID, 0, function(rec)
        if not rec or rec.inviteId ~= invite_id then
            err_code = "invite_not_found"
            err_msg = "Lời mời tỷ thí đã hết hạn hoặc bị hủy!"
            return rec, false, nil
        end
        if rec.status ~= "pending" or (tonumber(rec.expiresAtMs) or 0) <= now_ms then
            err_code = "invite_expired"
            err_msg = "Lời mời tỷ thí đã quá thời gian 20 giây!"
            return rec, false, nil
        end
        if not accept then
            rec.status = "declined"
            rec.resolvedAtMs = now_ms
        else
            rec.status = "accepted"
            rec.resolvedAtMs = now_ms
            rec.defenderSnapshotJson = def_snap
            rec.sharedSeed = shared_seed
        end
        committed_rec = rec
        return rec, true, nil
    end)

    if err_code then
        return nk.json_encode({ ok = false, error = err_code, message = err_msg })
    end
    if not write_ok or not committed_rec then
        return nk.json_encode({ ok = false, error = "invite_conflict", message = "Lời mời tỷ thí vừa thay đổi trạng thái!" })
    end

    if committed_rec.challengerId then
        write_storage(COLLECTION_SOCIAL, "duel_out_" .. committed_rec.challengerId, committed_rec, SYSTEM_USER_ID, 0)
        if not accept and committed_rec.isMutualFriend ~= true then
            pcall(write_storage, COLLECTION_SOCIAL, "duel_pair_" .. committed_rec.challengerId .. "_" .. context.user_id, { blockedUntilMs = now_ms + DUEL_DECLINED_PAIR_COOLDOWN_MS }, SYSTEM_USER_ID, 0)
        end
    end
    if not accept then
        return nk.json_encode({ ok = true, status = "declined" })
    end
    return nk.json_encode({
        ok = true,
        status = "accepted",
        inviteId = committed_rec.inviteId,
        sharedSeed = shared_seed,
        challengerSnapshotJson = committed_rec.challengerSnapshotJson,
        defenderSnapshotJson = def_snap
    })
end

-- =========================================================
-- 8. SERVER-AUTHORITATIVE ONE-TIME GIFTCODE CLAIM RPC
-- =========================================================
local function rpc_redeem_giftcode(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" then
        return nk.json_encode({ ok = false, error = "invalid_payload" })
    end
    local code = string.upper(string.gsub(trim_collapse_spaces(tostring(req.code or "")), "%s+", ""))
    if #code < 2 or #code > 32 or string.find(code, "[^A-Z0-9_%-]") then
        return nk.json_encode({ ok = false, error = "invalid_code" })
    end

    local already = false
    local write_ok = update_storage_atomic(COLLECTION_USER_META, "giftcodes", context.user_id, 0, function(cur_meta)
        already = false
        local m = cur_meta or {}
        if type(m.redeemedGiftCodes) ~= "table" then m.redeemedGiftCodes = {} end
        if m.redeemedGiftCodes[code] == true then
            already = true
            return m, false, nil
        end
        m.redeemedGiftCodes[code] = true
        m.updatedAtMs = nk.time()
        return m, true, nil
    end)
    if already then
        return nk.json_encode({ ok = false, error = "already_redeemed", message = "Tài khoản này đã nhận mã Giftcode này trên máy chủ rồi!" })
    end
    if not write_ok then
        return nk.json_encode({ ok = false, error = "redeem_conflict" })
    end
    return nk.json_encode({ ok = true, code = code })
end

ensure_leaderboards()
-- Internal server-only Auth RPCs (guarded by require_internal_only)
nk.register_rpc(rpc_internal_check_availability,    "rpc_internal_check_availability")
nk.register_rpc(rpc_internal_register_meta,         "rpc_internal_register_meta")
nk.register_rpc(rpc_internal_resolve_login,         "rpc_internal_resolve_login")
nk.register_rpc(rpc_internal_upgrade_legacy_account,"rpc_internal_upgrade_legacy_account")
nk.register_rpc(rpc_internal_link_guest,            "rpc_internal_link_guest")
nk.register_rpc(rpc_internal_set_otp,               "rpc_internal_set_otp")
nk.register_rpc(rpc_internal_confirm_reset,         "rpc_internal_confirm_reset")
nk.register_rpc(rpc_internal_change_password,       "rpc_internal_change_password")
nk.register_rpc(rpc_internal_update_email,          "rpc_internal_update_email")
nk.register_rpc(rpc_internal_rotate_recovery_code,  "rpc_internal_rotate_recovery_code")
nk.register_rpc(rpc_internal_logout_all,            "rpc_internal_logout_all")
nk.register_rpc(rpc_internal_get_account_status,    "rpc_internal_get_account_status")

-- Public authenticated Player RPCs
nk.register_rpc(rpc_register_account_meta, "rpc_register_account_meta")
nk.register_rpc(rpc_claim_dao_name,        "rpc_claim_dao_name")
nk.register_rpc(rpc_release_dao_name,      "rpc_release_dao_name")
nk.register_rpc(rpc_save_cloud_slots,      "rpc_save_cloud_slots")
nk.register_rpc(rpc_load_cloud_slots,      "rpc_load_cloud_slots")
nk.register_rpc(rpc_list_cloud_backups,    "rpc_list_cloud_backups")
nk.register_rpc(rpc_restore_cloud_backup,  "rpc_restore_cloud_backup")
nk.register_rpc(rpc_restore_deleted_slot,  "rpc_restore_deleted_slot")
nk.register_rpc(rpc_get_public_profile,        "rpc_get_public_profile")
nk.register_rpc(rpc_get_public_profiles_batch, "rpc_get_public_profiles_batch")
nk.register_rpc(rpc_submit_leaderboards,       "rpc_submit_leaderboards")
nk.register_rpc(rpc_post_world_chat,           "rpc_post_world_chat")
nk.register_rpc(rpc_get_world_chat,            "rpc_get_world_chat")
nk.register_rpc(rpc_post_dm,                   "rpc_post_dm")
nk.register_rpc(rpc_get_dm,                    "rpc_get_dm")
nk.register_rpc(rpc_get_dm_unread_summary,     "rpc_get_dm_unread_summary")
nk.register_rpc(rpc_assist_hophap,         "rpc_assist_hophap")
nk.register_rpc(rpc_get_my_hophap,         "rpc_get_my_hophap")
nk.register_rpc(rpc_consume_hophap,        "rpc_consume_hophap")
nk.register_rpc(rpc_send_duel_invite,      "rpc_send_duel_invite")
nk.register_rpc(rpc_poll_duel_invites,     "rpc_poll_duel_invites")
nk.register_rpc(rpc_respond_duel_invite,   "rpc_respond_duel_invite")
nk.register_rpc(rpc_ping_presence,         "rpc_ping_presence")
nk.register_rpc(rpc_set_duel_preference,   "rpc_set_duel_preference")
nk.register_rpc(rpc_get_duel_preference,   "rpc_get_duel_preference")
nk.register_rpc(rpc_redeem_giftcode,       "rpc_redeem_giftcode")
nk.logger_info("[KhiVanChiTu] Nakama Lua v3.3 loaded: Hardened Auth/OTP + Symmetric Friends/Presence + 20s/5s Duel Locks + 5-Layer CloudSave + Giftcode RPC (38 RPCs) ready.")
