import base64
import io
import json
import os
import sys
import time
import wave
import winreg
import numpy as np
from google import genai

PROJECT_ROOT = r"C:\Lap trinh game\Save file\KhiVanChiTu"
VOICE_ROOT = os.path.join(PROJECT_ROOT, "Assets", "_Game", "Resources", "AudioDrop", "Voice")
RAW_CACHE = r"C:\Users\Admin\.gemini\antigravity\brain\64c5bb06-8300-427b-b371-ec01ded0bcda\scratch\audio_raw_gemini38"
os.makedirs(RAW_CACHE, exist_ok=True)
os.makedirs(os.path.join(VOICE_ROOT, "Female"), exist_ok=True)
os.makedirs(os.path.join(VOICE_ROOT, "Male"), exist_ok=True)

FEMALE_VOICE_ID = "voice_beiwbu73z2ov"
MALE_VOICE_ID = "voice_v2xik51s3dpv"

def get_gemini_key():
    k = os.environ.get("GEMINI_API_KEY", "").strip()
    if k:
        return k
    with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r"Environment") as reg:
        val, _ = winreg.QueryValueEx(reg, "GEMINI_API_KEY")
        return str(val).strip()

# 34 rich, varied, natural Xianxia lines per gender (68 total studio-clean clips!)
# Format: (suffix, style, female_text, male_text, add_subtle_reverb)
LINES = [
    # 1. Character Select & Enter World
    ("select_preview",
     "confident, poised, charismatic Xianxia sword immortal introduction with clear commanding warmth",
     "Thanh phong dẫn kiếm, ta nguyện bước lên con đường vấn đạo trường sinh!",
     "Kiếm khí tung hoành, thiên địa chứng giám, đạo tâm bất diệt!",
     False),
    ("enter_world",
     "energetic, confident, uplifting martial readiness",
     "Linh khí hội tụ, hôm nay lại là một ngày tu hành viên mãn.",
     "Kiếm đã xuất vỏ, hãy xem yêu ma phương nào dám cản đường!",
     False),

    # 2. All 7 Major Realm Breakthroughs (majestic, confident, awe-inspiring, subtle Xianxia resonance)
    ("realm_trucco",
     "triumphant, resonant, majestic cultivation breakthrough announcement",
     "Trúc Cơ thành đạo! Linh lực trong cơ thể đã hoàn toàn lột xác!",
     "Trúc Cơ đại thành! Từ nay bước chân vào hàng ngũ chân tu!",
     True),
    ("realm_kimdan",
     "powerful, radiant, deeply confident majestic breakthrough",
     "Kim Đan ngưng tụ! Nhất kiếm phá vân, uy chấn bát phương!",
     "Kim Đan đại thành! Đan hỏa rực cháy, vạn pháp quy nguyên!",
     True),
    ("realm_nguyenanh",
     "commanding, transcendent, awe-inspiring supreme cultivator voice",
     "Nguyên Anh xuất khiếu! Thần thức bao trùm thiên địa, kiếm ý vô song!",
     "Nguyên Anh sơ thành! Thế gian này, ai còn là đối thủ của ta!",
     True),
    ("realm_hoathan",
     "deeply majestic, serene yet overwhelmingly powerful immortal authority",
     "Hóa Thần nhập đạo! Một niệm động sơn hà, vạn vật đều khuất phục!",
     "Hóa Thần đại năng! Pháp tướng thiên địa, kiếm phá cửu tiêu!",
     True),
    ("realm_luyenhu",
     "ethereal, commanding, sovereign cosmic cultivation power",
     "Luyện Hư hợp đạo! Hư không cũng phải rúng động dưới mũi kiếm của ta!",
     "Luyện Hư thành công! Xé toạc không gian, bước gần tiên môn!",
     True),
    ("realm_hopthe",
     "overwhelmingly majestic, proud, supreme martial transcendence",
     "Hợp Thể viên mãn! Thân kiếm hợp nhất, đạo vận trường tồn!",
     "Hợp Thể đại thành! Nhân kiếm quy nhất, ngạo nghễ thương khung!",
     True),
    ("realm_daithua",
     "grand, transcendent, sovereign immortal ascension proclamation",
     "Đại Thừa chí tôn! Thiên đạo chứng minh, ta chính là Khí Vận Chi Tử!",
     "Đại Thừa đăng đỉnh! Phá toái hư không, vấn đỉnh trường sinh!",
     True),

    # 3. Tribulation & Breakthrough Fail
    ("tribulation_start",
     "fierce, determined, fearless battle resolve facing heavenly lightning",
     "Thiên lôi giáng thế thì sao? Lấy kiếm tâm này mà phá kiếp!",
     "Lôi kiếp cứ giáng xuống đi! Đạo tâm kiên định, quyết không lùi bước!",
     True),
    ("breakthrough_fail",
     "composed, resilient, determined recovery after setback, never weak",
     "Khí huyết có chút đảo lộn... tạm điều tức, lần sau nhất định thành công!",
     "Chỉ thiếu một chút cơ duyên! Tĩnh tâm củng cố, ta sẽ phá cảnh ngay thôi!",
     False),

    # 4. Four Great Skills (2 distinct variations each = 8 clips per gender -> never repetitive!)
    ("skill_loiphat",
     "sharp, fierce, high-energy heroic martial technique shout",
     "Cửu Tiêu Lôi Phạt — Tru tà!",
     "Cửu Tiêu Lôi Phạt — Trảm yêu!",
     False),
    ("skill_loiphat_2",
     "commanding, intense, electrifying battle callout",
     "Thiên lôi dẫn kiếm, giáng xuống!",
     "Lôi đình vạn quân, phá hủy hết thảy!",
     False),

    ("skill_amduong",
     "poised, crisp, authoritative mystical technique incantation",
     "Âm Dương luân chuyển — Hộ tâm!",
     "Thái Cực Âm Dương — Chuyển hóa!",
     False),
    ("skill_amduong_2",
     "confident, balanced, serene power command",
     "Sinh tử tương sinh, linh khí quy tụ!",
     "Âm Dương điều hòa, vạn pháp bất xâm!",
     False),

    ("skill_vankiem",
     "fierce, commanding, exhilarating signature ultimate technique shout",
     "Vạn Kiếm Quy Tông — Trảm!",
     "Vạn Kiếm Quy Tông — Phá!",
     False),
    ("skill_vankiem_2",
     "proud, razor-sharp, heroic sword master battle cry",
     "Thiên hạ vạn kiếm, nghe lệnh ta xuất kích!",
     "Kiếm vũ đầy trời, không một kẻ thoát thân!",
     False),

    ("skill_anchuong",
     "heavy, thunderous, overwhelmingly commanding martial strike",
     "Phiên Thiên Ấn Chưởng — Trấn áp!",
     "Thiên Nhân Ấn Chưởng — Phá sơn!",
     False),
    ("skill_anchuong_2",
     "bold, fierce, unstoppable palm strike shout",
     "Một chưởng định càn khôn!",
     "Chưởng phong chấn địa, lui xuống cho ta!",
     False),

    # 5. Sword Riding
    ("sword_riding",
     "exhilarated, swift, heroic freedom",
     "Ngự kiếm lăng phong, tiêu dao cửu thiên!",
     "Ngự kiếm xuất hành, nhanh như chớp giật!",
     False),

    # 6. Boss, PvP Luận Đài & Respawn
    ("boss_encounter",
     "alert, fearless, confident martial challenger facing a giant boss",
     "Yêu khí trùng thiên, Thủ Lĩnh đã hiện thân! Đúng lúc thử kiếm!",
     "Thủ Lĩnh xuất hiện rồi sao? Hôm nay ta sẽ lấy yêu đan của ngươi!",
     False),
    ("boss_defeated",
     "proud, victorious, crisp triumphant satisfaction",
     "Thủ Lĩnh đã phục tru! Quá xứng đáng với một trận giao đấu!",
     "Hạ gục gọn gàng! Yêu ma cấp này cũng chỉ đến thế thôi!",
     False),
    ("pvp_start",
     "respectful yet sharp, confident martial duelist opening",
     "Luận kiếm phân cao thấp — mời đạo hữu chỉ giáo!",
     "Khó lắm mới gặp kỳ phùng địch thủ, mời đạo hữu xuất chiêu!",
     False),
    ("pvp_win",
     "gracious, proud, poised victor smile",
     "Đa tạ đạo hữu đã nhường chiêu, trận luận kiếm này thật sảng khoái!",
     "Thắng rồi! Hẹn đạo hữu ngày khác tái chiến luận đạo!",
     False),
    ("player_hurt_respawn",
     "gritty, resolute, determined comeback spirit",
     "Chút thương thế này chẳng đáng là gì, tái chiến thôi!",
     "Không ngờ đối thủ lại mạnh như vậy... nghỉ một nhịp rồi quay lại!",
     False),

    # 7. Gameplay Systems (Alchemy, Sword Merge, Rare Loot)
    ("alchemy_ok",
     "delighted, warm, confident satisfaction on crafting a fine elixir",
     "Đan hương tỏa ngát, khai lò thành công viên mãn!",
     "Hảo đan xuất lò! Viên linh đan này giúp đột phá dễ hơn nhiều!",
     False),
    ("sword_merge_ok",
     "excited, proud, sharp satisfaction on forging a stronger sword",
     "Kiếm linh dung hợp thành công! Kiếm khí sắc bén hơn hẳn!",
     "Thần kiếm thành hình! Uy lực lần này tăng vọt rồi!",
     False),
    ("loot_rare",
     "pleasantly surprised, bright, delighted discovery",
     "Ồ, cơ duyên đến rồi! Món bảo vật này thật hiếm có!",
     "Ha ha, khí vận không tệ! Lại thu thêm một kiện chí bảo!",
     False),

    # 8. Six Varied Idle / Cultivation Monologues (Fisher-Yates Shuffle Bag — zero repeats!)
    ("idle_01",
     "calm, confident, philosophical sword cultivator reflection",
     "Tâm tĩnh như nước, kiếm xuất như rồng — tu đạo cốt ở chữ bền.",
     "Kiếm tại nhân tại, chỉ cần đạo tâm vững vàng, thiên kiếp nào cũng qua.",
     False),
    ("idle_02",
     "warm, observant, relaxed sunlit adventure mood",
     "Gió núi thanh mát thế này, vừa luyện kiếm vừa ngắm mây trời thật khoan khoái.",
     "Linh khí nơi đây ngày càng nồng đậm, tu vi sắp chạm ngưỡng đột phá rồi.",
     False),
    ("idle_03",
     "playful yet confident, charismatic cultivator smile",
     "Đám yêu thú này đông thật đấy, nhưng trước kiếm trận của ta chỉ là đá mài dao thôi.",
     "Bầy yêu thú kéo đến càng đông, phi kiếm của ta chém càng đã tay!",
     False),
    ("idle_04",
     "thoughtful, wise, composed cultivation advice",
     "Luyện đan cần hỏa hầu chuẩn xác, tu tiên cũng vậy — nóng vội dễ sinh tâm ma.",
     "Đừng quên dung hợp phi kiếm và cường hóa trận pháp, thực lực mới tăng đều được.",
     False),
    ("idle_05",
     "ambitious, inspiring, proud gaze toward immortality",
     "Từ Phàm Giới đến Tiên Kiếp, con đường còn dài, nhưng ta nhất định sẽ đứng trên đỉnh cao nhất.",
     "Vạn Yêu Tháp cao trăm tầng, sớm muộn gì ta cũng khắc tên trên đỉnh tháp!",
     False),
    ("idle_06",
     "light, confident, encouraging bond with the player",
     "Có đạo hữu đồng hành tu luyện, con đường trường sinh này chẳng hề cô độc chút nào.",
     "Hôm nay trạng thái rất tốt, chúng ta cùng quét sạch thêm vài ải nữa nhé!",
     False),
]


