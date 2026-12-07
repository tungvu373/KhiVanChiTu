"""
Batch Gemini 3.8 Flash-Lite TTS Voice Generator for Khi Van Chi Tu.
Reuses cached individual WAVs + cached batch WAVs, batches remaining lines (7-9 per request)
using <long pause> <long pause> boundaries and exact top-(N-1) silence-gap splitting so all
68 studio-clean voice clips (34 Female + 34 Male) fit cleanly inside Free Tier RPD with
ZERO voice-timbre drift (same approved designed Voice IDs: voice_beiwbu73z2ov & voice_v2xik51s3dpv).
"""
import base64
import io
import json
import os
import sys
import time
import urllib.error
import urllib.request
import wave
import numpy as np

# Reuse exact line catalog & studio DSP mastering from generate_voices_gemini38.py
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_voices_gemini38 as base_gen

RAW_CACHE = base_gen.RAW_CACHE
VOICE_ROOT = base_gen.VOICE_ROOT
FEMALE_VOICE_ID = base_gen.FEMALE_VOICE_ID
MALE_VOICE_ID = base_gen.MALE_VOICE_ID
MODEL_LITE = "gemini-3.8-flash-lite-tts"

LINES_BY_KEY = {row[0]: row for row in base_gen.LINES}

# Remaining batches (after cached 01..10: select_preview, enter_world, realm_trucco, realm_kimdan, realm_nguyenanh)
FEMALE_BATCHES = [
    ("batch_f_realms", ["realm_hoathan", "realm_luyenhu", "realm_hopthe", "realm_daithua"]),
    ("batch_f_skills", [
        "tribulation_start", "breakthrough_fail",
        "skill_loiphat", "skill_loiphat_2", "skill_amduong", "skill_amduong_2",
        "skill_vankiem", "skill_vankiem_2",
    ]),
    ("batch_f_combat", [
        "skill_anchuong", "skill_anchuong_2", "sword_riding",
        "boss_encounter", "boss_defeated", "pvp_start", "pvp_win", "player_hurt_respawn",
    ]),
    ("batch_f_life", [
        "alchemy_ok", "sword_merge_ok", "loot_rare",
        "idle_01", "idle_02", "idle_03", "idle_04", "idle_05", "idle_06",
    ]),
]

MALE_BATCHES = [
    ("batch_m_realms", [
        "realm_hoathan", "realm_luyenhu", "realm_hopthe", "realm_daithua",
        "tribulation_start", "breakthrough_fail",
    ]),
    ("batch_m_skills", [
        "skill_loiphat", "skill_loiphat_2", "skill_amduong", "skill_amduong_2",
        "skill_vankiem", "skill_vankiem_2", "skill_anchuong", "skill_anchuong_2",
    ]),
    ("batch_m_combat", [
        "sword_riding", "boss_encounter", "boss_defeated",
        "pvp_start", "pvp_win", "player_hurt_respawn",
        "alchemy_ok", "sword_merge_ok",
    ]),
    ("batch_m_life", [
        "loot_rare",
        "idle_01", "idle_02", "idle_03", "idle_04", "idle_05", "idle_06",
    ]),
]


