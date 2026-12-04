local nk = require("nakama")

local SYSTEM_USER_ID = "00000000-0000-0000-0000-000000000000"
local COLLECTION_SOCIAL  = "khivan_social"
local COLLECTION_NAMES   = "khivan_names"
local COLLECTION_CLOUD   = "khivan_cloud_saves"
local COLLECTION_PROFILE = "khivan_profiles"
local COLLECTION_AUTH    = "khivan_accounts"

local CHAT_RATE_LIMIT_MS = 2500
local DM_RATE_LIMIT_MS = 1500

-- =========================================================
-- 1. LEADERBOARDS (4 OFFICIAL BOARDS + LEGACY COMPAT)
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
            nk.leaderboard_create(b.id, false, b.sort, b.operator, nil, { game = "KhiVanChiTu" })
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
        permission_read = perm_read ~= nil and perm_read or 2,
        permission_write = 0
    }})
end

-- Atomic optimistic-concurrency read-modify-write helper for shared lists/counters.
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

local function check_and_mark_chat_cooldown(user_id, cooldown_ms)
    if not user_id or user_id == "" then return false, 0 end
    local now_ms = nk.time()
    local cd, ver = read_storage_full(COLLECTION_SOCIAL, "chat_cooldown", user_id)
    local prev_ms = (cd and tonumber(cd.ts)) or 0
    if (now_ms - prev_ms) < cooldown_ms then
        return false, now_ms
    end
    pcall(function()
        write_storage(COLLECTION_SOCIAL, "chat_cooldown", { ts = now_ms }, user_id, 0, ver or "*")
    end)
    return true, now_ms
end

-- =========================================================
-- 2. VIETNAMESE DIACRITIC FOLDING, PROFANITY & NAME GUARD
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

local function fold_vietnamese_ascii(s)
    if not s or s == "" then return "" end
    local out = s
    for k, v in pairs(VN_MAP) do
        out = string.gsub(out, k, v)
    end
    return string.lower(out)
end

local function trim_collapse_spaces(s)
    if not s then return "" end
    s = string.gsub(s, "^%s+", "")
    s = string.gsub(s, "%s+$", "")
    s = string.gsub(s, "%s+", " ")
    return s
end

local function utf8_len_approx(s)
    local _, count = string.gsub(s, "[^\128-\193]", "")
    return count
end

-- Normalized ASCII bad-word roots & abbreviations (unambiguous after folding)
local BAD_WORDS_EXACT = {
    "dm", "dmm", "dkm", "dcm", "dcmm", "vcl", "vl", "vkl", "clgt", "cc", "loz", "l0n",
    "c4c", "cak", "dit", "djt", "d3o", "cave", "occho",
    "fuck", "fck", "shit", "bitch", "asshole", "dick", "pussy", "cunt", "bastard"
}

-- Accented Vietnamese vulgar words that must NOT collide with clean words ("các", "lớn", "đi", "đủ", "đeo", "buổi")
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

local function contains_bad_word(text)
    if not text or text == "" then return false end
    -- 1. Check diacritic-exact Vietnamese vulgar words first
    for _, vw in ipairs(BAD_WORDS_VN_ACCENTED) do
        if string.find(text, vw, 1, true) then return true end
    end
    local ascii = fold_vietnamese_ascii(text)
    -- Normalize leetspeak & separators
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
    -- Also detect spaced-out single letters like "d m" or "v l" or "c c"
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
    local msg = trim_collapse_spaces(tostring(raw or ""))
    if msg == "" then return "", true, "empty_message" end
    if #msg > 240 then msg = string.sub(msg, 1, 240) end

    -- Block extreme character spam e.g. "aaaaaaaaaa"
    local ascii_check = fold_vietnamese_ascii(msg)
    if string.find(ascii_check, "(.)%1%1%1%1%1%1") then
        return "", true, "spam_repeated_chars"
    end

    -- Replace bad words token-by-token while preserving clean Vietnamese words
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

    -- Catch multi-token spaced bypasses like "d m" or "địt mẹ"
    if contains_bad_word(rebuilt) then
        -- Mask entire offending phrase if spaced bypass detected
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
    local clean = trim_collapse_spaces(tostring(raw_name or ""))
    local ulen = utf8_len_approx(clean)
    if ulen < 3 then
        return nil, nil, "Đạo hiệu phải có tối thiểu 3 ký tự."
    end
    if ulen > 16 then
        return nil, nil, "Đạo hiệu tối đa 16 ký tự."
    end

    local ascii = fold_vietnamese_ascii(clean)
    -- Only allow letters, digits, and single spaces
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

    -- Canonical uniqueness key (case-insensitive & space-insensitive so "Thanh Van" == "thanh  van")
    local name_key = "name_" .. nospace
    return clean, name_key, nil