def decode_wav_to_float(wav_bytes):
    with wave.open(io.BytesIO(wav_bytes), "rb") as wf:
        sr = wf.getframerate()
        ch = wf.getnchannels()
        sw = wf.getsampwidth()
        raw = wf.readframes(wf.getnframes())
    if sw == 2:
        data = np.frombuffer(raw, dtype=np.int16).astype(np.float32) / 32768.0
    elif sw == 4:
        data = np.frombuffer(raw, dtype=np.int32).astype(np.float32) / 2147483648.0
    else:
        raise ValueError(f"Unsupported sample width {sw}")
    if ch > 1:
        data = data.reshape(-1, ch).mean(axis=1)
    return data, sr


def biquad_filter(x, b0, b1, b2, a1, a2):
    # Direct Form II transposed (vectorized chunk-free pure numpy/python fast enough for 24kHz short clips)
    y = np.empty_like(x, dtype=np.float64)
    z1 = 0.0
    z2 = 0.0
    for i in range(len(x)):
        xi = float(x[i])
        yi = b0 * xi + z1
        z1 = b1 * xi - a1 * yi + z2
        z2 = b2 * xi - a2 * yi
        y[i] = yi
    return y.astype(np.float32)


def highpass_85hz(x, sr):
    # 1st-order highpass to strip DC offset & sub-bass rumble cleanly
    rc = 1.0 / (2.0 * np.pi * 85.0)
    dt = 1.0 / sr
    alpha = rc / (rc + dt)
    y = np.empty_like(x, dtype=np.float32)
    y[0] = 0.0
    prev_x = float(x[0])
    prev_y = 0.0
    for i in range(1, len(x)):
        xi = float(x[i])
        yi = alpha * (prev_y + xi - prev_x)
        y[i] = yi
        prev_x = xi
        prev_y = yi
    return y


