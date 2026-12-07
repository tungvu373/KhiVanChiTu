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

        // Phase 9: 3D Appearance synced into Luận Kiếm Đài
        public int hairStyleId;
        public int hairColorId;
        public int faceStyleId;
        public int robeRarity;
        public int robeSet;
        public int highestGearRarity;
        public int crownTier;
        public bool hasRobe;

        public double maxHp = 220.0;
        public double atk = 28.0;
        public float defPct;
        public float critChance = 0.08f;
        public float critMult = 1.6f;
        public float speed = 1.0f;
        public float armorPen;
        public int bestSwordLevel = 1;
        public int swordCount = 1;
        public int[] equippedSwordLevels;

        public int loiPhatLv = 1;
        public int yinYangLv;
        public int swordRainLv;
        public int palmLv;

        public int[] GetResolvedSwordLevels()
        {
            if (equippedSwordLevels != null && equippedSwordLevels.Length > 0)
                return equippedSwordLevels;
            int cnt = Mathf.Clamp(swordCount, 1, 8);
            var arr = new int[cnt];
            int best = Mathf.Clamp(bestSwordLevel, 1, 10);
            for (int i = 0; i < cnt; i++)
                arr[i] = Mathf.Clamp(best - (i / 2), 1, 10);
            return arr;
        }

        public static PvpFighterSnapshot BuildFromLocalPlayer(RemakeSaveData save, GameplayEngine engine)
        {
            if (save == null) return new PvpFighterSnapshot();
            int bestSword = engine != null ? engine.GetHighestEquippedSwordLevel() : 1;
            int maxSlots = CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex);
            var swList = new List<int>();
            if (save.equippedSwordLevels != null)
            {
                for (int i = 0; i < save.equippedSwordLevels.Count && i < maxSlots && swList.Count < 8; i++)
                    swList.Add(Mathf.Clamp(save.equippedSwordLevels[i], 1, 10));
            }
            if (swList.Count == 0) swList.Add(Mathf.Clamp(bestSword, 1, 10));
            swList.Sort((a, b) => b.CompareTo(a));

            RemakeRarity robeRar = RemakeRarity.Pham;
            RemakeEquipSet robeSet = RemakeEquipSet.None;
            RemakeRarity highestRar = RemakeRarity.Pham;
            int crownTier = 0;
            bool hasRobe = false;
            if (save.equippedGear != null)
            {
                for (int i = 0; i < save.equippedGear.Count; i++)
                {
                    var g = save.equippedGear[i];
                    if (g == null) continue;
                    if (g.rarity > highestRar) highestRar = g.rarity;
                    if (g.slot == RemakeEquipSlot.Robe) { hasRobe = true; robeRar = g.rarity; robeSet = g.setId; }
                    else if (g.slot == RemakeEquipSlot.Crown) crownTier = Mathf.Max(crownTier, (int)g.rarity + 1);
                }
            }

            double maxHp = engine != null ? Math.Max(120.0, engine.PlayerMaxHp) : 250.0;
            double swordBaseAtk = engine != null
                ? Math.Max(12.0, engine.GetTotalSwordAttackPower())
                : Math.Max(12.0, CultivationTable.CalculateSwordDamage(bestSword));
            double power = engine != null ? engine.GetPlayerCombatPowerEstimate() : swordBaseAtk * 10.0;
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
                hairStyleId = save.hairStyleId,
                hairColorId = save.hairColorId,
                faceStyleId = save.faceStyleId,
                robeRarity = (int)robeRar,
                robeSet = (int)robeSet,
                highestGearRarity = (int)highestRar,
                crownTier = crownTier,
                hasRobe = hasRobe,
                maxHp = duelHp,
                atk = duelAtk,
                defPct = engine != null ? Mathf.Clamp(engine.GetDamageReduction(), 0f, 0.78f) : 0.05f,
                critChance = engine != null ? Mathf.Clamp(engine.GetCritChance(), 0.05f, 0.95f) : 0.08f,
                critMult = engine != null ? Mathf.Clamp((float)engine.GetCritDamageMultiplier(), 1.25f, 5.0f) : 1.6f,
                speed = engine != null ? Mathf.Clamp(engine.GetSwordSpeedMultiplier(), 0.5f, 5.0f) : 1.0f,
                armorPen = engine != null ? Mathf.Clamp(engine.GetArmorPenetration(), 0f, 0.85f) : 0f,
                bestSwordLevel = Mathf.Clamp(bestSword, 1, 10),
                swordCount = swList.Count,
                equippedSwordLevels = swList.ToArray(),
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
                int rIdxP = Mathf.Clamp(profile.realmIndex, 0, 8);
                int swCnt = Mathf.Clamp(profile.pvpSwordCount > 0 ? profile.pvpSwordCount : 3, 1, 8);
                int swBest = Mathf.Clamp(profile.bestSwordLevel > 0 ? profile.bestSwordLevel : profile.mainSwordLv, 1, 10);
                var snap = new PvpFighterSnapshot
                {
                    userId = profile.userId ?? "",
                    daoName = !string.IsNullOrEmpty(profile.daoName) ? profile.daoName : (fallbackName ?? "Đạo Hữu"),
                    realmText = !string.IsNullOrEmpty(profile.realmText)
                        ? profile.realmText
                        : CultivationTable.GetRealmShortName(rIdxP, Math.Max(1, profile.subStage)),
                    realmIndex = rIdxP,
                    subStage = Mathf.Clamp(profile.subStage, 1, 10),
                    gender = (RemakeCharacterGender)Mathf.Clamp(profile.gender, 0, 1),
                    avatarId = Mathf.Clamp(profile.avatarId, 0, CultivationTable.MaxAvatarId),
                    avatarFrame = Mathf.Clamp(profile.avatarFrame, 0, CultivationTable.MaxAvatarFrameId),
                    combatPower = Math.Max(100.0, profile.combatPower > 0 ? profile.combatPower : fallbackPower),
                    hairStyleId = RemakeCharacterAppearanceController.EnableExperimentalHairAndFace ? Mathf.Clamp(profile.hairStyleId, 0, CharacterAppearanceCatalog.MaxHairStyleId) : 0,
                    hairColorId = RemakeCharacterAppearanceController.EnableExperimentalHairAndFace ? Mathf.Clamp(profile.hairColorId, 0, CharacterAppearanceCatalog.MaxHairColorId) : 0,
                    faceStyleId = RemakeCharacterAppearanceController.EnableExperimentalHairAndFace ? Mathf.Clamp(profile.faceStyleId, 0, CharacterAppearanceCatalog.MaxFaceStyleId) : 0,
                    robeRarity = Mathf.Clamp(profile.gearAuraTier, 0, 4),
                    highestGearRarity = Mathf.Clamp(profile.gearAuraTier, 0, 4),
                    robeSet = RemakeCharacterAppearanceController.EnableExperimentalRobeDye ? Mathf.Clamp(profile.gearSetId, 0, 3) : 0,
                    hasRobe = profile.gearAuraTier > 0,
                    crownTier = RemakeCharacterAppearanceController.EnableExperimentalHairAndFace ? Mathf.Clamp(profile.gearAuraTier, 0, 5) : 0,
                    maxHp = Math.Max(120.0, profile.pvpMaxHp),
                    atk = Math.Max(12.0, profile.pvpAtk),
                    defPct = Mathf.Clamp(profile.pvpDefPct, 0f, 0.78f),
                    critChance = Mathf.Clamp(profile.pvpCritChance, 0.05f, 0.95f),
                    critMult = Mathf.Clamp(profile.pvpCritMult, 1.25f, 5.0f),
                    speed = Mathf.Clamp(profile.pvpSpeed, 0.5f, 5.0f),
                    armorPen = Mathf.Clamp(profile.pvpArmorPen, 0f, 0.85f),
                    bestSwordLevel = swBest,
                    swordCount = swCnt,
                    loiPhatLv = Mathf.Max(0, profile.loiPhatLv),
                    yinYangLv = Mathf.Max(0, profile.yinYangLv),
                    swordRainLv = Mathf.Max(0, profile.swordRainLv),
                    palmLv = Mathf.Max(0, profile.palmLv)
                };
                snap.equippedSwordLevels = snap.GetResolvedSwordLevels();
                return snap;
            }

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

            var fallbackSnap = new PvpFighterSnapshot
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
                hairStyleId = RemakeCharacterAppearanceController.EnableExperimentalHairAndFace ? (seedHash % (CharacterAppearanceCatalog.MaxHairStyleId + 1)) : 0,
                hairColorId = RemakeCharacterAppearanceController.EnableExperimentalHairAndFace ? ((seedHash / 7) % (CharacterAppearanceCatalog.MaxHairColorId + 1)) : 0,
                faceStyleId = RemakeCharacterAppearanceController.EnableExperimentalHairAndFace ? ((seedHash / 13) % (CharacterAppearanceCatalog.MaxFaceStyleId + 1)) : 0,
                robeRarity = Mathf.Clamp(rIdx / 2, 0, 4),
                highestGearRarity = Mathf.Clamp(rIdx / 2, 0, 4),
                robeSet = RemakeCharacterAppearanceController.EnableExperimentalRobeDye ? ((seedHash % 3) + 1) : 0,
                hasRobe = rIdx >= 1,
                crownTier = RemakeCharacterAppearanceController.EnableExperimentalHairAndFace ? Mathf.Clamp(rIdx / 2 + 1, 0, 5) : 0,
                maxHp = derivedHp,
                atk = derivedAtk,
                defPct = Mathf.Clamp(0.06f + rIdx * 0.045f, 0.05f, 0.45f),
                critChance = Mathf.Clamp(0.10f + rIdx * 0.025f, 0.08f, 0.35f),
                critMult = 1.65f + rIdx * 0.06f,
                speed = 1.0f + rIdx * 0.08f + ((seedHash % 15) * 0.01f),
                armorPen = Mathf.Clamp(rIdx * 0.03f, 0f, 0.25f),
                bestSwordLevel = swordLv,
                swordCount = Mathf.Clamp(2 + rIdx, 1, 6),
                loiPhatLv = Mathf.Max(1, 1 + rIdx),
                yinYangLv = rIdx >= 1 ? Mathf.Max(1, rIdx) : 0,
                swordRainLv = rIdx >= 2 ? Mathf.Max(1, rIdx - 1) : 0,
                palmLv = rIdx >= 3 ? Mathf.Max(1, rIdx - 2) : 0
            };
            fallbackSnap.equippedSwordLevels = fallbackSnap.GetResolvedSwordLevels();
            return fallbackSnap;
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

        // Phase 9: Parallel Per-Turn Flying Sword Clash, Gradual Elimination & Surviving Sword Assist!
        public int swordClashPairs;
        public int playerSwordsDestroyed;
        public int opponentSwordsDestroyed;
        public int playerSwordsAliveAfter;
        public int opponentSwordsAliveAfter;
        public int assistSwordCount;
        public double assistSwordDamage;
    }

    public sealed class PvpBattleReport
    {
        public PvpFighterSnapshot player;
        public PvpFighterSnapshot opponent;
        public bool isFriendlyDuel;
        public bool isRealtimeChallenge; // True for live player-vs-player Tỷ Thí -> loser enters 5m Healing Seclusion!
        public bool playerWon;
        public int totalTurns;
        public double totalPlayerDamage;
        public double totalOpponentDamage;
        public int playerCrits;
        public int opponentCrits;
        public int playerInitialSwords;
        public int opponentInitialSwords;
        public int playerSwordsRemaining;
        public int opponentSwordsRemaining;
        public int prestigeEarned;
        public double linhThachEarned;
        public readonly List<PvpTurnAction> turns = new List<PvpTurnAction>();
    }

    /// <summary>
    /// Deterministic stat-driven Turn-Based PvP simulator with Parallel Flying Sword Clash & Elimination.
    /// Every turn, equipped flying swords from both sides duel in mid-air and gradually shatter weaker blades;
    /// surviving free swords then swoop alongside their master to deal real bonus follow-up damage!
    /// </summary>
    public static class PvpTurnBattleSimulator
    {
        public const int MaxTurns = 30;
        public const float MaxMp = 100f;

        private sealed class SwordUnit
        {
            public int level;
            public double durability;
            public double clashAtk;

            public SwordUnit(int lv, double ownerAtk)
            {
                level = Mathf.Clamp(lv, 1, 10);
                // Durability scales so equal-tier swords clash for ~2 turns before shattering, while higher-tier blades overwhelm weaker ones cleanly
                durability = 75.0 + level * 26.0 + Math.Sqrt(Math.Max(1.0, ownerAtk)) * 1.4;
                clashAtk = 42.0 + level * 16.5 + Math.Sqrt(Math.Max(1.0, ownerAtk)) * 0.9;
            }
        }

        private sealed class RuntimeFighter
        {
            public PvpFighterSnapshot snap;
            public double hp;
            public float mp;
            public readonly int[] skillCooldowns = new int[4];
            public readonly List<SwordUnit> aliveSwords = new List<SwordUnit>();

            public RuntimeFighter(PvpFighterSnapshot s)
            {
                snap = s;
                hp = Math.Max(100.0, s.maxHp);
                mp = 60f;
                int[] levels = s.GetResolvedSwordLevels();
                for (int i = 0; i < levels.Length; i++)
                    aliveSwords.Add(new SwordUnit(levels[i], s.atk));
            }
        }

        /// <summary>
        /// Runs canonical (challenger vs defender) deterministic simulation so BOTH real-time PvP clients
        /// compute 100% bit-for-bit identical turn scripts, sword eliminations, crits, and exact opposite winner/loser!
        /// </summary>
        public static PvpBattleReport SimulateCanonical(
            PvpFighterSnapshot challengerSnap,
            PvpFighterSnapshot defenderSnap,
            int sharedSeed,
            bool viewerIsChallenger,
            bool isFriendlyDuel = true,
            double stageBaseLtPerKill = 20.0,
            bool isRealtimeChallenge = true)
        {
            var raw = Simulate(challengerSnap, defenderSnap, sharedSeed, isFriendlyDuel, stageBaseLtPerKill, isRealtimeChallenge);
            if (viewerIsChallenger) return raw;

            var flipped = new PvpBattleReport
            {
                player = raw.opponent,
                opponent = raw.player,
                isFriendlyDuel = raw.isFriendlyDuel,
                isRealtimeChallenge = raw.isRealtimeChallenge,
                playerWon = !raw.playerWon,
                totalTurns = raw.totalTurns,
                totalPlayerDamage = raw.totalOpponentDamage,
                totalOpponentDamage = raw.totalPlayerDamage,
                playerCrits = raw.opponentCrits,
                opponentCrits = raw.playerCrits,
                playerInitialSwords = raw.opponentInitialSwords,
                opponentInitialSwords = raw.playerInitialSwords,
                playerSwordsRemaining = raw.opponentSwordsRemaining,
                opponentSwordsRemaining = raw.playerSwordsRemaining,
                prestigeEarned = 0,
                linhThachEarned = 0
            };
            for (int i = 0; i < raw.turns.Count; i++)
            {
                var t = raw.turns[i];
                flipped.turns.Add(new PvpTurnAction
                {
                    turnNumber = t.turnNumber,
                    attackerIsPlayer = !t.attackerIsPlayer,
                    actionKind = t.actionKind,
                    actionName = t.actionName,
                    damageDealt = t.damageDealt,
                    healAmount = t.healAmount,
                    isCrit = t.isCrit,
                    playerHpAfter = t.opponentHpAfter,
                    opponentHpAfter = t.playerHpAfter,
                    playerMpAfter = t.opponentMpAfter,
                    opponentMpAfter = t.playerMpAfter,
                    swordClashPairs = t.swordClashPairs,
                    playerSwordsDestroyed = t.opponentSwordsDestroyed,
                    opponentSwordsDestroyed = t.playerSwordsDestroyed,
                    playerSwordsAliveAfter = t.opponentSwordsAliveAfter,
                    opponentSwordsAliveAfter = t.playerSwordsAliveAfter,
                    assistSwordCount = t.assistSwordCount,
                    assistSwordDamage = t.assistSwordDamage
                });
            }
            return flipped;
        }

        public static PvpBattleReport Simulate(
            PvpFighterSnapshot playerSnap,
            PvpFighterSnapshot opponentSnap,
            int seed,
            bool isFriendlyDuel,
            double stageBaseLtPerKill = 20.0,
            bool isRealtimeChallenge = false)
        {
            var report = new PvpBattleReport
            {
                player = playerSnap ?? new PvpFighterSnapshot(),
                opponent = opponentSnap ?? new PvpFighterSnapshot(),
                isFriendlyDuel = isFriendlyDuel,
                isRealtimeChallenge = isRealtimeChallenge
            };

            var rng = new System.Random(seed);
            var p = new RuntimeFighter(report.player);
            var o = new RuntimeFighter(report.opponent);
            report.playerInitialSwords = p.aliveSwords.Count;
            report.opponentInitialSwords = o.aliveSwords.Count;

            // Speed decides opening turn (tie favors challenger)
            bool playerTurn = p.snap.speed >= o.snap.speed;

            for (int turn = 1; turn <= MaxTurns; turn++)
            {
                var atkF = playerTurn ? p : o;
                var defF = playerTurn ? o : p;

                // 1. PARALLEL FLYING SWORD CLASH & GRADUAL ELIMINATION
                int clashPairs = 0;
                int pDestroyed = 0;
                int oDestroyed = 0;
                if (p.aliveSwords.Count > 0 && o.aliveSwords.Count > 0)
                {
                    clashPairs = Math.Min(2, Math.Min(p.aliveSwords.Count, o.aliveSwords.Count));
                    for (int c = clashPairs - 1; c >= 0; c--)
                    {
                        // Clash weakest/frontline swords first so top blades survive to the climax!
                        int pIdx = p.aliveSwords.Count - 1 - Math.Min(c, p.aliveSwords.Count - 1);
                        int oIdx = o.aliveSwords.Count - 1 - Math.Min(c, o.aliveSwords.Count - 1);
                        var ps = p.aliveSwords[pIdx];
                        var os = o.aliveSwords[oIdx];

                        double pRoll = 0.90 + rng.NextDouble() * 0.22;
                        double oRoll = 0.90 + rng.NextDouble() * 0.22;
                        os.durability -= ps.clashAtk * pRoll;
                        ps.durability -= os.clashAtk * oRoll;

                        if (ps.durability <= 0.0) { p.aliveSwords.RemoveAt(pIdx); pDestroyed++; }
                        if (os.durability <= 0.0) { o.aliveSwords.RemoveAt(oIdx); oDestroyed++; }
                    }
                }

                // 2. TICK COOLDOWNS & REGENERATE MP
                for (int c = 0; c < 4; c++)
                    if (atkF.skillCooldowns[c] > 0) atkF.skillCooldowns[c]--;
                atkF.mp = Mathf.Min(MaxMp, atkF.mp + 24f);

                PvpActionKind kind = ChooseBestAction(atkF, out string actionName, out double skillMult, out double bonusPen, out double healRatio, out float mpCost, out int cdSlot, out int cdTurns);
                atkF.mp = Mathf.Max(0f, atkF.mp - mpCost);
                if (cdSlot >= 0) atkF.skillCooldowns[cdSlot] = cdTurns;

                double effDefPct = Math.Max(0.0, defF.snap.defPct * (1.0 - Math.Min(0.85, atkF.snap.armorPen + bonusPen)));
                double defFactor = 1.0 - Math.Min(0.75, effDefPct);

                bool isCrit = rng.NextDouble() < Mathf.Clamp(atkF.snap.critChance, 0.05f, 0.95f);
                double critFactor = isCrit ? Math.Max(1.25, atkF.snap.critMult) : 1.0;
                double variance = 0.95 + rng.NextDouble() * 0.10;

                double baseDmg = Math.Max(10.0, atkF.snap.atk) * skillMult * defFactor * critFactor * variance;
                double mainDmg = Math.Max(1.0, Math.Round(baseDmg));

                // 3. SURVIVING FLYING SWORD ASSIST BONUS DAMAGE!
                // When defender has 0 swords left, ALL surviving attacker swords strike together;
                // or if attacker has >2 free unengaged swords beyond the clash pair, surplus blades strike too!
                int freeAssistSwords = defF.aliveSwords.Count == 0
                    ? atkF.aliveSwords.Count
                    : Math.Max(0, atkF.aliveSwords.Count - Math.Max(1, clashPairs));
                double assistDmg = 0.0;
                if (freeAssistSwords > 0)
                {
                    double assistMult = freeAssistSwords * 0.12; // +12% extra damage per surviving sword!
                    assistDmg = Math.Max(1.0, Math.Round(mainDmg * assistMult));
                }

                double totalTurnDmg = mainDmg + assistDmg;
                defF.hp = Math.Max(0.0, defF.hp - totalTurnDmg);

                double healAmt = 0.0;
                if (healRatio > 0.0 && atkF.hp > 0.0)
                {
                    healAmt = Math.Round(atkF.snap.maxHp * healRatio);
                    atkF.hp = Math.Min(atkF.snap.maxHp, atkF.hp + healAmt);
                }

                if (playerTurn)
                {
                    report.totalPlayerDamage += totalTurnDmg;
                    if (isCrit) report.playerCrits++;
                }
                else
                {
                    report.totalOpponentDamage += totalTurnDmg;
                    if (isCrit) report.opponentCrits++;
                }

                report.turns.Add(new PvpTurnAction
                {
                    turnNumber = turn,
                    attackerIsPlayer = playerTurn,
                    actionKind = kind,
                    actionName = actionName,
                    damageDealt = mainDmg,
                    healAmount = healAmt,
                    isCrit = isCrit,
                    playerHpAfter = p.hp,
                    opponentHpAfter = o.hp,
                    playerMpAfter = p.mp,
                    opponentMpAfter = o.mp,
                    swordClashPairs = clashPairs,
                    playerSwordsDestroyed = pDestroyed,
                    opponentSwordsDestroyed = oDestroyed,
                    playerSwordsAliveAfter = p.aliveSwords.Count,
                    opponentSwordsAliveAfter = o.aliveSwords.Count,
                    assistSwordCount = freeAssistSwords,
                    assistSwordDamage = assistDmg
                });
                report.totalTurns = turn;

                if (defF.hp <= 0.0)
                    break;

                playerTurn = !playerTurn;
            }

            report.playerSwordsRemaining = p.aliveSwords.Count;
            report.opponentSwordsRemaining = o.aliveSwords.Count;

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
            if (f.snap.yinYangLv > 0 && f.skillCooldowns[1] == 0 && f.mp >= 30f && (f.hp < f.snap.maxHp * 0.90 || f.skillCooldowns[0] > 0))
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