def call_gemini_tts_batch(api_key, voice_id, items):
    """items: list of (suffix, style, text). Returns raw WAV bytes."""
    url = f"https://generativelanguage.googleapis.com/v1beta/interactions?key={api_key}"
    content = []
    for i, (_k, style, txt) in enumerate(items):
        t = txt + (" <long pause> <long pause>" if i < len(items) - 1 else "")
        content.append({
            "type": "text",
            "text": t,
            "annotations": [{"type": "speech_metadata", "style": style}],
        })
    payload = {
        "model": MODEL_LITE,
        "input": [{"type": "user_input", "content": content}],
        "response_format": {"type": "audio"},
        "generation_config": {
            "speech_config": [{"voice": voice_id, "language": "vi-VN"}]
        },
    }
    body = json.dumps(payload).encode("utf-8")

    last_err = None
    for attempt in range(1, 5):
        req = urllib.request.Request(url, data=body, headers={"Content-Type": "application/json"})
        try:
            with urllib.request.urlopen(req, timeout=90) as resp:
                data = json.loads(resp.read().decode("utf-8"))
            audio_b64 = None
            if isinstance(data.get("output_audio"), dict) and data["output_audio"].get("data"):
                audio_b64 = data["output_audio"]["data"]
            else:
                for st in data.get("outputs", []) + data.get("steps", []):
                    if isinstance(st, dict):
                        if st.get("type") == "audio" and st.get("data"):
                            audio_b64 = st["data"]
                        for c in st.get("content", []):
                            if isinstance(c, dict) and c.get("type") == "audio" and c.get("data"):
                                audio_b64 = c["data"]
            if not audio_b64:
                raise RuntimeError(f"No audio payload in response keys={list(data.keys())}")
            return base64.b64decode(audio_b64)
        except urllib.error.HTTPError as e:
            err_body = e.read().decode("utf-8", "replace")
            last_err = f"HTTP {e.code}: {err_body[:300]}"
            if e.code == 429 and "per day" in err_body.lower():
                raise RuntimeError(last_err)
            wait = 15.0 * attempt if e.code == 429 else 4.0 * attempt
            print(f"  [retry {attempt}/4] {last_err} -> wait {wait:.0f}s", flush=True)
            time.sleep(wait)
        except Exception as e:
            last_err = str(e)
            print(f"  [retry {attempt}/4] {last_err} -> wait {4*attempt}s", flush=True)
            time.sleep(4.0 * attempt)
    raise RuntimeError(f"Batch TTS failed: {last_err}")