end

-- =========================================================
-- 3. ACCOUNT REGISTRY METADATA & UNIQUE DAO NAME LOCK
-- =========================================================
local function rpc_register_account_meta(context, payload)
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" then
        return nk.json_encode({ ok = false, error = "invalid_payload" })
    end
    local uname = string.lower(trim_collapse_spaces(tostring(req.username or "")))
    if #uname < 4 or #uname > 20 or string.find(uname, "[^a-z0-9_%.]") then
        return nk.json_encode({ ok = false, error = "Tên tài khoản cần 4–20 ký tự (a-z, 0-9, _)." })
    end

    local acc_key = "acc_" .. uname
    local existing, _ = read_storage_full(COLLECTION_AUTH, acc_key, SYSTEM_USER_ID)
    if existing and existing.ownerId and existing.ownerId ~= context.user_id then
        return nk.json_encode({ ok = false, error = "Tên tài khoản này đã tồn tại! Vui lòng chọn tên khác hoặc chuyển sang Đăng Nhập." })
    end
    if req.checkOnly == true then
        return nk.json_encode({ ok = true, available = true, username = uname })
    end

    local write_ok = pcall(function()
        if not existing then
            nk.storage_write({{
                collection = COLLECTION_AUTH,
                key = acc_key,
                user_id = SYSTEM_USER_ID,
                value = { ownerId = context.user_id, username = uname, createdAt = nk.time() },
                version = "*",
                permission_read = 0,
                permission_write = 0
            }})
        end
    end)
    if not write_ok then
        return nk.json_encode({ ok = false, error = "Tên tài khoản này vừa được người khác đăng ký!" })
    end
    return nk.json_encode({ ok = true, username = uname, userId = context.user_id })
end

local function rpc_claim_dao_name(context, payload)
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" then
        return nk.json_encode({ ok = false, error = "Dữ liệu đặt tên không hợp lệ." })
    end

    local slot_idx = tonumber(req.slotIndex) or 0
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

    -- Atomic conditional claim FIRST (version = "*" fails if another user claimed it in the same millisecond)
    local claim_ok = pcall(function()
        nk.storage_write({{
            collection = COLLECTION_NAMES,
            key = name_key,
            user_id = SYSTEM_USER_ID,
            value = {
                ownerId = context.user_id,
                slotIndex = slot_idx,
                daoName = clean_name,
                claimedAt = nk.time()
            },
            version = ver or "*",
            permission_read = 2,
            permission_write = 0
        }})
    end)

    if not claim_ok then
        return nk.json_encode({ ok = false, error = "Đạo hiệu '" .. clean_name .. "' vừa có đạo hữu khác đăng ký!" })
    end

    -- Release previous name ONLY AFTER the new claim succeeded so a failed race never drops the player's old name
    if req.previousDaoName and req.previousDaoName ~= "" then
        local _, prev_key, _ = validate_dao_name(req.previousDaoName)
        if prev_key and prev_key ~= name_key then
            local prev_val, _ = read_storage_full(COLLECTION_NAMES, prev_key, SYSTEM_USER_ID)
            if prev_val and prev_val.ownerId == context.user_id and tonumber(prev_val.slotIndex) == slot_idx then
                pcall(function()
                    nk.storage_delete({{ collection = COLLECTION_NAMES, key = prev_key, user_id = SYSTEM_USER_ID }})
                end)
            end
        end
    end

    return nk.json_encode({ ok = true, daoName = clean_name })
end

local function rpc_release_dao_name(context, payload)
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not req.daoName then
        return nk.json_encode({ ok = false })
    end
    local slot_idx = tonumber(req.slotIndex) or 0
    local _, name_key, _ = validate_dao_name(req.daoName)
    if not name_key then return nk.json_encode({ ok = false }) end

    local existing, _ = read_storage_full(COLLECTION_NAMES, name_key, SYSTEM_USER_ID)
    if existing and existing.ownerId == context.user_id and tonumber(existing.slotIndex) == slot_idx then
        pcall(function()
            nk.storage_delete({{ collection = COLLECTION_NAMES, key = name_key, user_id = SYSTEM_USER_ID }})
        end)
    end
    return nk.json_encode({ ok = true })
