using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public enum PvpActionKind
    {
        BasicSwordCombo = 0,
        SkillLoiPhat = 1,
        SkillYinYang = 2,
        SkillSwordRain = 3,
        SkillPalm = 4
    }

    [Serializable]
    public sealed class PvpFighterSnapshot
    {
        public string userId = "";
        public string daoName = "Tu Sĩ";
        public string realmText = "Luyện Khí T1";
        public int realmIndex;
        public int subStage = 1;
        public RemakeCharacterGender gender = RemakeCharacterGender.Female;
        public int avatarId;
        public int avatarFrame;
        public double combatPower = 100.0;

        public double maxHp = 220.0;
        public double atk = 28.0;
        public float defPct;
        public float critChance = 0.08f;
        public float critMult = 1.6f;
        public float speed = 1.0f;
        public float armorPen;
        public int bestSwordLevel = 1;
        public int swordCount = 1;

        public int loiPhatLv = 1;
        public int yinYangLv;
        public int swordRainLv;
        public int palmLv;

        public static PvpFighterSnapshot BuildFromLocalPlayer(RemakeSaveData save, GameplayEngine engine)
        {
            if (save == null) return new PvpFighterSnapshot();
            int bestSword = engine != null ? engine.GetHighestEquippedSwordLevel() : 1;
            int swordCnt = save.equippedSwordLevels != null ? Mathf.Clamp(save.equippedSwordLevels.Count, 1, 8) : 1;
            double maxHp = engine != null ? Math.Max(120.0, engine.PlayerMaxHp) : 250.0;
            double swordBaseAtk = engine != null
                ? Math.Max(12.0, engine.GetTotalSwordAttackPower() * engine.GetSwordDamageMultiplier())
                : Math.Max(12.0, CultivationTable.CalculateSwordDamage(bestSword));
            double power = engine != null ? engine.GetPlayerCombatPowerEstimate() : swordBaseAtk * 10.0;
            // Blend real sword attack with realm Qi floor so high-realm body-focused cultivators fight faithfully to their Combat Power
            double duelAtk = Math.Max(swordBaseAtk, power * 0.095);
            double duelHp = Math.Max(maxHp, power * 1.50);

            return new PvpFighterSnapshot
            {
                userId = RemakeOnlineService.Instance != null ? RemakeOnlineService.Instance.MyUserId : "",
                daoName = string.IsNullOrEmpty(save.daoName) ? "Thanh Vân Tử" : save.daoName,
                realmText = CultivationTable.GetRealmShortName(save.realmIndex, save.subStage),
                realmIndex = save.realmIndex,
                subStage = Mathf.Max(1, save.subStage),
                gender = save.gender,
                avatarId = save.equippedAvatarId,
                avatarFrame = save.equippedAvatarFrame,
                combatPower = Math.Max(100.0, power),
                maxHp = duelHp,
                atk = duelAtk,
                defPct = engine != null ? Mathf.Clamp(engine.GetDamageReduction(), 0f, 0.78f) : 0.05f,
                critChance = engine != null ? Mathf.Clamp(engine.GetCritChance(), 0.05f, 0.95f) : 0.08f,
                critMult = engine != null ? Mathf.Clamp((float)engine.GetCritDamageMultiplier(), 1.25f, 5.0f) : 1.6f,
                speed = engine != null ? Mathf.Clamp(engine.GetSwordSpeedMultiplier(), 0.5f, 5.0f) : 1.0f,
                armorPen = engine != null ? Mathf.Clamp(engine.GetArmorPenetration(), 0f, 0.85f) : 0f,
                bestSwordLevel = Mathf.Clamp(bestSword, 1, 10),
                swordCount = swordCnt,
                loiPhatLv = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillLoiPhat, save.realmIndex, save.subStage) ? Mathf.Max(1, save.loiPhatLevel) : 0,
                yinYangLv = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillYinYang, save.realmIndex, save.subStage) ? Mathf.Max(1, save.yinYangLevel) : 0,
                swordRainLv = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillSwordRain, save.realmIndex, save.subStage) ? Mathf.Max(1, save.swordRainLevel) : 0,
                palmLv = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillPalm, save.realmIndex, save.subStage) ? Mathf.Max(1, save.palmLevel) : 0
            };
        }

        public static PvpFighterSnapshot BuildFromProfileOrFallback(
            RemakeOnlineService.PublicProfileCard profile,
            string fallbackName,
            string fallbackRealmText,
            double fallbackPower,
            int fallbackRealmIdx,
            int fallbackGender = -1,
            int fallbackAvatarId = -1,
            int fallbackFrame = -1)
        {
            int seedHash = Math.Abs((fallbackName ?? "Rival").GetHashCode());
            if (profile != null && profile.pvpMaxHp > 50.0 && profile.pvpAtk > 5.0)
            {
                return new PvpFighterSnapshot
                {
                    userId = profile.userId ?? "",
                    daoName = !string.IsNullOrEmpty(profile.daoName) ? profile.daoName : (fallbackName ?? "Đạo Hữu"),
                    realmText = !string.IsNullOrEmpty(profile.realmText)
                        ? profile.realmText
                        : CultivationTable.GetRealmShortName(profile.realmIndex, Math.Max(1, profile.subStage)),
                    realmIndex = Mathf.Clamp(profile.realmIndex, 0, 8),
                    subStage = Mathf.Clamp(profile.subStage, 1, 10),
                    gender = (RemakeCharacterGender)Mathf.Clamp(profile.gender, 0, 1),
                    avatarId = Mathf.Clamp(profile.avatarId, 0, CultivationTable.MaxAvatarId),
                    avatarFrame = Mathf.Clamp(profile.avatarFrame, 0, CultivationTable.MaxAvatarFrameId),
                    combatPower = Math.Max(100.0, profile.combatPower > 0 ? profile.combatPower : fallbackPower),
                    maxHp = Math.Max(120.0, profile.pvpMaxHp),
                    atk = Math.Max(12.0, profile.pvpAtk),
                    defPct = Mathf.Clamp(profile.pvpDefPct, 0f, 0.78f),
                    critChance = Mathf.Clamp(profile.pvpCritChance, 0.05f, 0.95f),
                    critMult = Mathf.Clamp(profile.pvpCritMult, 1.25f, 5.0f),
                    speed = Mathf.Clamp(profile.pvpSpeed, 0.5f, 5.0f),
                    armorPen = Mathf.Clamp(profile.pvpArmorPen, 0f, 0.85f),
                    bestSwordLevel = Mathf.Clamp(profile.bestSwordLevel > 0 ? profile.bestSwordLevel : profile.mainSwordLv, 1, 10),
                    swordCount = Mathf.Clamp(profile.pvpSwordCount > 0 ? profile.pvpSwordCount : 3, 1, 8),
                    loiPhatLv = Mathf.Max(1, profile.loiPhatLv),
                    yinYangLv = Mathf.Max(0, profile.yinYangLv),
                    swordRainLv = Mathf.Max(0, profile.swordRainLv),
                    palmLv = Mathf.Max(0, profile.palmLv)
                };
            }

            // Synthesize well-balanced stats from power & realm when opponent has no stored PvP snapshot yet (or NPC rival)
            double pwr = Math.Max(120.0, profile != null && profile.combatPower > 0 ? profile.combatPower : fallbackPower);
            int rIdx = profile != null ? Mathf.Clamp(profile.realmIndex, 0, 8) : Mathf.Clamp(fallbackRealmIdx, 0, 8);
            int sub = profile != null ? Mathf.Clamp(profile.subStage, 1, 10) : 5;
            double derivedAtk = Math.Max(14.0, pwr * 0.088);
            double derivedHp = Math.Max(220.0, pwr * 1.48);

            int gen = profile != null ? profile.gender : (fallbackGender >= 0 ? fallbackGender : (seedHash % 2));
            int avId = profile != null ? profile.avatarId : (fallbackAvatarId >= 0 ? fallbackAvatarId : (1 + (seedHash % CultivationTable.MaxAvatarId)));
            int frId = profile != null ? profile.avatarFrame : (fallbackFrame >= 0 ? fallbackFrame : (3 + (seedHash % 12)));
            int swordLv = profile != null && profile.bestSwordLevel > 0
                ? Mathf.Clamp(profile.bestSwordLevel, 1, 10)
                : Mathf.Clamp(2 + rIdx, 1, 10);

            return new PvpFighterSnapshot
            {
                userId = profile != null ? (profile.userId ?? "") : "",
                daoName = profile != null && !string.IsNullOrEmpty(profile.daoName) ? profile.daoName : (fallbackName ?? "Kiếm Khách"),
                realmText = !string.IsNullOrEmpty(fallbackRealmText) ? fallbackRealmText : CultivationTable.GetRealmShortName(rIdx, sub),
                realmIndex = rIdx,
                subStage = sub,
                gender = (RemakeCharacterGender)Mathf.Clamp(gen, 0, 1),
                avatarId = Mathf.Clamp(avId, 0, CultivationTable.MaxAvatarId),
                avatarFrame = Mathf.Clamp(frId, 0, CultivationTable.MaxAvatarFrameId),
                combatPower = pwr,
                maxHp = derivedHp,
                atk = derivedAtk,
                defPct = Mathf.Clamp(0.06f + rIdx * 0.045f, 0.05f, 0.45f),
                critChance = Mathf.Clamp(0.10f + rIdx * 0.025f, 0.08f, 0.35f),
                critMult = 1.65f + rIdx * 0.06f,
                speed = 1.0f + rIdx * 0.08f + ((seedHash % 15) * 0.01f),
                armorPen = Mathf.Clamp(rIdx * 0.03f, 0f, 0.25f),
                bestSwordLevel = swordLv,
                swordCount = Mathf.Clamp(2 + rIdx, 1, 8),
                loiPhatLv = Mathf.Max(1, 1 + rIdx),
                yinYangLv = rIdx >= 1 ? Mathf.Max(1, rIdx) : 0,
                swordRainLv = rIdx >= 2 ? Mathf.Max(1, rIdx - 1) : 0,
                palmLv = rIdx >= 3 ? Mathf.Max(1, rIdx - 2) : 0
            };
        }
    }

    [Serializable]
    public sealed class PvpTurnAction
    {
        public int turnNumber;
        public bool attackerIsPlayer;
        public PvpActionKind actionKind;
        public string actionName;
        public double damageDealt;
        public double healAmount;
        public bool isCrit;
        public double playerHpAfter;
        public double opponentHpAfter;
        public float playerMpAfter;
        public float opponentMpAfter;
    }

    public sealed class PvpBattleReport
    {
        public PvpFighterSnapshot player;
        public PvpFighterSnapshot opponent;
        public bool isFriendlyDuel;
        public bool playerWon;
        public int totalTurns;
        public double totalPlayerDamage;
        public double totalOpponentDamage;
        public int playerCrits;
        public int opponentCrits;
        public int prestigeEarned;
        public double linhThachEarned;
        public readonly List<PvpTurnAction> turns = new List<PvpTurnAction>();
    }

    /// <summary>
    /// Deterministic stat-driven Turn-Based PvP simulator.
    /// Computes turn order from Speed, real HP/ATK/DEF/ArmorPen/Crit/4-Skill cooldowns & MP consumption,
    /// producing a complete turn-by-turn script played back in 3D on 09_World_PvpArena.
    /// </summary>
    public static class PvpTurnBattleSimulator
    {
        public const int MaxTurns = 30;
        public const float MaxMp = 100f;

        private sealed class RuntimeFighter
        {
            public PvpFighterSnapshot snap;
            public double hp;
            public float mp;
            public readonly int[] skillCooldowns = new int[4]; // 0=LoiPhat, 1=YinYang, 2=SwordRain, 3=Palm

            public RuntimeFighter(PvpFighterSnapshot s)
            {
                snap = s;
                hp = Math.Max(100.0, s.maxHp);
                mp = 55f;
            }
        }

        public static PvpBattleReport Simulate(
            PvpFighterSnapshot playerSnap,
            PvpFighterSnapshot opponentSnap,
            int seed,
            bool isFriendlyDuel,
            double stageBaseLtPerKill = 20.0)
        {
            var report = new PvpBattleReport
            {
                player = playerSnap ?? new PvpFighterSnapshot(),
                opponent = opponentSnap ?? new PvpFighterSnapshot(),
                isFriendlyDuel = isFriendlyDuel
            };

            var rng = new System.Random(seed);
            var p = new RuntimeFighter(report.player);
            var o = new RuntimeFighter(report.opponent);

            // Speed decides opening turn (tie favors challenger)
            bool playerTurn = p.snap.speed >= o.snap.speed;

            for (int turn = 1; turn <= MaxTurns; turn++)
            {
                var atkF = playerTurn ? p : o;
                var defF = playerTurn ? o : p;

                // Tick cooldowns & regenerate MP at start of fighter's turn
                for (int c = 0; c < 4; c++)
                    if (atkF.skillCooldowns[c] > 0) atkF.skillCooldowns[c]--;
                atkF.mp = Mathf.Min(MaxMp, atkF.mp + 22f);

                PvpActionKind kind = ChooseBestAction(atkF, out string actionName, out double skillMult, out double bonusPen, out double healRatio, out float mpCost, out int cdSlot, out int cdTurns);
                atkF.mp = Mathf.Max(0f, atkF.mp - mpCost);
                if (cdSlot >= 0) atkF.skillCooldowns[cdSlot] = cdTurns;

                // Effective defense reduced by attacker armor penetration
                double effDefPct = Math.Max(0.0, defF.snap.defPct * (1.0 - Math.Min(0.85, atkF.snap.armorPen + bonusPen)));
                double defFactor = 1.0 - Math.Min(0.75, effDefPct);

                // Flying sword count contributes steady bonus damage on every strike
                double swordSwarmBonus = 1.0 + Math.Max(0, atkF.snap.swordCount - 1) * 0.04;
                bool isCrit = rng.NextDouble() < Mathf.Clamp(atkF.snap.critChance, 0.05f, 0.95f);
                double critFactor = isCrit ? Math.Max(1.25, atkF.snap.critMult) : 1.0;
                double variance = 0.95 + rng.NextDouble() * 0.10;

                double rawDmg = Math.Max(10.0, atkF.snap.atk) * skillMult * swordSwarmBonus * defFactor * critFactor * variance;
                double finalDmg = Math.Max(1.0, Math.Round(rawDmg));

                defF.hp = Math.Max(0.0, defF.hp - finalDmg);
                double healAmt = 0.0;
                if (healRatio > 0.0 && atkF.hp > 0.0)
                {
                    healAmt = Math.Round(atkF.snap.maxHp * healRatio);
                    atkF.hp = Math.Min(atkF.snap.maxHp, atkF.hp + healAmt);
                }

                if (playerTurn)
                {
                    report.totalPlayerDamage += finalDmg;
                    if (isCrit) report.playerCrits++;
                }
                else
                {
                    report.totalOpponentDamage += finalDmg;
                    if (isCrit) report.opponentCrits++;
                }

                report.turns.Add(new PvpTurnAction
                {
                    turnNumber = turn,
                    attackerIsPlayer = playerTurn,
                    actionKind = kind,
                    actionName = actionName,
                    damageDealt = finalDmg,
                    healAmount = healAmt,
                    isCrit = isCrit,
                    playerHpAfter = p.hp,
                    opponentHpAfter = o.hp,
                    playerMpAfter = p.mp,
                    opponentMpAfter = o.mp
                });
                report.totalTurns = turn;

                if (defF.hp <= 0.0)
                    break;

                playerTurn = !playerTurn;
            }

            if (o.hp <= 0.0)
                report.playerWon = true;
            else if (p.hp <= 0.0)
                report.playerWon = false;
            else
                report.playerWon = (p.hp / Math.Max(1.0, p.snap.maxHp)) >= (o.hp / Math.Max(1.0, o.snap.maxHp));

            if (!isFriendlyDuel)
            {
                if (report.playerWon)
                {
                    report.prestigeEarned = 85;
                    report.linhThachEarned = Math.Round(Math.Max(10.0, stageBaseLtPerKill) * 24.0);
                }
                else
                {
                    report.prestigeEarned = 30;
                    report.linhThachEarned = 0.0;
                }
            }

            return report;
        }

        private static PvpActionKind ChooseBestAction(
            RuntimeFighter f,
            out string name,
            out double mult,
            out double bonusPen,
            out double healRatio,
            out float mpCost,
            out int cdSlot,
            out int cdTurns)
        {
            bonusPen = 0.0;
            healRatio = 0.0;
            mpCost = 0f;
            cdSlot = -1;
            cdTurns = 0;

            // Priority: Palm (Finisher) > SwordRain > YinYang (Heal+Strike) > LoiPhat > Basic 3-Hit Sword Combo
            if (f.snap.palmLv > 0 && f.skillCooldowns[3] == 0 && f.mp >= 45f)
            {
                name = "Thiên Địa Ấn Chưởng";
                mult = 2.05 + Math.Min(15, f.snap.palmLv - 1) * 0.06;
                bonusPen = 0.20;
                mpCost = 45f;
                cdSlot = 3;
                cdTurns = 4;
                return PvpActionKind.SkillPalm;
            }
            if (f.snap.swordRainLv > 0 && f.skillCooldowns[2] == 0 && f.mp >= 38f)
            {
                name = "Vạn Kiếm Quy Tông";
                mult = 1.78 + Math.Min(15, f.snap.swordRainLv - 1) * 0.05;
                mpCost = 38f;
                cdSlot = 2;
                cdTurns = 3;
                return PvpActionKind.SkillSwordRain;
            }
            if (f.snap.yinYangLv > 0 && f.skillCooldowns[1] == 0 && f.mp >= 30f && (f.hp < f.snap.maxHp * 0.88 || f.skillCooldowns[0] > 0))
            {
                name = "Âm Dương Kiếm Khí";
                mult = 1.45 + Math.Min(15, f.snap.yinYangLv - 1) * 0.045;
                healRatio = 0.08;
                mpCost = 30f;
                cdSlot = 1;
                cdTurns = 3;
                return PvpActionKind.SkillYinYang;
            }
            if (f.snap.loiPhatLv > 0 && f.skillCooldowns[0] == 0 && f.mp >= 24f)
            {
                name = "Cửu Tiêu Lôi Phạt";
                mult = 1.42 + Math.Min(15, f.snap.loiPhatLv - 1) * 0.04;
                mpCost = 24f;
                cdSlot = 0;
                cdTurns = 2;
                return PvpActionKind.SkillLoiPhat;
            }

            name = "Ngự Kiếm Liên Kích";
            mult = 1.00;
            return PvpActionKind.BasicSwordCombo;
        }
    }
}