def split_batch_wav(wav_bytes, expected_count, keys, texts=None):
    """Split a batch WAV into exact `expected_count` segments using 1D DP combining
    silence-gap length AND expected proportional duration per Vietnamese character count."""
    x, sr = base_gen.decode_wav_to_float(wav_bytes)
    total_dur = len(x) / float(sr)

    win = int(sr * 0.02)  # 20ms frame
    n_frames = len(x) // win
    frames = x[:n_frames * win].reshape(n_frames, win)
    rms = np.sqrt(np.mean(frames ** 2, axis=1))

    # Adaptive silence threshold: low enough to never clip soft Vietnamese consonants
    sil_thresh = 0.011
    is_sil = rms < sil_thresh

    # Bridge tiny <40ms noise blips inside silence
    for i in range(1, n_frames - 1):
        if not is_sil[i] and is_sil[i - 1] and is_sil[i + 1]:
            is_sil[i] = True

    # Find all silence spans strictly in the interior (excluding leading/trailing silence)
    spans = []
    i = 0
    while i < n_frames:
        if is_sil[i]:
            j = i
            while j < n_frames and is_sil[j]:
                j += 1
            t0 = i * 0.02
            t1 = j * 0.02
            dur = t1 - t0
            if t0 > 0.25 and t1 < total_dur - 0.25 and dur >= 0.24:
                spans.append((dur, t0, t1))
            i = j
        else:
            i += 1

    need = expected_count - 1
    if len(spans) < need:
        raise RuntimeError(f"Only found {len(spans)} interior silence gaps, need {need} for {keys}")

    # Compute active start/end of entire batch so leading/trailing silence doesn't skew first/last line
    active_idx = np.where(~is_sil)[0]
    batch_start = float(active_idx[0]) * 0.02 if len(active_idx) else 0.0
    batch_end = float(active_idx[-1] + 1) * 0.02 if len(active_idx) else total_dur

    # Build candidate cut points: index 0 = batch_start, 1..M = interior gaps (in chronological order), M+1 = batch_end
    spans_chrono = sorted(spans, key=lambda s: s[1])
    M = len(spans_chrono)
    # Candidate cut boundaries: (cut_time, prev_end, next_start, gap_dur)
    nodes = [(batch_start, batch_start, batch_start, 0.0)]
    for dur, t0, t1 in spans_chrono:
        nodes.append(((t0 + t1) * 0.5, t0, t1, dur))
    nodes.append((batch_end, batch_end, batch_end, 0.0))

    # Expected relative weight per line based on syllable/char count
    if texts and len(texts) == expected_count:
        weights = [max(8.0, float(len(t.strip()))) for t in texts]
    else:
        weights = [1.0] * expected_count
    w_sum = sum(weights)
    # Approximate total non-inter-line duration (subtract ~1.0s per inter-line boundary)
    est_speech_total = max(1.0, (batch_end - batch_start) - need * 0.95)
    exp_durs = [est_speech_total * (w / w_sum) for w in weights]

    # 1D Dynamic Programming: dp[k][u] = best (lowest) cost for placing k lines ending at node u
    INF = 1e18
    dp = [[INF] * (M + 2) for _ in range(expected_count + 1)]
    parent = [[-1] * (M + 2) for _ in range(expected_count + 1)]
    dp[0][0] = 0.0

    for k in range(1, expected_count + 1):
        exp_d = exp_durs[k - 1]
        u_min = k if k < expected_count else M + 1
        u_max = (M - (expected_count - k)) if k < expected_count else M + 1
        for u in range(u_min, u_max + 1):
            p_min = 0 if k == 1 else (k - 1)
            p_max = 0 if k == 1 else (u - 1)
            gap_dur = nodes[u][3]
            # Reward longer boundary pauses strongly; penalize short intra-sentence pauses (<0.62s)
            gap_cost = 0.0 if k == expected_count else (
                -2.6 * min(gap_dur, 1.5) + (3.2 * (0.62 - gap_dur) if gap_dur < 0.62 else 0.0)
            )
            for p in range(p_min, p_max + 1):
                if dp[k - 1][p] >= INF * 0.5:
                    continue
                seg_start = nodes[p][2]
                seg_end = nodes[u][1]
                seg_dur = seg_end - seg_start
                if seg_dur < 0.75:
                    continue
                ratio = seg_dur / max(0.5, exp_d)
                # Quadratic duration-ratio deviation penalty (symmetric in log-space!)
                log_err = np.log(max(0.15, ratio))
                dur_cost = 5.5 * (log_err * log_err)
                cand = dp[k - 1][p] + dur_cost + gap_cost
                if cand < dp[k][u]:
                    dp[k][u] = cand
                    parent[k][u] = p

    # Backtrack optimal cut nodes
    chosen_nodes = []
    cur = M + 1
    for k in range(expected_count, 0, -1):
        prev = parent[k][cur]
        if prev < 0:
            raise RuntimeError(f"DP split failed for {keys}")
        if prev > 0:
            chosen_nodes.append(prev)
        cur = prev
    chosen_nodes.reverse()

    chosen_gaps = [nodes[idx][3] for idx in chosen_nodes]
    min_chosen = min(chosen_gaps) if chosen_gaps else 0.0
    print(f"  DP split: need={need} chosen_gaps={[round(g,2) for g in chosen_gaps]} min={min_chosen:.2f}s (total={total_dur:.2f}s)", flush=True)

    cut_samples = [0] + [int(nodes[idx][0] * sr) for idx in chosen_nodes] + [len(x)]
    segments = []
    for idx in range(expected_count):
        seg = x[cut_samples[idx]:cut_samples[idx + 1]]
        pcm16 = np.clip(seg * 32767.0, -32767, 32767).astype(np.int16)
        buf = io.BytesIO()
        with wave.open(buf, "wb") as wf:
            wf.setnchannels(1)
            wf.setsampwidth(2)
            wf.setframerate(sr)
            wf.writeframes(pcm16.tobytes())
        segments.append(buf.getvalue())
    return segments


def write_mastered_voice(gender, suffix, raw_seg_bytes):
    row = LINES_BY_KEY[suffix]
    add_reverb = row[4]
    prefix = "vo_female_" if gender == "Female" else "vo_male_"
    fname = f"{prefix}{suffix}.wav"

    # Also store individual raw segment in RAW_CACHE so single-clip script stays in sync
    raw_single = os.path.join(RAW_CACHE, fname)
    with open(raw_single, "wb") as f:
        f.write(raw_seg_bytes)

    processed, dur = base_gen.studio_process_voice(raw_seg_bytes, add_reverb=add_reverb)
    out_path = os.path.join(VOICE_ROOT, gender, fname)
    with open(out_path, "wb") as f:
        f.write(processed)

    return fname, dur, len(processed)


