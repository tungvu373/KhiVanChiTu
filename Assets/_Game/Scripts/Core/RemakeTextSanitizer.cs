using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Client-side mirror of Backend Account Validation, Meaningful Unique DaoName Rules (3-16 chars),
    /// Random Xianxia Name Generator, and Two-Layer Vietnamese Profanity & Anti-Spam Filter.
    /// </summary>
    public static class RemakeTextSanitizer
    {
        public const int MinDaoNameLength = 3;
        public const int MaxDaoNameLength = 16;
        public const float ChatRateLimitSeconds = 2.5f;

        private static readonly HashSet<string> ExactBadWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "dm", "dmm", "dkm", "dcm", "dcmm", "vcl", "vl", "vkl", "clgt", "cc", "loz", "l0n",
            "c4c", "cak", "dit", "djt", "d3o", "cave", "occho",
            "fuck", "fck", "shit", "bitch", "asshole", "dick", "pussy", "cunt", "bastard"
        };

        // Vietnamese vulgar words whose ASCII-folded forms collide with normal words ("các", "lớn", "đi", "đủ", "đeo", "buổi")
        private static readonly string[] AccentedVnBadWords =
        {
            "cặc", "lồn", "đĩ", "đụ", "đéo", "buồi", "địt", "lìn"
        };

        private static readonly string[] CompactBadPhrases =
        {
            "ditme", "djtme", "duma", "dume", "concho", "occho", "vailon", "vaicac", "caiconcac",
            "conmemay", "chchet", "motherfucker", "fuckyou"
        };

        private static readonly string[] ReservedSystemPrefixes =
        {
            "admin", "administrator", "gm", "gamemaster", "moderator", "hethong", "thiendao", "system", "support", "dev"
        };

        private static readonly string[] MalePrefixes =
        {
            "Thanh Vân", "Huyền Thiên", "Lăng Tiêu", "Thái Hư", "Kiếm Trần", "Vân Tiêu", "Mặc Vũ", "Thiên Hành", "Bạch Ngọc", "Cửu Tiêu"
        };

        private static readonly string[] MaleSuffixes =
        {
            "Kiếm Tử", "Đạo Nhân", "Chân Quân", "Kiếm Khách", "Tán Nhân", "Thiên Tôn", "Công Tử", "Linh Tử"
        };

        private static readonly string[] FemalePrefixes =
        {
            "Thanh Liên", "Lăng Tuyết", "Nguyệt Hoa", "Bích Dao", "Vân Thường", "Thiên Hương", "Bạch Lộ", "Tử Hà", "Ngọc Hành", "Lưu Ly"
        };

        private static readonly string[] FemaleSuffixes =
        {
            "Tiên Tử", "Thánh Nữ", "Chân Tiên", "Linh Cơ", "Đạo Cô", "Kiếm Cơ", "Thần Nữ", "Cung Chủ"
        };

        private static int _randomCursor;

        private static readonly HashSet<string> WeakPasswords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "123456", "1234567", "12345678", "123456789", "1234567890", "000000", "111111", "666666", "888888",
            "abcdef", "abc123", "qwerty", "qwerty123", "password", "password1", "pass123", "admin123", "khivanchitu"
        };

        private static readonly Regex EmailPattern = new Regex(@"^[a-z0-9._%+\-]+@[a-z0-9.\-]+\.[a-z]{2,24}$", RegexOptions.Compiled);
        private static readonly Regex RichTextTagRegex = new Regex(@"</?[a-zA-Z][^<>]{0,64}>", RegexOptions.Compiled);

        public static string StripInvisibleAndControls(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if ((c >= '\u200B' && c <= '\u200F') || (c >= '\u202A' && c <= '\u202E') || c == '\u2060' || c == '\uFEFF')
                    continue;
                if (c < ' ' && !char.IsWhiteSpace(c)) continue;
                sb.Append(c);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        public static string StripRichTextTags(string raw)
        {
            string clean = StripInvisibleAndControls(raw);
            if (string.IsNullOrEmpty(clean) || (clean.IndexOf('<') < 0 && clean.IndexOf('>') < 0)) return clean;
            string prev;
            int guard = 0;
            do
            {
                prev = clean;
                clean = RichTextTagRegex.Replace(clean, string.Empty);
            } while (clean != prev && ++guard < 4);
            return clean.Replace("<", "").Replace(">", "");
        }

        public static string CollapseWhitespace(string raw)
        {
            string stripped = StripInvisibleAndControls(raw);
            if (string.IsNullOrWhiteSpace(stripped)) return string.Empty;
            var sb = new StringBuilder(stripped.Length);
            bool prevSpace = false;
            string trimmed = stripped.Trim();
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                if (char.IsWhiteSpace(c))
                {
                    if (!prevSpace)
                    {
                        sb.Append(' ');
                        prevSpace = true;
                    }
                }
                else
                {
                    sb.Append(c);
                    prevSpace = false;
                }
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        public static string FoldVietnameseToAsciiLower(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            string formD = input.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(formD.Length);
            for (int i = 0; i < formD.Length; i++)
            {
                char c = formD[i];
                UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(c);
                if (cat == UnicodeCategory.NonSpacingMark) continue;
                if (c == 'đ' || c == 'Đ') sb.Append('d');
                else sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        public static string NormalizeCanonicalNameKey(string daoName)
        {
            string ascii = FoldVietnameseToAsciiLower(CollapseWhitespace(daoName));
            return ascii.Replace(" ", "");
        }

        public static string BuildSafeAccountProfileId(string rawUsername)
        {
            string norm = CollapseWhitespace(rawUsername).ToLowerInvariant();
            if (string.IsNullOrEmpty(norm)) return "acc_user";
            var sb = new StringBuilder("acc_", 40);
            for (int i = 0; i < norm.Length && sb.Length < 38; i++)
            {
                char c = norm[i];
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_')
                    sb.Append(c);
                else if (c == '.')
                    sb.Append("__");
                else
                    sb.Append('_');
            }
            string id = sb.ToString();
            if (id.Length > 40) id = id.Substring(0, 40);
            return id;
        }

        public static bool ValidateUsername(string rawUser, out string normalized, out string error, bool allowLegacyDot = false)
        {
            normalized = CollapseWhitespace(rawUser).ToLowerInvariant();
            if (string.IsNullOrEmpty(normalized))
            {
                error = "Vui lòng nhập tên tài khoản.";
                return false;
            }
            if (normalized.Length < 4 || normalized.Length > 20)
            {
                error = "Tên tài khoản phải dài từ 4 đến 20 ký tự.";
                return false;
            }
            for (int i = 0; i < normalized.Length; i++)
            {
                char c = normalized[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || (allowLegacyDot && c == '.');
                if (!ok)
                {
                    error = "Tên tài khoản chỉ dùng chữ thường không dấu (a-z), số (0-9) và dấu gạch dưới (_).";
                    return false;
                }
            }
            if (!allowLegacyDot)
            {
                string compact = normalized.Replace("_", "");
                for (int i = 0; i < ReservedSystemPrefixes.Length; i++)
                {
                    if (compact == ReservedSystemPrefixes[i] || compact.StartsWith(ReservedSystemPrefixes[i], StringComparison.Ordinal))
                    {
                        error = "Tên tài khoản này thuộc danh xưng hệ thống, vui lòng chọn tên khác.";
                        return false;
                    }
                }
                if (ContainsProfanity(normalized))
                {
                    error = "Tên tài khoản chứa từ ngữ không phù hợp thuần phong mỹ tục.";
                    return false;
                }
            }
            error = null;
            return true;
        }

        public static bool ValidateEmail(string rawEmail, out string normalized, out string error)
        {
            normalized = CollapseWhitespace(rawEmail).ToLowerInvariant();
            if (string.IsNullOrEmpty(normalized))
            {
                error = "Vui lòng nhập Email để khôi phục khi quên mật khẩu.";
                return false;
            }
            if (normalized.Length > 120 || !EmailPattern.IsMatch(normalized) || normalized.EndsWith("@kvct.local", StringComparison.Ordinal))
            {
                error = "Địa chỉ Email không hợp lệ (ví dụ: tenban@gmail.com).";
                return false;
            }
            error = null;
            return true;
        }

        public static bool ValidatePassword(string rawPass, out string error, string username = null, string email = null, bool checkWeak = false)
        {
            if (string.IsNullOrEmpty(rawPass))
            {
                error = "Vui lòng nhập mật khẩu.";
                return false;
            }
            if (rawPass.Length < 6 || rawPass.Length > 64)
            {
                error = "Mật khẩu phải dài từ 6 đến 64 ký tự.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(rawPass))
            {
                error = "Mật khẩu không được chỉ gồm khoảng trắng.";
                return false;
            }
            for (int i = 0; i < rawPass.Length; i++)
            {
                if (rawPass[i] < ' ' || rawPass[i] == 127)
                {
                    error = "Mật khẩu không được chứa ký tự điều khiển hoặc xuống dòng.";
                    return false;
                }
            }
            if (checkWeak)
            {
                bool allSame = true;
                for (int i = 1; i < rawPass.Length; i++)
                    if (rawPass[i] != rawPass[0]) { allSame = false; break; }
                string emailLocal = !string.IsNullOrEmpty(email) && email.Contains("@") ? email.Split('@')[0] : "";
                if (allSame || WeakPasswords.Contains(rawPass) ||
                    (!string.IsNullOrEmpty(username) && string.Equals(rawPass, username, StringComparison.OrdinalIgnoreCase)) ||
                    (emailLocal.Length >= 4 && string.Equals(rawPass, emailLocal, StringComparison.OrdinalIgnoreCase)))
                {
                    error = "Mật khẩu quá đơn giản (không trùng tên tài khoản hoặc dãy số/chữ dễ đoán).";
                    return false;
                }
            }
            error = null;
            return true;
        }

        public static string ComputeAccountCustomAuthId(string normalizedUsername, string password)
        {
            string payload = $"kvct-auth-v1:{normalizedUsername.Trim().ToLowerInvariant()}:{password}";
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(payload));
                var sb = new StringBuilder("kvacc-", 70);
                for (int i = 0; i < 24; i++) // 48 hex chars + 6 prefix = 54 chars (fits Nakama 6..128 custom_id rule!)
                    sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static bool ValidateDaoName(string rawName, out string cleanName, out string error)
        {
            cleanName = CollapseWhitespace(rawName);
            if (cleanName.Length < MinDaoNameLength)
            {
                error = $"Đạo hiệu cần tối thiểu {MinDaoNameLength} ký tự.";
                return false;
            }
            if (cleanName.Length > MaxDaoNameLength)
            {
                error = $"Đạo hiệu tối đa {MaxDaoNameLength} ký tự.";
                return false;
            }

            int letterCount = 0;
            bool allDigits = true;
            for (int i = 0; i < cleanName.Length; i++)
            {
                char c = cleanName[i];
                if (c == ' ') continue;
                if (IsAsciiOrVietnameseLetter(c))
                {
                    letterCount++;
                    allDigits = false;
                }
                else if (c >= '0' && c <= '9')
                {
                    // allowed in combination with letters
                }
                else
                {
                    error = "Đạo hiệu chỉ hỗ trợ chữ Tiếng Việt, chữ cái không dấu và số.";
                    return false;
                }
            }

            if (allDigits || letterCount < 2)
            {
                error = "Đạo hiệu phải có ít nhất 2 chữ cái hợp nghĩa (không được chỉ gồm số).";
                return false;
            }

            string asciiNoSpace = NormalizeCanonicalNameKey(cleanName);
            if (HasRepeatedRun(asciiNoSpace, 4))
            {
                error = "Đạo hiệu chứa chuỗi ký tự lặp vô nghĩa (ví dụ 'aaaa').";
                return false;
            }

            for (int i = 0; i < ReservedSystemPrefixes.Length; i++)
            {
                string r = ReservedSystemPrefixes[i];
                if (asciiNoSpace == r || asciiNoSpace.StartsWith(r, StringComparison.Ordinal))
                {
                    error = "Đạo hiệu trùng danh xưng quản trị/hệ thống, vui lòng chọn tên khác.";
                    return false;
                }
            }

            if (ContainsProfanity(cleanName))
            {
                error = "Đạo hiệu chứa từ ngữ không phù hợp thuần phong mỹ tục.";
                return false;
            }

            error = null;
            return true;
        }

        private static readonly HashSet<string> AccentedVnBadWordSet = new HashSet<string>(AccentedVnBadWords, StringComparer.Ordinal);

        private static bool IsAsciiOrVietnameseLetter(char c)
        {
            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) return true;
            if (!char.IsLetter(c)) return false;
            string folded = FoldVietnameseToAsciiLower(c.ToString());
            return folded.Length == 1 && folded[0] >= 'a' && folded[0] <= 'z';
        }

        public static bool ContainsProfanity(string text)
        {
            string clean = StripInvisibleAndControls(text);
            if (string.IsNullOrWhiteSpace(clean)) return false;
            string lowerNorm = clean.Normalize(NormalizationForm.FormC).ToLowerInvariant();
            // Match accented Vietnamese profanity on whole word tokens so normal words ("đụng", "đục", "đĩa", "lồng") are never blocked!
            string[] vnTokens = Regex.Split(lowerNorm, @"[^\p{L}\p{Nd}]+");
            for (int i = 0; i < vnTokens.Length; i++)
            {
                if (vnTokens[i].Length > 0 && AccentedVnBadWordSet.Contains(vnTokens[i]))
                    return true;
            }
            string ascii = FoldVietnameseToAsciiLower(clean)
                .Replace('0', 'o')
                .Replace('1', 'i')
                .Replace('3', 'e')
                .Replace('4', 'a');

            var tokenSb = new StringBuilder(ascii.Length);
            for (int i = 0; i < ascii.Length; i++)
            {
                char c = ascii[i];
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                    tokenSb.Append(c);
                else
                    tokenSb.Append(' ');
            }
            string normTokens = CollapseWhitespace(tokenSb.ToString());
            string[] parts = normTokens.Split(' ');
            for (int i = 0; i < parts.Length; i++)
            {
                if (ExactBadWords.Contains(parts[i]))
                    return true;
            }

            // Also check tokens with digits stripped (catches "dm123", "vcl99", "fuck2025")
            string rawFold = FoldVietnameseToAsciiLower(text);
            string[] rawAlphaParts = Regex.Split(rawFold, @"[^a-z]+");
            for (int i = 0; i < rawAlphaParts.Length; i++)
            {
                if (rawAlphaParts[i].Length > 0 && ExactBadWords.Contains(rawAlphaParts[i]))
                    return true;
            }

            string padded = " " + normTokens + " ";
            if (padded.Contains(" d m ") || padded.Contains(" v l ") || padded.Contains(" v c l ") || padded.Contains(" d k m "))
                return true;

            string compact = normTokens.Replace(" ", "");
            for (int i = 0; i < CompactBadPhrases.Length; i++)
            {
                if (compact.Contains(CompactBadPhrases[i]))
                    return true;
            }
            return false;
        }

        public static bool SanitizeChatMessage(string raw, out string cleaned, out bool hardBlocked, out string reason)
        {
            cleaned = string.Empty;
            hardBlocked = false;
            reason = null;

            string collapsed = CollapseWhitespace(raw);
            if (string.IsNullOrEmpty(collapsed))
            {
                hardBlocked = true;
                reason = "Vui lòng nhập nội dung tin nhắn.";
                return false;
            }
            if (collapsed.Length > 180)
                collapsed = collapsed.Substring(0, 180);

            string ascii = FoldVietnameseToAsciiLower(collapsed);
            if (HasRepeatedRun(ascii.Replace(" ", ""), 7))
            {
                hardBlocked = true;
                reason = "Tin nhắn chứa quá nhiều ký tự lặp liên tiếp!";
                return false;
            }

            string[] tokens = collapsed.Split(' ');
            int maskedCount = 0;
            for (int i = 0; i < tokens.Length; i++)
            {
                if (ContainsProfanity(tokens[i]))
                {
                    tokens[i] = "***";
                    maskedCount++;
                }
            }

            string joined = string.Join(" ", tokens);
            if (ContainsProfanity(joined))
            {
                joined = Regex.Replace(joined, @"(?i)\b[dđ]\s*[\.\-_]*\s*m\b", "***");
                joined = Regex.Replace(joined, @"(?i)\bv\s*[\.\-_]*\s*c?\s*l\b", "***");
                if (ContainsProfanity(joined) || tokens.Length <= 2)
                {
                    cleaned = "***";
                    hardBlocked = true;
                    reason = "Tin nhắn chứa ngôn từ chưa lịch sự, đã bị Thiên Đạo chặn!";
                    return false;
                }
            }

            if (tokens.Length > 0 && (maskedCount == tokens.Length || (tokens.Length <= 3 && maskedCount >= 2)))
            {
                cleaned = "***";
                hardBlocked = true;
                reason = "Tin nhắn chứa ngôn từ chưa lịch sự, đã bị Thiên Đạo chặn!";
                return false;
            }

            cleaned = joined;
            return true;
        }

        public static string GenerateRandomDaoName(RemakeCharacterGender gender)
        {
            _randomCursor++;
            int seed = Environment.TickCount ^ (_randomCursor * 7919);
            var rng = new Random(seed);
            string[] pList = gender == RemakeCharacterGender.Male ? MalePrefixes : FemalePrefixes;
            string[] sList = gender == RemakeCharacterGender.Male ? MaleSuffixes : FemaleSuffixes;
            string candidate = CollapseWhitespace($"{pList[rng.Next(pList.Length)].Trim()} {sList[rng.Next(sList.Length)].Trim()}");
            if (candidate.Length > MaxDaoNameLength)
            {
                int num = rng.Next(10, 99);
                candidate = CollapseWhitespace($"{pList[rng.Next(pList.Length)].Trim()} {num}");
            }
            return candidate;
        }

        private static bool HasRepeatedRun(string s, int runLen)
        {
            if (string.IsNullOrEmpty(s) || s.Length < runLen) return false;
            int count = 1;
            for (int i = 1; i < s.Length; i++)
            {
                if (s[i] == s[i - 1])
                {
                    count++;
                    if (count >= runLen) return true;
                }
                else count = 1;
            }
            return false;
        }
    }
}