end

-- =========================================================
-- 4. CLOUD SAVE (3 CHARACTER SLOTS) & PUBLIC INSPECTOR CARD
-- =========================================================
local function rpc_save_cloud_slots(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" then
        return nk.json_encode({ ok = false, error = "invalid_cloud_payload" })
    end

    local record = {
        slot0 = tostring(req.slot0 or ""),
        slot1 = tostring(req.slot1 or ""),
        slot2 = tostring(req.slot2 or ""),
        activeSlot = tonumber(req.activeSlot) or 0,
        updatedAtMs = nk.time()
    }
    write_storage(COLLECTION_CLOUD, "slots_v1", record, context.user_id, 1)

    if type(req.publicProfile) == "table" then
        req.publicProfile.userId = context.user_id
        req.publicProfile.updatedAtMs = nk.time()
        write_storage(COLLECTION_PROFILE, "card", req.publicProfile, context.user_id, 2)
    end

    return nk.json_encode({ ok = true, updatedAtMs = record.updatedAtMs })
end

local function rpc_load_cloud_slots(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local data = read_storage(COLLECTION_CLOUD, "slots_v1", context.user_id)
    if not data then
        return nk.json_encode({ ok = true, hasCloud = false })
    end
    return nk.json_encode({
        ok = true,
        hasCloud = true,
        slot0 = data.slot0 or "",
        slot1 = data.slot1 or "",
        slot2 = data.slot2 or "",
        activeSlot = data.activeSlot or 0,
        updatedAtMs = data.updatedAtMs or 0
    })
end

local function rpc_get_public_profile(context, payload)
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not req.targetUserId or req.targetUserId == "" then
        return nk.json_encode({ ok = false })
    end
    local card = read_storage(COLLECTION_PROFILE, "card", tostring(req.targetUserId))
    if not card then
        return nk.json_encode({ ok = false })
    end
    return nk.json_encode({ ok = true, profile = card })
end

-- =========================================================
-- 5. WORLD CHAT, DIRECT MESSAGES (WITH FILTER) & HO PHAP
-- =========================================================
local function sanitize_sender_name(raw_name, fallback)
    local sender = trim_collapse_spaces(tostring(raw_name or fallback or "Đạo Hữu"))
    if sender == "" or contains_bad_word(sender) then
        return "Đạo Hữu"
    end
    if #sender > 48 then sender = string.sub(sender, 1, 48) end
    return sender
end

local function rpc_post_world_chat(context, payload)
    local req = {}
    if payload and payload ~= "" then
        local ok, decoded = pcall(nk.json_decode, payload)
        if ok and type(decoded) == "table" then req = decoded end
    end

    local kind = tostring(req.kind or "chat")
    local now_ms = nk.time()
    if kind ~= "announce" then
        if not context.user_id or context.user_id == "" then
            return nk.json_encode({ ok = false, error = "unauthorized" })
        end
        local allowed, checked_ts = check_and_mark_chat_cooldown(context.user_id, CHAT_RATE_LIMIT_MS)
        now_ms = checked_ts
        if not allowed then
            return nk.json_encode({ ok = false, error = "rate_limited", message = "Xin chờ 2.5 giây giữa mỗi tin nhắn!" })
        end
    end

    local raw_msg = tostring(req.message or "")
    local msg = raw_msg
    if kind ~= "announce" then
        local cleaned, blocked, reason = sanitize_chat_message(raw_msg)
        if blocked then
            return nk.json_encode({ ok = false, error = reason or "profanity_blocked", message = "Tin nhắn chứa ngôn từ không phù hợp hoặc lặp ký tự!" })
        end
        msg = cleaned
    else
        if #msg > 220 then msg = string.sub(msg, 1, 220) end
    end

    local sender = kind == "announce"
        and trim_collapse_spaces(tostring(req.daoName or context.username or "Thiên Đạo"))
        or sanitize_sender_name(req.daoName, context.username)

    local write_ok, _, saved = update_storage_atomic(COLLECTION_SOCIAL, "world_chat", SYSTEM_USER_ID, 2, function(data)
        local items = (data and data.items) or {}
        table.insert(items, {
            id = nk.uuid_v4(),
            userId = context.user_id,
            daoName = sender,
            kind = kind,
            message = msg,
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
    return nk.json_encode({ ok = true, count = #(saved.items or {}), cleanedMessage = msg })
end

local function rpc_get_world_chat(context, payload)
    local data = read_storage(COLLECTION_SOCIAL, "world_chat", SYSTEM_USER_ID)
    local items = data and data.items or nil
    if type(items) ~= "table" or #items == 0 then
        return '{"ok":true,"items":[]}'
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
    if not ok or type(req) ~= "table" or not req.targetUserId or req.targetUserId == "" or not req.message then
        return nk.json_encode({ ok = false, error = "invalid_dm" })
    end

    local allowed, now_ms = check_and_mark_chat_cooldown(context.user_id, DM_RATE_LIMIT_MS)
    if not allowed then
        return nk.json_encode({ ok = false, error = "rate_limited" })
    end

    local cleaned, blocked, reason = sanitize_chat_message(req.message)
    if blocked then
        return nk.json_encode({ ok = false, error = reason or "profanity_blocked" })
    end

    local sender = sanitize_sender_name(req.daoName, context.username)
    local key = dm_key(context.user_id, req.targetUserId)
    -- Private DM records use permission_read = 0 so only rpc_get_dm (participant-scoped) can read them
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
        return nk.json_encode({ ok = false, error = "dm_write_conflict" })
    end
    return nk.json_encode({ ok = true, items = saved.items or {} })
end

local function rpc_get_dm(context, payload)
    if not context.user_id or context.user_id == "" then
        return '{"ok":false,"error":"unauthorized","items":[]}'
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not req.targetUserId or req.targetUserId == "" then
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

local function rpc_assist_hophap(context, payload)
    if not context.user_id or context.user_id == "" then
        return nk.json_encode({ ok = false, error = "unauthorized" })
    end
    local ok, req = pcall(nk.json_decode, payload or "{}")
    if not ok or type(req) ~= "table" or not req.targetUserId or req.targetUserId == "" then
        return nk.json_encode({ ok = false, error = "missing_target" })
    end
    local target = tostring(req.targetUserId)
    if target == context.user_id then
        return nk.json_encode({ ok = false, error = "cannot_self_assist" })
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
    return nk.json_encode({ ok = true, count = (saved and saved.count) or tonumber(err_or_cnt) or 1 })
end

local function rpc_get_my_hophap(context, payload)
    local key = "hophap_" .. tostring(context.user_id)
    local data = read_storage(COLLECTION_SOCIAL, key, SYSTEM_USER_ID) or { helpers = {}, count = 0 }
    return nk.json_encode({ ok = true, count = #(data.helpers or {}) })
end

local function rpc_consume_hophap(context, payload)
    local key = "hophap_" .. tostring(context.user_id)
    write_storage(COLLECTION_SOCIAL, key, { helpers = {}, count = 0 }, SYSTEM_USER_ID, 0)
    return nk.json_encode({ ok = true })
end

ensure_leaderboards()
nk.register_rpc(rpc_register_account_meta, "rpc_register_account_meta")
nk.register_rpc(rpc_claim_dao_name,        "rpc_claim_dao_name")
nk.register_rpc(rpc_release_dao_name,      "rpc_release_dao_name")
nk.register_rpc(rpc_save_cloud_slots,      "rpc_save_cloud_slots")
nk.register_rpc(rpc_load_cloud_slots,      "rpc_load_cloud_slots")
nk.register_rpc(rpc_get_public_profile,    "rpc_get_public_profile")
nk.register_rpc(rpc_post_world_chat,       "rpc_post_world_chat")
nk.register_rpc(rpc_get_world_chat,        "rpc_get_world_chat")
nk.register_rpc(rpc_post_dm,               "rpc_post_dm")
nk.register_rpc(rpc_get_dm,                "rpc_get_dm")
nk.register_rpc(rpc_assist_hophap,         "rpc_assist_hophap")
nk.register_rpc(rpc_get_my_hophap,         "rpc_get_my_hophap")
nk.register_rpc(rpc_consume_hophap,        "rpc_consume_hophap")
nk.logger_info("[KhiVanChiTu] Nakama Lua v2 loaded: 4 leaderboards + Auth/CloudSave/UniqueDaoName/ChatFilter ready.")
