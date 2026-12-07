#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace KhiVanChiTu.Remake.EditorTools
{
    /// <summary>
    /// Generates, synchronizes, and validates ALL data-driven ScriptableObject assets
    /// under Assets/_Game/Data/ and Assets/_Game/Resources/Data/.
    /// Safe to re-run: preserves existing asset GUIDs via LoadAssetAtPath before CreateAsset.
    /// </summary>
    public static class RemakeScriptableObjectMigratorTool
    {
        private const string DataRoot = "Assets/_Game/Data";
        private const string ResourcesDataRoot = "Assets/_Game/Resources/Data";

        [MenuItem("KhiVan/Data/Generate & Sync All ScriptableObject Assets", priority = 10)]
        public static string GenerateAndSyncAllAssets()
        {
            EnsureFolder(DataRoot);
            EnsureFolder($"{DataRoot}/Monsters");
            EnsureFolder($"{DataRoot}/Equipment");
            EnsureFolder($"{DataRoot}/Equipment/Sets");
            EnsureFolder($"{DataRoot}/Swords");
            EnsureFolder($"{DataRoot}/Realms");
            EnsureFolder($"{DataRoot}/Alchemy");
            EnsureFolder($"{DataRoot}/Alchemy/Herbs");
            EnsureFolder($"{DataRoot}/Alchemy/Pills");
            EnsureFolder($"{DataRoot}/Skills");
            EnsureFolder($"{DataRoot}/Formations");
            EnsureFolder($"{DataRoot}/Companions");
            EnsureFolder(ResourcesDataRoot);

            var monsterDb = BuildMonsterDatabase();
            var equipDb = BuildEquipmentDatabase();
            var swordDb = BuildSwordDatabase();
            var cultDb = BuildCultivationDatabase();
            var alchemyDb = BuildAlchemyDatabase();
            var skillDb = BuildSkillDatabase();
            var formDb = BuildFormationDatabase();
            var daoVanDb = BuildDaoVanDatabase();
            var compDb = BuildCompanionDatabase();
            var cosmeticDb = BuildCosmeticDatabase();
            var shopDb = BuildShopDatabase();
            var progDb = BuildProgressionCatalog();
            var stageDb = AssetDatabase.LoadAssetAtPath<ActStageDatabaseSO>("Assets/_Game/Resources/ActStageDatabase.asset");

            var master = LoadOrCreate<RemakeGameDatabaseSO>($"{ResourcesDataRoot}/RemakeGameDatabase.asset");
            master.monsters = monsterDb;
            master.stages = stageDb;
            master.cultivation = cultDb;
            master.swords = swordDb;
            master.equipment = equipDb;
            master.alchemy = alchemyDb;
            master.skills = skillDb;
            master.formations = formDb;
            master.daoVan = daoVanDb;
            master.companions = compDb;
            master.cosmetics = cosmeticDb;
            master.shop = shopDb;
            master.progression = progDb;
            EditorUtility.SetDirty(master);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            RemakeGameDatabaseSO.InvalidateCache();

            string summary =
                $"Generated/Synced RemakeGameDatabaseSO: " +
                $"{monsterDb.campaignMonsters.Count} Campaign Monsters + {monsterDb.secretRealmBosses.Count} Secret Realm Bosses + {monsterDb.eliteAffixes.Count} Elite Affixes, " +
                $"{cultDb.realms.Count} Realms, {swordDb.swordTiers.Count} Swords, {equipDb.sets.Count} Equip Sets, " +
                $"{alchemyDb.herbs.Count} Herbs, {alchemyDb.pills.Count} Pills, {skillDb.skills.Count} Skills, " +
                $"{formDb.formations.Count} Formations, {daoVanDb.nodes.Count} DaoVan Nodes, {compDb.companions.Count} Companions, " +
                $"{cosmeticDb.avatars.Count} Avatars / {cosmeticDb.avatarFrames.Count} Frames / {cosmeticDb.chatEmotes.Count} Emotes, " +
                $"{shopDb.items.Count} Shop Items, {progDb.mainQuests.Count} Quests / {progDb.pioneerMilestones.Count} Milestones / {progDb.legacySeason1Items.Count} Legacy Items.";
            Debug.Log("[SO Migrator] " + summary);
            return summary;
        }

        private static MonsterDatabaseSO BuildMonsterDatabase()
        {
            var db = LoadOrCreate<MonsterDatabaseSO>($"{ResourcesDataRoot}/MonsterDatabase.asset");
            db.campaignMonsters.Clear();

            string[] existingNames =
            {
                "Act1_Wolf", "Act1_Bird", "Act1_Turtle", "Act1_Boss_Guardian",
                "Act2_Scorpion", "Act2_Bear", "Act2_SandTurtle", "Act2_Boss_Overlord",
                "Act3_ThunderSpirit", "Act3_JadeCrane", "Act3_JadeTurtle", "Act3_Boss_Archon"
            };
            MonsterDefinitionSO act1Boss = null, act2Boss = null, act3Boss = null;
            foreach (string n in existingNames)
            {
                var m = AssetDatabase.LoadAssetAtPath<MonsterDefinitionSO>($"{DataRoot}/Monsters/{n}.asset");
                if (m == null) continue;
                db.campaignMonsters.Add(m);
                if (n == "Act1_Boss_Guardian") act1Boss = m;
                else if (n == "Act2_Boss_Overlord") act2Boss = m;
                else if (n == "Act3_Boss_Archon") act3Boss = m;
            }

            // 3 dedicated Secret Realm Boss MonsterDefinitionSO assets (replacing hardcoded strings/multipliers in RemakeArenaController!)
            db.secretRealmBosses.Clear();
            db.secretRealmBosses.Add(CreateSecretRealmBoss(
                "SR_Boss_SwordTomb", "sr_boss_sword_tomb", "Kiếm Hồn Thủ Lĩnh",
                "Thủ Lĩnh Kiếm Mộ Cổ — giữ kiếm hồn thượng cổ, thưởng Phôi Kiếm & Linh Thạch.",
                RemakeSecretRealmKind.SwordTomb, 2.35f, 1.45f, act3Boss ?? act1Boss));
            db.secretRealmBosses.Add(CreateSecretRealmBoss(
                "SR_Boss_HerbGarden", "sr_boss_herb_garden", "Dược Linh Yêu Vương",
                "Thủ Lĩnh Bách Thảo Viên — hộ vệ linh thảo quý hiếm.",
                RemakeSecretRealmKind.HerbGarden, 2.35f, 1.45f, act1Boss));
            db.secretRealmBosses.Add(CreateSecretRealmBoss(
                "SR_Boss_OreCavern", "sr_boss_ore_cavern", "Khoáng Mạch Thạch Vương",
                "Thủ Lĩnh Tinh Thiết Động — hộ giáp kiên cố, thưởng Huyền Thiết Quặng & Bột Tiên.",
                RemakeSecretRealmKind.OreCavern, 2.60f, 1.45f, act2Boss ?? act1Boss));

            db.eliteAffixes = new List<EliteAffixConfig>
            {
                new EliteAffixConfig
                {
                    affix = RemakeEliteAffix.StoneArmor,
                    displayName = "Hộ Giáp Nham Thạch",
                    description = "Giảm 50% sát thương nhận vào; bị khắc chế bởi Xuyên Giáp Ngự Kiếm.",
                    damageMitigation = 0.50f,
                    tintColor = new Color(0.68f, 0.72f, 0.78f)
                },
                new EliteAffixConfig
                {
                    affix = RemakeEliteAffix.Berserk,
                    displayName = "Cuồng Bạo",
                    description = "Dưới 40% HP tăng +45% Tốc Độ & Sát Thương.",
                    berserkHpThreshold = 0.40f,
                    berserkStatMultiplier = 1.45f,
                    tintColor = new Color(1f, 0.35f, 0.28f)
                },
                new EliteAffixConfig
                {
                    affix = RemakeEliteAffix.LifeLeech,
                    displayName = "Hấp Linh",
                    description = "Mỗi đòn trúng hồi 8% Máu tối đa.",
                    lifeLeechMaxHpRatio = 0.08f,
                    tintColor = new Color(0.32f, 0.92f, 0.54f)
                },
                new EliteAffixConfig
                {
                    affix = RemakeEliteAffix.VenomNova,
                    displayName = "Lôi Độc",
                    description = "Khi tử vong phát nổ vòng Lôi Độc bán kính 3.2m.",
                    venomNovaRadius = 3.2f,
                    venomNovaDamageMult = 1.60f,
                    tintColor = new Color(0.76f, 0.40f, 1f)
                }
            };

            EditorUtility.SetDirty(db);
            return db;
        }

        private static MonsterDefinitionSO CreateSecretRealmBoss(
            string assetName,
            string id,
            string displayName,
            string desc,
            RemakeSecretRealmKind kind,
            float hpScale,
            float dmgScale,
            MonsterDefinitionSO template)
        {
            var m = LoadOrCreate<MonsterDefinitionSO>($"{DataRoot}/Monsters/{assetName}.asset");
            m.monsterId = id;
            m.displayName = displayName;
            m.description = desc;
            m.archetype = RemakeMonsterArchetype.BossGuardian;
            m.isBoss = true;
            m.isSecretRealmBoss = true;
            m.secretRealmKind = kind;
            m.secretRealmHpScale = hpScale;
            m.secretRealmDamageScale = dmgScale;
            m.audioFamily = RemakeMonsterAudioFamily.Boss;
            if (template != null)
            {
                m.prefab = template.prefab;
                m.codexPortraitKey = template.codexPortraitKey;
                m.moveSpeed = template.moveSpeed;
                m.attackRange = template.attackRange;
                m.attackInterval = template.attackInterval;
                m.hpBarHeight = template.hpBarHeight;
                m.visualScale = template.visualScale;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static EquipmentDatabaseSO BuildEquipmentDatabase()
        {
            var db = LoadOrCreate<EquipmentDatabaseSO>($"{ResourcesDataRoot}/EquipmentDatabase.asset");
            db.sets.Clear();

            var s1 = LoadOrCreate<EquipmentSetDefinitionSO>($"{DataRoot}/Equipment/Sets/Set_ThanhVan.asset");
            s1.setId = RemakeEquipSet.ThanhVan;
            s1.displayName = "Bộ Thanh Vân (Kiếm Ý)";
            s1.codexIconKey = "Equipment/set_thanh_van";
            s1.summaryDesc = "2 món: +15% ST Kiếm · 4 món: +30% ST Kiếm · 6 món: +60% ST Kiếm";
            s1.swordDamagePct2 = 0.15f; s1.swordDamagePct4 = 0.30f; s1.swordDamagePct6 = 0.60f;
            EditorUtility.SetDirty(s1);
            db.sets.Add(s1);

            var s2 = LoadOrCreate<EquipmentSetDefinitionSO>($"{DataRoot}/Equipment/Sets/Set_HuyenVu.asset");
            s2.setId = RemakeEquipSet.HuyenVu;
            s2.displayName = "Bộ Huyền Vũ (Hộ Thuẫn)";
            s2.codexIconKey = "Equipment/set_huyen_vu";
            s2.summaryDesc = "2 món: +6% Kháng, +12% HP · 4 món: +12% Kháng, +25% HP · 6 món: +20% Kháng, +35% HP";
            s2.damageReductionPct2 = 0.06f; s2.damageReductionPct4 = 0.12f; s2.damageReductionPct6 = 0.20f;
            s2.maxHpPct2 = 0.12f; s2.maxHpPct4 = 0.25f; s2.maxHpPct6 = 0.35f;
            EditorUtility.SetDirty(s2);
            db.sets.Add(s2);

            var s3 = LoadOrCreate<EquipmentSetDefinitionSO>($"{DataRoot}/Equipment/Sets/Set_DanTong.asset");
            s3.setId = RemakeEquipSet.DanTong;
            s3.displayName = "Bộ Đan Tông (Tu Đan)";
            s3.codexIconKey = "Equipment/set_dan_tong";
            s3.summaryDesc = "2 món: +15% Tu Vi · 4 món: +30% Tu Vi, +5% Phẩm Đan · 6 món: +55% Tu Vi";
            s3.tuViPct2 = 0.15f; s3.tuViPct4 = 0.30f; s3.tuViPct6 = 0.55f;
            s3.alchemyQualityBonus4 = 0.05f;
            EditorUtility.SetDirty(s3);
            db.sets.Add(s3);

            db.slots = new List<EquipmentSlotConfig>
            {
                new EquipmentSlotConfig { slot = RemakeEquipSlot.Robe,   displayName = "Đạo Bào",       codexIconKey = "",                       reusedIconKey = "Robe",   isOffensiveSlot = false },
                new EquipmentSlotConfig { slot = RemakeEquipSlot.Crown,  displayName = "Đạo Quán",      codexIconKey = "",                       reusedIconKey = "Crown",  isOffensiveSlot = true },
                new EquipmentSlotConfig { slot = RemakeEquipSlot.Boots,  displayName = "Vân Phong Hài", codexIconKey = "",                       reusedIconKey = "Boots",  isOffensiveSlot = false },
                new EquipmentSlotConfig { slot = RemakeEquipSlot.Amulet, displayName = "Linh Ngọc Bội", codexIconKey = "",                       reusedIconKey = "Amulet", isOffensiveSlot = false },
                new EquipmentSlotConfig { slot = RemakeEquipSlot.Bracer, displayName = "Hộ Uyển",       codexIconKey = "Equipment/equip_bracer", reusedIconKey = "",       isOffensiveSlot = true },
                new EquipmentSlotConfig { slot = RemakeEquipSlot.Ring,   displayName = "Trữ Vật Giới",  codexIconKey = "Equipment/equip_ring",   reusedIconKey = "",       isOffensiveSlot = true }
            };

            db.rarities = new List<EquipmentRarityConfig>
            {
                new EquipmentRarityConfig { rarity = RemakeRarity.Pham,  displayName = "Phàm",  frameCodexKey = "HUD/rarity_1_pham",  substatCount = 1, dismantleFairyDust = 2,  maxReforgeLocks = 1, scoreRarityWeight = 1.0f },
                new EquipmentRarityConfig { rarity = RemakeRarity.Linh,  displayName = "Linh",  frameCodexKey = "HUD/rarity_2_linh",  substatCount = 2, dismantleFairyDust = 5,  maxReforgeLocks = 1, scoreRarityWeight = 2.4f },
                new EquipmentRarityConfig { rarity = RemakeRarity.Huyen, displayName = "Huyền", frameCodexKey = "HUD/rarity_3_huyen", substatCount = 3, dismantleFairyDust = 12, maxReforgeLocks = 1, scoreRarityWeight = 3.8f },
                new EquipmentRarityConfig { rarity = RemakeRarity.Dia,   displayName = "Địa",   frameCodexKey = "HUD/rarity_4_dia",   substatCount = 4, dismantleFairyDust = 25, maxReforgeLocks = 2, scoreRarityWeight = 5.2f },
                new EquipmentRarityConfig { rarity = RemakeRarity.Thien, displayName = "Thiên", frameCodexKey = "HUD/rarity_5_thien", substatCount = 4, dismantleFairyDust = 50, maxReforgeLocks = 2, scoreRarityWeight = 6.6f }
            };

            db.substats = new List<EquipmentSubstatConfig>
            {
                new EquipmentSubstatConfig { statType = RemakeEquipStatType.FlatSwordAtk,   labelTemplate = "+{0} Công Kiếm",       baseRollValue = 10f, scoreWeight = 0.85f, maxCap = 0f },
                new EquipmentSubstatConfig { statType = RemakeEquipStatType.SwordDamagePct, labelTemplate = "+{0}% Sát Thương Kiếm", baseRollValue = 6f,  scoreWeight = 3.8f,  maxCap = 0f },
                new EquipmentSubstatConfig { statType = RemakeEquipStatType.CritChancePct,  labelTemplate = "+{0}% Tỉ Lệ Bạo Kích", baseRollValue = 1.5f,scoreWeight = 7.5f,  maxCap = 15f },
                new EquipmentSubstatConfig { statType = RemakeEquipStatType.MaxHpPct,       labelTemplate = "+{0}% Khí Huyết Tối Đa",baseRollValue = 8f, scoreWeight = 2.2f,  maxCap = 0f },
                new EquipmentSubstatConfig { statType = RemakeEquipStatType.TuViGainPct,    labelTemplate = "+{0}% Tốc Độ Tu Vi",   baseRollValue = 5f,  scoreWeight = 2.6f,  maxCap = 0f },
                new EquipmentSubstatConfig { statType = RemakeEquipStatType.LinhThachPct,   labelTemplate = "+{0}% Linh Thạch Rơi", baseRollValue = 7f,  scoreWeight = 1.5f,  maxCap = 0f }
            };

            db.setAssignmentChance = 0.65f;
            db.maxEnhanceLevel = 200;
            db.enhanceBaseLtCost = 1_200.0;
            db.enhanceLtGrowth = 1.50;
            db.enhanceBaseOreCost = 2;
            db.enhanceOrePerLevel = 2;

            EditorUtility.SetDirty(db);
            return db;
        }

        private static SwordDatabaseSO BuildSwordDatabase()
        {
            var db = LoadOrCreate<SwordDatabaseSO>($"{ResourcesDataRoot}/SwordDatabase.asset");
            db.swordTiers.Clear();

            string[] swordNames =
            {
                "Thanh Mộc Kiếm", "Bạch Thiết Kiếm", "Thanh Phong Kiếm", "Huyền Băng Kiếm", "Tử Lôi Linh Kiếm",
                "Xích Diễm Thần Kiếm", "Thái Hư Ngọc Kiếm", "Cửu Tiêu Kim Kiếm", "Hồng Mông Cổ Kiếm", "Thiên Đạo Thánh Kiếm"
            };
            float[] mergeRates = { 0.95f, 0.85f, 0.75f, 0.65f, 0.55f, 0.45f, 0.35f, 0.25f, 0.15f, 0f };
            double[] mergeCosts = { 600, 2_200, 7_500, 24_000, 75_000, 220_000, 680_000, 2_100_000, 6_500_000, 0 };

            for (int lv = 1; lv <= 10; lv++)
            {
                var sw = LoadOrCreate<SwordTierDefinitionSO>($"{DataRoot}/Swords/Sword_{lv:00}.asset");
                sw.level = lv;
                sw.displayName = swordNames[lv - 1];
                sw.codexIconKey = $"Swords/sword_3d_icon_{lv:00}";
                sw.reusedIconKey = $"Sword{lv:00}";
                sw.baseDamage = Math.Round(16.0 * Math.Pow(2.25, lv - 1));
                sw.flySpeed = 3.8f + lv * 0.42f;
                sw.attackCooldown = Mathf.Clamp(1.18f - (lv - 1) * 0.045f, 0.72f, 1.18f);
                sw.orbitSpeedDegPerSec = 56f + lv * 3.5f;
                sw.mergeBaseSuccessRate = mergeRates[lv - 1];
                sw.mergeLinhThachCost = mergeCosts[lv - 1];
                sw.dismantleLinhThachYield = Math.Round(35.0 * Math.Pow(2.35, lv - 1));
                EditorUtility.SetDirty(sw);
                db.swordTiers.Add(sw);
            }

            db.swordRidingMaxLevel = 50;
            db.swordRidingTiers = new List<SwordRidingTierConfig>();
            for (int i = 0; i < CultivationTable.SwordRidingTierNames.Length; i++)
            {
                db.swordRidingTiers.Add(new SwordRidingTierConfig
                {
                    tierIndex = i,
                    displayName = CultivationTable.SwordRidingTierNames[i],
                    passiveDesc = CultivationTable.SwordRidingTierPassiveDescs[i]
                });
            }
            EditorUtility.SetDirty(db);
            return db;
        }

        private static CultivationDatabaseSO BuildCultivationDatabase()
        {
            var db = LoadOrCreate<CultivationDatabaseSO>($"{ResourcesDataRoot}/CultivationDatabase.asset");
            db.realms.Clear();

            string[] names = { "Luyện Khí", "Trúc Cơ", "Kim Đan", "Nguyên Anh", "Hóa Thần", "Luyện Hư", "Hợp Thể", "Đại Thừa", "Độ Kiếp" };
            string[] fileSuffixes = { "LuyenKhi", "TrucCo", "KimDan", "NguyenAnh", "HoaThan", "LuyenHu", "HopThe", "DaiThua", "DoKiep" };
            float[] hours = { 4f, 20f, 48f, 96f, 144f, 180f, 228f, 480f, 720f };
            double[] tuVi = { 3600000, 42000000, 320000000, 2200000000, 13500000000, 72000000000, 360000000000, 2200000000000, 12000000000000 };
            double[] r0Weights = { 0.004, 0.006, 0.008, 0.062, 0.085, 0.115, 0.155, 0.180, 0.195, 0.190 };
            double[] stdWeights = { 0.045, 0.055, 0.065, 0.075, 0.085, 0.095, 0.115, 0.130, 0.145, 0.190 };
            float[] baseCh = { 0.14f, 0.10f, 0.07f, 0.05f, 0.035f, 0.025f, 0.020f, 0.015f, 0.015f };
            float[] ha = { 0.08f, 0.06f, 0.05f, 0.04f, 0.030f, 0.025f, 0.020f, 0.015f, 0.015f };
            float[] trung = { 0.15f, 0.12f, 0.09f, 0.07f, 0.060f, 0.045f, 0.035f, 0.030f, 0.030f };
            float[] thuong = { 0.24f, 0.18f, 0.14f, 0.11f, 0.090f, 0.070f, 0.055f, 0.045f, 0.045f };
            float[] cuc = { 0.34f, 0.26f, 0.21f, 0.17f, 0.140f, 0.110f, 0.090f, 0.075f, 0.075f };
            float[] peak = { 0.12f, 0.12f, 0.11f, 0.10f, 0.090f, 0.080f, 0.070f, 0.060f, 0.060f };
            float[] capTh = { 0.50f, 0.40f, 0.32f, 0.26f, 0.215f, 0.175f, 0.145f, 0.120f, 0.120f };
            float[] capCuc = { 0.58f, 0.48f, 0.39f, 0.32f, 0.265f, 0.215f, 0.180f, 0.150f, 0.150f };

            for (int r = 0; r < names.Length; r++)
            {
                var def = LoadOrCreate<RealmDefinitionSO>($"{DataRoot}/Realms/Realm_{r:00}_{fileSuffixes[r]}.asset");
                def.realmIndex = r;
                def.displayName = names[r];
                def.expectedHours24x7 = hours[r];
                def.baseTotalTuVi = tuVi[r];
                def.maxSwordSlots = Mathf.Clamp(1 + r, 1, 10);
                def.subStageWeights = (double[])(r == 0 ? r0Weights.Clone() : stdWeights.Clone());
                def.baseBreakthroughChance = baseCh[r];
                def.pillHaBonus = ha[r];
                def.pillTrungBonus = trung[r];
                def.pillThuongBonus = thuong[r];
                def.pillCucBonus = cuc[r];
                def.peakInsightCapBonus = peak[r];
                def.thuongPhamTotalCap = capTh[r];
                def.cucPhamTotalCap = capCuc[r];
                EditorUtility.SetDirty(def);
                db.realms.Add(def);
            }

            db.inventoryRowUnlockCostsLt = (double[])CultivationTable.InventoryRowUnlockCostsLt.Clone();
            db.failPenalty1st = 0.50f;
            db.failPenalty2nd = 0.75f;
            db.failPenalty3rdPlus = 1.00f;
            db.thuongPhamPenaltyMitigation = 0.05f;
            db.cucPhamPenaltyMitigation = 0.10f;
            EditorUtility.SetDirty(db);
            return db;
        }

        private static AlchemyDatabaseSO BuildAlchemyDatabase()
        {
            var db = LoadOrCreate<AlchemyDatabaseSO>($"{ResourcesDataRoot}/AlchemyDatabase.asset");
            db.herbs.Clear();

            var herbSpecs = new (int tier, string file, string name, string codex, string reused)[]
            {
                (1, "Herb_01_LinhChi",     "Linh Chi Thảo",      "",                                "HerbCondensing"),
                (2, "Herb_02_NgungKhi",    "Ngưng Khí Thảo",     "",                                "HerbLingzhi"),
                (3, "Herb_03_BangTuyet",   "Băng Tuyết Liên",    "",                                "HerbSnowLotus"),
                (4, "Herb_04_LongHuyet",   "Long Huyết Thảo",    "Pills/herb_04_long_huyet",        "RouteAlchemy"),
                (5, "Herb_05_PhuongHoang", "Phượng Hoàng Chi",   "Pills/herb_05_phuong_hoang_chi",  "RouteAlchemy"),
                (6, "Herb_06_TienLo",      "Tiên Lộ Thanh Liên", "Pills/herb_06_tien_lo_lien",      "RouteAlchemy")
            };
            foreach (var h in herbSpecs)
            {
                var def = LoadOrCreate<HerbDefinitionSO>($"{DataRoot}/Alchemy/Herbs/{h.file}.asset");
                def.tier = h.tier;
                def.displayName = h.name;
                def.codexIconKey = h.codex;
                def.reusedIconKey = h.reused;
                def.dismantleBaseLt = Math.Round(65.0 * Math.Pow(2.2, h.tier - 1));
                EditorUtility.SetDirty(def);
                db.herbs.Add(def);
            }

            db.pills.Clear();
            var pillSpecs = new (int r, string file, string name, string codex, int herbTier)[]
            {
                (0, "Pill_01_TrucCo",    "Trúc Cơ Đan",      "Pills/pill_01_truc_co",    1),
                (1, "Pill_02_KetKim",    "Kết Kim Đan",      "Pills/pill_02_ket_kim",    1),
                (2, "Pill_03_NguyenAnh", "Ngưng Anh Đan",    "Pills/pill_03_nguyen_anh", 2),
                (3, "Pill_04_HoaThan",   "Hóa Thần Đan",     "Pills/pill_04_hoa_than",   3),
                (4, "Pill_05_LuyenHu",   "Luyện Hư Đan",     "Pills/pill_05_luyen_hu",   4),
                (5, "Pill_06_HopThe",    "Hợp Thể Đan",      "Pills/pill_06_hop_the",    5),
                (6, "Pill_07_DaiThua",   "Đại Thừa Đan",     "Pills/pill_07_dai_thua",   6),
                (7, "Pill_08_DoKiep",    "Độ Kiếp Tiên Đan", "Pills/pill_08_do_kiep",    6)
            };
            foreach (var p in pillSpecs)
            {
                var def = LoadOrCreate<PillDefinitionSO>($"{DataRoot}/Alchemy/Pills/{p.file}.asset");
                def.fromRealmIndex = p.r;
                def.displayName = p.name;
                def.codexIconKey = p.codex;
                def.requiredHerbTier = p.herbTier;
                def.requiredHerbCount = 2 + p.r;
                def.brewLinhThachCost = Math.Round(1_800.0 * Math.Pow(3.1, p.r));
                EditorUtility.SetDirty(def);
                db.pills.Add(def);
            }

            db.alchemistRanks = new List<AlchemistRankConfig>();
            for (int i = 0; i < CultivationTable.AlchemistRankNames.Length; i++)
            {
                db.alchemistRanks.Add(new AlchemistRankConfig
                {
                    rank = i + 1,
                    displayName = CultivationTable.AlchemistRankNames[i],
                    xpRequired = CultivationTable.AlchemistRankXpReq[i],
                    qualityBonus = i * 0.03f
                });
            }

            db.spiritFlames = new List<SpiritFlameConfig>
            {
                new SpiritFlameConfig { tier = 1, displayName = "Phàm Hỏa",       codexIconKey = "Pills/flame_1_mortal",        nextTierXp = 80 },
                new SpiritFlameConfig { tier = 2, displayName = "Thanh Liên Hỏa", codexIconKey = "Pills/flame_2_azure_lotus",   nextTierXp = 220 },
                new SpiritFlameConfig { tier = 3, displayName = "Tử Cực Hỏa",     codexIconKey = "Pills/flame_3_violet_core",   nextTierXp = 550 },
                new SpiritFlameConfig { tier = 4, displayName = "Tiên Thiên Hỏa", codexIconKey = "Pills/flame_4_immortal_gold", nextTierXp = 999999 }
            };

            EditorUtility.SetDirty(db);
            return db;
        }

        private static SkillDatabaseSO BuildSkillDatabase()
        {
            var db = LoadOrCreate<SkillDatabaseSO>($"{ResourcesDataRoot}/SkillDatabase.asset");
            db.skills.Clear();

            var specs = new (int slot, string file, string id, string name, string numTitle, string unlockLbl, RemakeFeatureId feat, string reused, string desc, float cd, float mp, double baseC, double perLv)[]
            {
                (0, "Skill_01_LoiPhat",  "loi_phat",   "Lôi Phạt",          "1. Lôi Phạt",          "Luyện Khí Tầng 4", RemakeFeatureId.SkillLoiPhat,   "SkillThunder", "Giáng thiên lôi trúng mục tiêu, sát thương bùng nổ.",       15f, 20f, 3.2, 0.25),
                (1, "Skill_02_YinYang",  "yin_yang",   "Âm Dương Trận",     "2. Âm Dương Trận",     "Trúc Cơ Sơ Kỳ",    RemakeFeatureId.SkillYinYang,   "SkillYinYang", "Tỏa thái cực quanh thân sát thương toàn bộ quái gần.",     24f, 30f, 2.4, 0.22),
                (2, "Skill_03_VanKiem",  "sword_rain", "Vạn Kiếm Quy Tông", "3. Vạn Kiếm Quy Tông", "Kim Đan Sơ Kỳ",    RemakeFeatureId.SkillSwordRain, "SkillSword",   "Triệu kiếm trận giáng mưa kiếm liên hoàn.",               34f, 45f, 4.2, 0.32),
                (3, "Skill_04_AnChuong", "palm",       "Ấn Chưởng",         "4. Ấn Chưởng",         "Hóa Thần Sơ Kỳ",   RemakeFeatureId.SkillPalm,      "SkillPalm",    "Đại Thủ Ấn giáng sát thương cực hạn + đẩy lùi.",          45f, 60f, 5.6, 0.42)
            };

            foreach (var s in specs)
            {
                var def = LoadOrCreate<SkillDefinitionSO>($"{DataRoot}/Skills/{s.file}.asset");
                def.slotIndex = s.slot;
                def.skillId = s.id;
                def.displayName = s.name;
                def.numberedTitle = s.numTitle;
                def.unlockRequirementLabel = s.unlockLbl;
                def.unlockFeature = s.feat;
                def.codexIconKey = "";
                def.reusedIconKey = s.reused;
                def.description = s.desc;
                def.baseCooldownSec = s.cd;
                def.mpCost = s.mp;
                def.baseDamageCoef = s.baseC;
                def.damageCoefPerLevel = s.perLv;
                def.maxLevel = 50;
                def.awakenLv10Mult = 1.30;
                def.awakenLv20Mult = 1.65;
                def.awakenLv30Mult = 2.20;
                EditorUtility.SetDirty(def);
                db.skills.Add(def);
            }

            db.maxSkillLevel = 50;
            db.scrollCostLv1To5 = 1;
            db.scrollCostLv6To10 = 2;
            db.scrollCostLv11To20 = 3;
            db.scrollCostLv21To30 = 4;
            db.scrollCostLv31Plus = 5;
            EditorUtility.SetDirty(db);
            return db;
        }

        private static FormationDatabaseSO BuildFormationDatabase()
        {
            var db = LoadOrCreate<FormationDatabaseSO>($"{ResourcesDataRoot}/FormationDatabase.asset");
            db.formations.Clear();

            string[] files =
            {
                "Formation_01_Thunder", "Formation_02_Frost", "Formation_03_Bagua",
                "Formation_04_Blood", "Formation_05_SwordRain", "Formation_06_Turtle"
            };
            var src = RemakeCatalogs.DefaultFormations;
            for (int i = 0; i < src.Count; i++)
            {
                var f = src[i];
                var def = LoadOrCreate<FormationDefinitionSO>($"{DataRoot}/Formations/{files[i]}.asset");
                def.index = f.index;
                def.displayName = f.name;
                def.minRealmIndex = f.minRealmIndex;
                def.realmReqText = f.realmReqText;
                def.codexIconKey = f.codexIconKey;
                def.reusedIconKey = f.reusedIconKey;
                def.effectDesc = f.effectDesc;
                def.swordDamagePct = f.swordDamagePct;
                def.critChancePct = f.critChancePct;
                def.tuViPct = f.tuViPct;
                def.maxHpPct = f.maxHpPct;
                def.swordSpeedPct = f.swordSpeedPct;
                def.damageReductionPct = f.damageReductionPct;
                EditorUtility.SetDirty(def);
                db.formations.Add(def);
            }

            EditorUtility.SetDirty(db);
            return db;
        }

        private static DaoVanDatabaseSO BuildDaoVanDatabase()
        {
            var db = LoadOrCreate<DaoVanDatabaseSO>($"{ResourcesDataRoot}/DaoVanDatabase.asset");
            db.nodes = new List<DaoVanNodeSpec>(RemakeCatalogs.DefaultDaoVanNodes.Count);
            foreach (var n in RemakeCatalogs.DefaultDaoVanNodes)
            {
                db.nodes.Add(new DaoVanNodeSpec
                {
                    id = n.id,
                    parentId = n.parentId,
                    branchName = n.branchName,
                    title = n.title,
                    effectDesc = n.effectDesc,
                    codexIconKey = n.codexIconKey,
                    reusedIconKey = n.reusedIconKey,
                    maxLevel = n.maxLevel,
                    costsDaoPoints = n.costsDaoPoints,
                    baseCost = n.baseCost,
                    costGrowth = n.costGrowth,
                    normalizedPos = n.normalizedPos
                });
            }
            EditorUtility.SetDirty(db);
            return db;
        }

        private static CompanionDatabaseSO BuildCompanionDatabase()
        {
            var db = LoadOrCreate<CompanionDatabaseSO>($"{ResourcesDataRoot}/CompanionDatabase.asset");
            db.companions.Clear();

            var c1 = LoadOrCreate<CompanionDefinitionSO>($"{DataRoot}/Companions/Companion_01_AzureCrane.asset");
            c1.companionId = RemakeCompanionId.AzureCrane;
            c1.displayName = "Thanh Loan Tiên Hạc";
            c1.codexIconKey = "Companions/pet_azure_crane";
            c1.description = "+12% Tốc Độ Phi Kiếm & +10% Tốc Độ Tu Vi";
            c1.requiredRealmIndex = 1;
            c1.swordSpeedPct = 0.12f;
            c1.tuViPct = 0.10f;
            EditorUtility.SetDirty(c1);
            db.companions.Add(c1);

            var c2 = LoadOrCreate<CompanionDefinitionSO>($"{DataRoot}/Companions/Companion_02_WhiteFox.asset");
            c2.companionId = RemakeCompanionId.WhiteFox;
            c2.displayName = "Bạch Hồ Linh Thú";
            c2.codexIconKey = "Companions/pet_white_fox";
            c2.description = "Tự thu thập Kỳ Ngộ Linh Cơ & +15% Linh Thạch rơi";
            c2.requiredRealmIndex = 2;
            c2.linhThachPct = 0.15f;
            c2.critChancePct = 0.06f;
            c2.autoCollectKyNgo = true;
            EditorUtility.SetDirty(c2);
            db.companions.Add(c2);

            var c3 = LoadOrCreate<CompanionDefinitionSO>($"{DataRoot}/Companions/Companion_03_JadeTurtle.asset");
            c3.companionId = RemakeCompanionId.JadeTurtle;
            c3.displayName = "Huyền Quy Hộ Đạo";
            c3.codexIconKey = "Companions/pet_jade_turtle";
            c3.description = "+15% Khí Huyết, +8% Giảm Thương & -10% Phạt Độ Kiếp";
            c3.requiredRealmIndex = 3;
            c3.maxHpPct = 0.15f;
            c3.damageReductionPct = 0.08f;
            c3.breakthroughPenaltyReduction = 0.10f;
            EditorUtility.SetDirty(c3);
            db.companions.Add(c3);

            var c4 = LoadOrCreate<CompanionDefinitionSO>($"{DataRoot}/Companions/Companion_04_ThunderSpirit.asset");
            c4.companionId = RemakeCompanionId.ThunderSpirit;
            c4.displayName = "Cửu Tiêu Lôi Linh";
            c4.codexIconKey = "Companions/pet_thunder_spirit";
            c4.description = "+18% Sát Thương Kiếm & +20% Phá Khiên Thủ Lĩnh";
            c4.requiredRealmIndex = 4;
            c4.swordDamagePct = 0.18f;
            c4.bossShieldBreakPct = 0.20f;
            EditorUtility.SetDirty(c4);
            db.companions.Add(c4);

            EditorUtility.SetDirty(db);
            return db;
        }

        private static CosmeticDatabaseSO BuildCosmeticDatabase()
        {
            var db = LoadOrCreate<CosmeticDatabaseSO>($"{ResourcesDataRoot}/CosmeticDatabase.asset");
            db.avatars = new List<AvatarConfig>();
            foreach (var a in CultivationTable.AvatarCatalog)
                db.avatars.Add(new AvatarConfig { id = a.id, name = a.name, codexKey = a.codexKey, subtitle = a.subtitle });

            db.avatarFrames = new List<AvatarFrameConfig>();
            foreach (var f in CultivationTable.AvatarFrameCatalog)
            {
                db.avatarFrames.Add(new AvatarFrameConfig
                {
                    id = f.id,
                    name = f.name,
                    codexKey = f.codexKey,
                    bonusLabel = f.bonusLabel,
                    isVipPvp = f.isVipPvp,
                    prestigeCost = f.prestigeCost,
                    atkPct = f.atkPct,
                    hpPct = f.hpPct,
                    critChance = f.critChance,
                    critDmgPct = f.critDmgPct,
                    drPct = f.drPct,
                    armorPenPct = f.armorPenPct,
                    tuViPct = f.tuViPct,
                    linhThachPct = f.linhThachPct
                });
            }

            db.chatEmotes = new List<ChatEmoteConfig>();
            foreach (var e in CultivationTable.ChatEmoteCatalog)
                db.chatEmotes.Add(new ChatEmoteConfig { id = e.id, code = e.code, label = e.label, codexKey = e.codexKey });

            EditorUtility.SetDirty(db);
            return db;
        }

        private static ShopDatabaseSO BuildShopDatabase()
        {
            var db = LoadOrCreate<ShopDatabaseSO>($"{ResourcesDataRoot}/ShopDatabase.asset");
            db.items = new List<RemakeShopItemSpec>(RemakeShopCatalog.DefaultItems.Count);
            foreach (var it in RemakeShopCatalog.DefaultItems)
            {
                db.items.Add(new RemakeShopItemSpec
                {
                    id = it.id,
                    tab = it.tab,
                    kind = it.kind,
                    title = it.title,
                    description = it.description,
                    quantityPerPurchase = it.quantityPerPurchase,
                    basePrice = it.basePrice,
                    dailyLimit = it.dailyLimit,
                    scalePriceWithRealm = it.scalePriceWithRealm,
                    codexIconKey = it.codexIconKey,
                    reusedIconKey = it.reusedIconKey,
                    badgeText = it.badgeText
                });
            }
            db.baseRefreshCostLt = 50_000.0;
            db.refreshLtGrowth = 2.0;
            db.refreshCostCoDuyen = 30;
            db.maxDailyCoDuyenRefresh = 1;
            db.realmPriceGrowth = 1.8;
            EditorUtility.SetDirty(db);
            return db;
        }

        private static ProgressionCatalogSO BuildProgressionCatalog()
        {
            var db = LoadOrCreate<ProgressionCatalogSO>($"{ResourcesDataRoot}/ProgressionCatalog.asset");
            db.mainQuests = new List<MainQuestSpec>();
            foreach (var q in RemakeCatalogs.DefaultMainQuests)
            {
                db.mainQuests.Add(new MainQuestSpec
                {
                    id = q.id,
                    title = q.title,
                    targetRoute = q.targetRoute,
                    targetCount = q.targetCount,
                    rewardLinhThach = q.rewardLinhThach,
                    rewardDaoPoints = q.rewardDaoPoints,
                    rewardSwordLevel = q.rewardSwordLevel
                });
            }

            db.pioneerMilestones = new List<PioneerMilestoneSpec>();
            foreach (var m in RemakeCatalogs.DefaultPioneerMilestones)
            {
                db.pioneerMilestones.Add(new PioneerMilestoneSpec
                {
                    index = m.index,
                    title = m.title,
                    targetHint = m.targetHint,
                    reqRealmIndex = m.reqRealmIndex,
                    reqLinearStage = m.reqLinearStage,
                    rewardLinhThach = m.rewardLinhThach,
                    rewardDaoPoints = m.rewardDaoPoints,
                    rewardForgeTalismans = m.rewardForgeTalismans,
                    rewardSkillScrolls = m.rewardSkillScrolls,
                    rewardCalmIncense = m.rewardCalmIncense
                });
            }

            db.legacySeason1Items = new List<LegacyEventItemSpec>();
            foreach (var l in RemakeCatalogs.DefaultLegacyEventSeason1Items)
            {
                db.legacySeason1Items.Add(new LegacyEventItemSpec
                {
                    id = l.id,
                    title = l.title,
                    badge = l.badge,
                    effectDesc = l.effectDesc,
                    codexIconKey = l.codexIconKey,
                    reusedIconKey = l.reusedIconKey,
                    costLegacyTokens = l.costLegacyTokens,
                    costSwordMinLevel = l.costSwordMinLevel,
                    costSwordCount = l.costSwordCount,
                    costLinhThach = l.costLinhThach,
                    maxExchanges = l.maxExchanges,
                    rewardKind = l.rewardKind,
                    rewardAmount = l.rewardAmount
                });
            }
            EditorUtility.SetDirty(db);
            return db;
        }

        private static T LoadOrCreate<T>(string assetPath) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (existing != null) return existing;
            var created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, assetPath);
            return created;
        }

        private static void EnsureFolder(string unityPath)
        {
            if (AssetDatabase.IsValidFolder(unityPath)) return;
            string parent = Path.GetDirectoryName(unityPath)?.Replace("\\", "/");
            string name = Path.GetFileName(unityPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
