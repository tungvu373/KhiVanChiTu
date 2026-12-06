using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace KhiVanChiTu.Remake.Tests
{
    public sealed class RemakeScriptableObjectArchitectureTests
    {
        private const string TestProfile = "so_arch_tests";

        [SetUp]
        public void SetUp()
        {
            RemakeGameDatabaseSO.InvalidateCache();
            SaveService.SetProfileOverride(TestProfile);
            SaveService.DeleteAllLocalSlotsForCurrentProfile();
        }

        [TearDown]
        public void TearDown()
        {
            SaveService.DeleteAllLocalSlotsForCurrentProfile();
            SaveService.SetProfileOverride(null);
            RemakeGameDatabaseSO.InvalidateCache();
        }

        [Test]
        public void SO_01_MasterGameDatabase_LoadsAll13DomainDatabasesAndAllEntityAssets()
        {
            var db = RemakeGameDatabaseSO.Active;
            Assert.IsNotNull(db, "RemakeGameDatabase.asset must exist at Resources/Data/RemakeGameDatabase.");
            Assert.IsNotNull(db.monsters);
            Assert.IsNotNull(db.stages);
            Assert.IsNotNull(db.cultivation);
            Assert.IsNotNull(db.swords);
            Assert.IsNotNull(db.equipment);
            Assert.IsNotNull(db.alchemy);
            Assert.IsNotNull(db.skills);
            Assert.IsNotNull(db.formations);
            Assert.IsNotNull(db.daoVan);
            Assert.IsNotNull(db.companions);
            Assert.IsNotNull(db.cosmetics);
            Assert.IsNotNull(db.shop);
            Assert.IsNotNull(db.progression);

            Assert.AreEqual(12, db.monsters.campaignMonsters.Count, "Expected 12 Campaign MonsterDefinitionSO assets.");
            Assert.AreEqual(3, db.monsters.secretRealmBosses.Count, "Expected 3 Secret Realm Boss MonsterDefinitionSO assets.");
            Assert.AreEqual(4, db.monsters.eliteAffixes.Count, "Expected 4 EliteAffixConfig entries.");
            foreach (var m in db.monsters.GetAllMonsters())
            {
                Assert.IsNotNull(m);
                Assert.IsFalse(string.IsNullOrWhiteSpace(m.monsterId));
                Assert.IsFalse(string.IsNullOrWhiteSpace(m.displayName));
                Assert.IsNotNull(m.prefab, $"Monster SO '{m.monsterId}' must reference a valid prefab.");
            }

            Assert.AreEqual(120, db.stages.Stages.Count);
            Assert.AreEqual(9, db.cultivation.realms.Count);
            Assert.AreEqual(10, db.swords.swordTiers.Count);
            Assert.AreEqual(5, db.swords.swordRidingTiers.Count);
            Assert.AreEqual(3, db.equipment.sets.Count);
            Assert.AreEqual(6, db.equipment.slots.Count);
            Assert.AreEqual(5, db.equipment.rarities.Count);
            Assert.AreEqual(6, db.equipment.substats.Count);
            Assert.AreEqual(6, db.alchemy.herbs.Count);
            Assert.AreEqual(8, db.alchemy.pills.Count);
            Assert.AreEqual(8, db.alchemy.alchemistRanks.Count);
            Assert.AreEqual(4, db.alchemy.spiritFlames.Count);
            Assert.AreEqual(4, db.skills.skills.Count);
            Assert.AreEqual(6, db.formations.formations.Count);
            Assert.AreEqual(17, db.daoVan.nodes.Count);
            Assert.AreEqual(4, db.companions.companions.Count);
            Assert.AreEqual(13, db.cosmetics.avatars.Count);
            Assert.AreEqual(15, db.cosmetics.avatarFrames.Count);
            Assert.AreEqual(16, db.cosmetics.chatEmotes.Count);
            Assert.AreEqual(13, db.shop.items.Count);
            Assert.AreEqual(12, db.progression.mainQuests.Count);
            Assert.AreEqual(8, db.progression.pioneerMilestones.Count);
            Assert.AreEqual(4, db.progression.legacySeason1Items.Count);

            // Verify every Herb & Pill SO resolves to real visual art
            foreach (var h in db.alchemy.herbs)
            {
                bool hasArt = CodexArtLoader.LoadCodexTexture(h.codexIconKey) != null ||
                              CodexArtLoader.LoadReusedSprite(h.reusedIconKey) != null;
                Assert.IsTrue(hasArt, $"HerbDefinitionSO '{h.displayName}' must resolve valid icon art.");
            }
            foreach (var p in db.alchemy.pills)
            {
                Assert.IsNotNull(CodexArtLoader.LoadCodexTexture(p.codexIconKey), $"PillDefinitionSO '{p.displayName}' must resolve valid CodexDrop icon.");
            }
        }

        [Test]
        public void SO_02_MutatingEntityAssetsInMemory_ReactsImmediatelyAcrossGameplayAndTables()
        {
            var db = RemakeGameDatabaseSO.Active;
            Assert.IsNotNull(db);

            var sw1 = db.swords.GetSwordTier(1);
            var r0 = db.cultivation.GetRealm(0);
            var h1 = db.alchemy.GetHerb(1);
            var sk0 = db.skills.GetSkill(0);
            var tvSet = db.equipment.GetSet(RemakeEquipSet.ThanhVan);
            var compThunder = db.companions.GetCompanion(RemakeCompanionId.ThunderSpirit);
            var stoneAffix = db.monsters.GetEliteAffix(RemakeEliteAffix.StoneArmor);
            var f0 = db.formations.GetFormation(0);

            double origSwDmg = sw1.baseDamage;
            double origR0TuVi = r0.baseTotalTuVi;
            string origHerbName = h1.displayName;
            float origSkCd = sk0.baseCooldownSec;
            float origTv2 = tvSet.swordDamagePct2;
            float origCompDmg = compThunder.swordDamagePct;
            float origMit = stoneAffix.damageMitigation;
            float origFormDmg = f0.swordDamagePct;
            int origShopRefresh = db.shop.refreshCostCoDuyen;

            var go = new GameObject("TestSoReactivityEngine");
            try
            {
                var eng = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.equippedGear.Clear();
                save.equippedGear.Add(new RemakeEquipmentItem { uid = "so1", slot = RemakeEquipSlot.Robe, setId = RemakeEquipSet.ThanhVan, rarity = RemakeRarity.Dia, tier = 3 });
                save.equippedGear.Add(new RemakeEquipmentItem { uid = "so2", slot = RemakeEquipSlot.Crown, setId = RemakeEquipSet.ThanhVan, rarity = RemakeRarity.Dia, tier = 3 });
                save.activeCompanionId = (int)RemakeCompanionId.ThunderSpirit;
                eng.InvalidateStatCache();
                float baseSwordMult = eng.GetSwordDamageMultiplier();

                // 1. Mutate SwordTierDefinitionSO
                sw1.baseDamage = 777.0;
                Assert.AreEqual(777.0, CultivationTable.CalculateSwordDamage(1));

                // 2. Mutate RealmDefinitionSO
                r0.baseTotalTuVi = 9_999_999.0;
                Assert.AreEqual(9_999_999.0, CultivationTable.GetRealmTotalTuVi(0));

                // 3. Mutate HerbDefinitionSO
                h1.displayName = "Tiên Thảo Kiểm Thử";
                Assert.AreEqual("Tiên Thảo Kiểm Thử", ActStageDatabaseSO.GetHerbName(1));

                // 4. Mutate SkillDefinitionSO
                sk0.baseCooldownSec = 9.5f;
                Assert.AreEqual(9.5f, eng.GetSkillCooldownTotal(0), 0.001f);

                // 5. Mutate EquipmentSetDefinitionSO & CompanionDefinitionSO -> live GameplayEngine stat cache reacts!
                tvSet.swordDamagePct2 = 1.50f;
                compThunder.swordDamagePct = 0.80f;
                eng.InvalidateStatCache();
                Assert.Greater(eng.GetSwordDamageMultiplier(), baseSwordMult * 1.5f);

                // 6. Mutate EliteAffixConfig in MonsterDatabaseSO -> HordeManager mitigation reacts!
                stoneAffix.damageMitigation = 0.80f;
                Assert.AreEqual(200.0, RemakeHordeManager.ApplyEliteAffixMitigation(1000.0, RemakeEliteAffix.StoneArmor, 0f));

                // 7. Mutate FormationDefinitionSO -> RemakeCatalogs.Formations reacts!
                f0.swordDamagePct = 99f;
                Assert.AreEqual(99f, RemakeCatalogs.Formations[0].swordDamagePct, 0.001f);

                // 8. Mutate ShopDatabaseSO -> RemakeShopCatalog reacts!
                db.shop.refreshCostCoDuyen = 77;
                Assert.AreEqual(77, RemakeShopCatalog.RefreshCostCoDuyen);
            }
            finally
            {
                sw1.baseDamage = origSwDmg;
                r0.baseTotalTuVi = origR0TuVi;
                h1.displayName = origHerbName;
                sk0.baseCooldownSec = origSkCd;
                tvSet.swordDamagePct2 = origTv2;
                compThunder.swordDamagePct = origCompDmg;
                stoneAffix.damageMitigation = origMit;
                f0.swordDamagePct = origFormDmg;
                db.shop.refreshCostCoDuyen = origShopRefresh;
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SO_03_ZeroDuplicateIdsAcrossAllDatabases()
        {
            var db = RemakeGameDatabaseSO.Active;
            Assert.IsNotNull(db);

            var monsterIds = new HashSet<string>();
            foreach (var m in db.monsters.GetAllMonsters())
                Assert.IsTrue(monsterIds.Add(m.monsterId), $"Duplicate MonsterDefinitionSO id '{m.monsterId}'");

            var daoIds = new HashSet<string>();
            foreach (var n in db.daoVan.nodes)
                Assert.IsTrue(daoIds.Add(n.id), $"Duplicate DaoVan node id '{n.id}'");

            var shopIds = new HashSet<string>();
            foreach (var it in db.shop.items)
                Assert.IsTrue(shopIds.Add(it.id), $"Duplicate Shop item id '{it.id}'");

            var questIds = new HashSet<string>();
            foreach (var q in db.progression.mainQuests)
                Assert.IsTrue(questIds.Add(q.id), $"Duplicate MainQuest id '{q.id}'");

            var skillIds = new HashSet<string>();
            foreach (var s in db.skills.skills)
                Assert.IsTrue(skillIds.Add(s.skillId), $"Duplicate SkillDefinitionSO id '{s.skillId}'");
        }
    }
}