def process_cached_individual_clips():
    """Ensure the first 10 cached single clips are cleanly mastered in Assets."""
    done = 0
    for suffix in ["select_preview", "enter_world", "realm_trucco", "realm_kimdan", "realm_nguyenanh"]:
        for gender in ["Female", "Male"]:
            prefix = "vo_female_" if gender == "Female" else "vo_male_"
            fname = f"{prefix}{suffix}.wav"
            raw_path = os.path.join(RAW_CACHE, fname)
            if os.path.exists(raw_path) and os.path.getsize(raw_path) > 4000:
                with open(raw_path, "rb") as f:
                    raw_bytes = f.read()
                _, dur, sz = write_mastered_voice(gender, suffix, raw_bytes)
                done += 1
                print(f"[CACHE {done:02d}] {gender}/{fname} ({dur:.2f}s, {sz//1024}KB)", flush=True)
    return done


def cleanup_legacy_ogg():
    removed = 0
    for gender in ["Female", "Male"]:
        folder = os.path.join(VOICE_ROOT, gender)
        for fn in os.listdir(folder):
            if fn.endswith(".ogg") or fn.endswith(".ogg.meta"):
                os.remove(os.path.join(folder, fn))
                removed += 1
    print(f"Cleaned legacy dirty .ogg/.meta files: {removed}", flush=True)


def main():
    api_key = base_gen.get_gemini_key()
    total_done = process_cached_individual_clips()

    all_batches = [
        ("Female", FEMALE_VOICE_ID, bname, keys) for bname, keys in FEMALE_BATCHES
    ] + [
        ("Male", MALE_VOICE_ID, bname, keys) for bname, keys in MALE_BATCHES
    ]

    api_calls = 0
    for gender, voice_id, bname, keys in all_batches:
        batch_raw_path = os.path.join(RAW_CACHE, f"{bname}.wav")
        items = []
        for k in keys:
            row = LINES_BY_KEY[k]
            text = row[2] if gender == "Female" else row[3]
            items.append((k, row[1], text))

        if os.path.exists(batch_raw_path) and os.path.getsize(batch_raw_path) > 10000:
            print(f"\n=== {bname} ({gender}, {len(keys)} lines) [BATCH CACHED] ===", flush=True)
            with open(batch_raw_path, "rb") as f:
                wav_bytes = f.read()
        else:
            print(f"\n=== {bname} ({gender}, {len(keys)} lines) [API CALL #{api_calls+1}] ===", flush=True)
            wav_bytes = call_gemini_tts_batch(api_key, voice_id, items)
            with open(batch_raw_path, "wb") as f:
                f.write(wav_bytes)
            api_calls += 1
            time.sleep(2.0)

        segments = split_batch_wav(wav_bytes, len(keys), keys, [it[2] for it in items])
        for k, seg_bytes in zip(keys, segments):
            fname, dur, sz = write_mastered_voice(gender, k, seg_bytes)
            total_done += 1
            txt = LINES_BY_KEY[k][2] if gender == "Female" else LINES_BY_KEY[k][3]
            ratio = dur / max(1, len(txt))
            flag = "  <-- CHECK!" if (dur < 0.9 or dur > 10.5 or ratio < 0.035 or ratio > 0.22) else ""
            print(f"  [{total_done:02d}/68] {gender}/{fname:36s} {dur:4.2f}s ({sz//1024:3d}KB, {len(txt):2d}ch, {ratio:.3f}s/ch){flag}", flush=True)

    cleanup_legacy_ogg()
    print(f"\nDONE_ALL_VOICES total={total_done}/68 new_api_calls={api_calls}", flush=True)


if __name__ == "__main__":
    main()