def add_xianxia_micro_reverb(x, sr, wet=0.075):
    # Clean, airy multi-tap Xianxia mountain resonance ONLY for Major Realm Breakthroughs
    taps = [(0.029, 0.42), (0.053, 0.30), (0.089, 0.20), (0.137, 0.13), (0.193, 0.08)]
    tail_pad = int(sr * 0.24)
    out = np.zeros(len(x) + tail_pad, dtype=np.float32)
    out[:len(x)] += x
    rev = np.zeros_like(out)
    for delay_s, gain in taps:
        d = int(sr * delay_s)
        rev[d:d + len(x)] += x * gain
    # Gentle lowpass on reverb tail so it stays silky, zero metallic hiss
    for _ in range(2):
        rev[1:] = 0.55 * rev[1:] + 0.45 * rev[:-1]
    out += rev * wet
    return out


def studio_process_voice(wav_bytes, add_reverb=False):
    x, sr = decode_wav_to_float(wav_bytes)
    # 1. Remove DC & sub-85Hz rumble
    x = x - np.mean(x)
    x = highpass_85hz(x, sr)

    # 2. Trim leading & trailing silence tightly (<25ms lead so skill callouts feel instant!)
    abs_x = np.abs(x)
    peak = float(np.max(abs_x)) if len(abs_x) else 0.0
    if peak < 1e-4:
        raise ValueError("Generated audio is silent!")
    thresh = max(peak * 0.014, 0.004)
    active = np.where(abs_x > thresh)[0]
    if len(active) > 0:
        start = max(0, int(active[0]) - int(sr * 0.018))
        end = min(len(x), int(active[-1]) + int(sr * 0.065))
        x = x[start:end]

    # 3. Optional airy Xianxia micro-reverb for major realm breakthroughs
    if add_reverb:
        x = add_xianxia_micro_reverb(x, sr, wet=0.075)

    # 4. Gentle smooth fade-in (8ms) & fade-out (25ms) -> zero clicks/pops!
    fi = min(int(sr * 0.008), len(x) // 4)
    fo = min(int(sr * 0.025), len(x) // 4)
    if fi > 1:
        x[:fi] *= np.linspace(0.0, 1.0, fi, dtype=np.float32)
    if fo > 1:
        x[-fo:] *= np.linspace(1.0, 0.0, fo, dtype=np.float32)

    # 5. Loudness consistency normalization (target active RMS ~ -16.5 dBFS + soft peak ceiling -1.0 dBFS)
    active_rms = float(np.sqrt(np.mean(x[np.abs(x) > 0.01] ** 2))) if np.any(np.abs(x) > 0.01) else float(np.sqrt(np.mean(x ** 2)))
    if active_rms > 1e-5:
        target_rms = 0.155  # crisp broadcast presence (~ -16.2 dBFS RMS)
        gain = min(3.2, target_rms / active_rms)
        x = x * gain
    # Smooth soft limiter at -1.0 dBFS (0.891) so peaks never clip harshly
    ceiling = 0.891
    x = np.tanh(x / ceiling) * ceiling

    # 6. Downsample slightly from 24000 -> 22050 cleanly if needed (actually 24000 WAV is native & Unity resamples cleanly to 22050!)
    pcm16 = np.clip(x * 32767.0, -32767, 32767).astype(np.int16)
    buf = io.BytesIO()
    with wave.open(buf, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm16.tobytes())
    return buf.getvalue(), len(pcm16) / float(sr)


def synthesize_one(client, voice_id, style, text, raw_path):
    if os.path.exists(raw_path) and os.path.getsize(raw_path) > 4000:
        with open(raw_path, "rb") as f:
            return f.read(), True

    last_err = None
    for attempt in range(1, 7):
        try:
            interaction = client.interactions.create(
                model="gemini-3.8-flash-tts",
                input=[{
                    "type": "user_input",
                    "content": [{
                        "type": "text",
                        "text": text,
                        "annotations": [{
                            "type": "speech_metadata",
                            "style": style,
                        }],
                    }],
                }],
                response_format={"type": "audio"},
                generation_config={
                    "speech_config": [
                        {"voice": voice_id, "language": "vi-VN"},
                    ]
                },
                timeout=45.0,
            )
            if not interaction.output_audio or not interaction.output_audio.data:
                raise RuntimeError("Empty output_audio from Gemini TTS")
            wav_bytes = base64.b64decode(interaction.output_audio.data)
            with open(raw_path, "wb") as f:
                f.write(wav_bytes)
            return wav_bytes, False
        except Exception as e:
            last_err = e
            msg = str(e)
            if "429" in msg or "RESOURCE_EXHAUSTED" in msg or "quota" in msg.lower():
                wait = min(75.0, 20.0 * attempt)
            else:
                wait = 4.0 * attempt
            print(f"  [retry {attempt}/6] {os.path.basename(raw_path)} err={msg[:220]} -> wait {wait:.1f}s", flush=True)
            time.sleep(wait)
    raise RuntimeError(f"Failed {raw_path}: {last_err}")


def main():
    api_key = get_gemini_key()
    client = genai.Client(api_key=api_key, http_options={"api_version": "v1beta", "timeout": 45000})

    total = len(LINES) * 2
    done = 0
    generated = 0
    cached = 0

    for suffix, style, f_text, m_text, rev in LINES:
        for gender, voice_id, text in [
            ("Female", FEMALE_VOICE_ID, f_text),
            ("Male", MALE_VOICE_ID, m_text),
        ]:
            prefix = "vo_female_" if gender == "Female" else "vo_male_"
            fname = f"{prefix}{suffix}.wav"
            raw_path = os.path.join(RAW_CACHE, fname)
            out_path = os.path.join(VOICE_ROOT, gender, fname)

            if not (os.path.exists(raw_path) and os.path.getsize(raw_path) > 4000):
                print(f"  -> requesting [{done+1:02d}/{total}] {gender}/{fname}...", flush=True)
            wav_bytes, was_cached = synthesize_one(client, voice_id, style, text, raw_path)
            processed, dur = studio_process_voice(wav_bytes, add_reverb=rev)
            with open(out_path, "wb") as f:
                f.write(processed)

            # Remove legacy dirty .ogg with same stem if present (keep Unity Assets clean!)
            old_ogg = os.path.join(VOICE_ROOT, gender, f"{prefix}{suffix}.ogg")
            if os.path.exists(old_ogg):
                os.remove(old_ogg)
            old_ogg_meta = old_ogg + ".meta"
            if os.path.exists(old_ogg_meta):
                os.remove(old_ogg_meta)

            done += 1
            if was_cached:
                cached += 1
            else:
                generated += 1
                time.sleep(2.5)  # stay comfortably under free-tier RPM!
            print(f"[{done:02d}/{total}] {gender}/{fname} ({dur:.2f}s, {len(processed)//1024}KB) {'CACHED' if was_cached else 'NEW'}", flush=True)

    print(f"DONE_VOICES total={done} new={generated} cached={cached}", flush=True)


if __name__ == "__main__":
    main()
