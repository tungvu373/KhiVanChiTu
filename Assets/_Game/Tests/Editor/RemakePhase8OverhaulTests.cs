using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake.Tests
{
    public sealed class RemakePhase8OverhaulTests
    {
        private const string TestProfile = "qa_phase8_overhaul";

        [SetUp]
        public void SetUp()
        {
            SaveService.SetProfileOverride(TestProfile);
            SaveService.ResetCurrentSave();
            SaveService.Current.daoName = "Lăng Tiêu Đạo Tôn";
            SaveService.Current.hasCreatedCharacter = true;
            SaveService.Current.tutorialCompleted = true;
            SaveService.Current.completedFeatureTutorialsMask = 0x7FFFFFFF;
            SaveService.Save();
        }

        [TearDown]
        public void TearDown()
        {
            SaveService.ResetCurrentSave();
            SaveService.SetProfileOverride(null);
        }

        [Test]
        public void P8_AvatarAndFrameCatalog_All12Avatars_12Frames_16Emotes_LoadCleanlyAndPersist()
        {
            for (int a = 1; a <= 12; a++)
            {
                string key = CultivationTable.GetAvatarCodexKey(a, RemakeCharacterGender.Male);
                Texture2D tex = CodexArtLoader.LoadCodexTexture(key);
                Assert.IsNotNull(tex, $"Missing generated avatar texture: {key}");
            }

            for (int f = 3; f <= 14; f++)
            {
                string key = CultivationTable.GetAvatarFrameCodexKey(f);
                Texture2D tex = CodexArtLoader.LoadCodexTexture(key);
                Assert.IsNotNull(tex, $"Missing generated frame texture: {key}");
            }

            Assert.AreEqual(16, CultivationTable.ChatEmoteCatalog.Length);
            for (int e = 0; e < CultivationTable.ChatEmoteCatalog.Length; e++)
            {
                Texture2D tex = CodexArtLoader.LoadCodexTexture(CultivationTable.ChatEmoteCatalog[e].codexKey);
                Assert.IsNotNull(tex, $"Missing generated emote texture: {CultivationTable.ChatEmoteCatalog[e].codexKey}");
            }

            var go = new GameObject("TestP8Engine");
            try
            {
                var eng = go.AddComponent<GameplayEngine>();
                Assert.IsTrue(eng.TryEquipAvatar(7));
                Assert.AreEqual(7, SaveService.Current.equippedAvatarId);

                Assert.IsTrue(eng.TryEquipAvatarFrame(10));
                Assert.AreEqual(10, SaveService.Current.equippedAvatarFrame);

                // VIP PvP frame (id=2) stays locked until bought with Prestige
                SaveService.Current.unlockedFramesMask = CultivationTable.FreeAvatarFramesMask;
                Assert.IsFalse(eng.TryEquipAvatarFrame(2), "VIP frame 2 must remain locked before Prestige purchase.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void P8_PvpTurnBasedSimulator_DeterministicStatsCombat_ProducesValidTurnsAndWinner()
        {
            var strong = new PvpFighterSnapshot
            {
                daoName = "Thanh Vân Kiếm Tôn",
                realmText = "Hóa Thần T5",
                realmIndex = 4,
                gender = RemakeCharacterGender.Male,
                avatarId = 1,
                avatarFrame = 3,
                maxHp = 18000,
                atk = 2200,
                defPct = 0.28f,
                critChance = 0.35f,
                critMult = 1.9f,
                speed = 1.8f,
                armorPen = 0.15f,
                bestSwordLevel = 7,
                swordCount = 5,
                loiPhatLv = 5,
                yinYangLv = 4,
                swordRainLv = 3,
                palmLv = 2
            };

            var weak = new PvpFighterSnapshot
            {
                daoName = "Tán Tu Đối Thủ",
                realmText = "Nguyên Anh T5",
                realmIndex = 3,
                gender = RemakeCharacterGender.Female,
                avatarId = 2,
                avatarFrame = 4,
                maxHp = 8500,
                atk = 950,
                defPct = 0.12f,
                critChance = 0.12f,
                critMult = 1.55f,
                speed = 1.2f,
                armorPen = 0.05f,
                bestSwordLevel = 4,
                swordCount = 3,
                loiPhatLv = 2,
                yinYangLv = 1
            };

            var report = PvpTurnBattleSimulator.Simulate(strong, weak, seed: 4242, isFriendlyDuel: false, stageBaseLtPerKill: 100);
            Assert.IsTrue(report.playerWon, "Stronger cultivator must win stat-driven turn-based combat.");
            Assert.Greater(report.totalTurns, 0);
            Assert.LessOrEqual(report.totalTurns, PvpTurnBattleSimulator.MaxTurns);
            Assert.IsTrue(report.turns[0].attackerIsPlayer, "Higher Speed fighter must strike first on Turn 1.");
            Assert.IsTrue(report.turns.Any(t => t.actionKind != PvpActionKind.BasicSwordCombo), "Combat simulator must cast unlocked active skills.");
            Assert.AreEqual(85, report.prestigeEarned);
            Assert.Greater(report.linhThachEarned, 0);

            var friendly = PvpTurnBattleSimulator.Simulate(strong, weak, seed: 4242, isFriendlyDuel: true, stageBaseLtPerKill: 100);
            Assert.AreEqual(0, friendly.prestigeEarned, "Friendly spar with friend must not award ranked Prestige.");
            Assert.AreEqual(0, friendly.linhThachEarned);
        }

        [Test]
        public void P8_PvpArenaScene_ExistsInBuildSettingsAndContainsDualRigsZeroMonsters()
        {
            const string path = "Assets/_Game/Scenes/09_World_PvpArena.unity";
            Assert.IsTrue(System.IO.File.Exists(path), "09_World_PvpArena.unity must exist on disk.");
            Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.path == path && s.enabled),
                "09_World_PvpArena.unity must be enabled in EditorBuildSettings.");

            string prevPath = SceneManager.GetActiveScene().path;
            Scene loaded = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = loaded.GetRootGameObjects();
                bool hasDuelCtrl = roots.Any(r => r.GetComponentInChildren<PvpDuelArenaController>(true) != null);
                bool hasHorde = roots.Any(r => r.GetComponentInChildren<RemakeHordeManager>(true) != null);
                bool hasMonsterArena = roots.Any(r => r.GetComponentInChildren<RemakeArenaController>(true) != null);
                Assert.IsTrue(hasDuelCtrl, "PvP scene must contain PvpDuelArenaController.");
                Assert.IsFalse(hasHorde, "PvP scene must have ZERO Horde monsters.");
                Assert.IsFalse(hasMonsterArena, "PvP scene must have ZERO campaign monster arena spawners.");
            }
            finally
            {
                EditorSceneManager.CloseScene(loaded, true);
                if (!string.IsNullOrEmpty(prevPath) && SceneManager.GetActiveScene().path != prevPath)
                    EditorSceneManager.OpenScene(prevPath, OpenSceneMode.Single);
            }
        }

        [Test]
        public void P8_SmartBadges_FullAudit_NewEquipment_SecretRealm_Pvp_DaoVan_FriendsDm_AndTotals()
        {
            var go = new GameObject("TestP8BadgeEngine");
            var onlineGo = new GameObject("TestP8Online");
            try
            {
                var eng = go.AddComponent<GameplayEngine>();
                var online = onlineGo.AddComponent<RemakeOnlineService>();
                var save = SaveService.Current;
                long today = GameplayEngine.GetAuthoritativeDayKey();

                // Baseline: Nguyen Anh T5 unlocks Equipment, DaoVan, SecretRealm, PvpArena, SwordRiding
                save.realmIndex = 3;
                save.subStage = 5;
                save.linhThach = 0;
                save.daoPoints = 0;
                save.skillScrollCount = 0;
                save.legacyTokens = 0;
                save.companionEggCount = 0;
                save.unlockedCompanionsMask = 0;
                save.swordRidingUnlocked = true;
                save.activeMainFormation = 0;
                save.activeSubFormation = 0;
                save.equippedSwordLevels.Clear();
                save.equippedSwordLevels.Add(5);
                save.swordInventoryLevels.Clear();
                save.equippedGear.Clear();
                save.equipmentBag.Clear();
                save.seenEquipmentUids.Clear();
                save.demonTowerHighestFloor = 0;
                save.lastTowerSalaryDayUtc = today;
                save.lastSecretRealmResetDayUtc = today;
                save.secretRealmDailyRemaining = 0;
                save.lastPvpResetDayUtc = today;
                save.pvpDailyRemaining = 0;
                save.claimedPioneerMilestonesMask = 0x7FFFFFFF;
                save.codexClaimedMask = 0x7FFFFFFF;

                var zero = InGameHudController.ComputeSmartBadges(save, eng, online);
                Assert.IsFalse(zero.Equipment);
                Assert.IsFalse(zero.SecretRealmTickets);
                Assert.IsFalse(zero.PvpTickets);
                Assert.IsFalse(zero.DaoVan);
                Assert.IsFalse(zero.Friends);
                Assert.AreEqual(0, zero.PowerCount);
                Assert.AreEqual(0, zero.WorldCount);

                // 1. NEW EQUIPMENT red dot (even if weaker than equipped) -> clears after MarkAllEquipmentSeen()
                save.equippedGear.Add(new RemakeEquipmentItem { uid = "eq-strong", slot = RemakeEquipSlot.Robe, rarity = RemakeRarity.Thien, tier = 6 });
                save.equipmentBag.Add(new RemakeEquipmentItem { uid = "eq-new-weak", slot = RemakeEquipSlot.Robe, rarity = RemakeRarity.Pham, tier = 1 });
                var newEq = InGameHudController.ComputeSmartBadges(save, eng, online);
                Assert.IsTrue(newEq.Equipment, "Newly dropped unseen equipment must turn Equipment red dot ON.");
                Assert.AreEqual(1, newEq.PowerCount);

                eng.MarkAllEquipmentSeen();
                var seenEq = InGameHudController.ComputeSmartBadges(save, eng, online);
                Assert.IsFalse(seenEq.Equipment, "Viewing Equipment drawer must clear red dot when no stronger gear remains.");

                // 2. SECRET REALM remaining tickets -> ON when > 0, OFF when 0
                save.secretRealmDailyRemaining = 2;
                var srOn = InGameHudController.ComputeSmartBadges(save, eng, online);
                Assert.IsTrue(srOn.SecretRealmTickets, "Remaining Secret Realm attempts must turn SecretRealm red dot ON.");
                Assert.AreEqual(1, srOn.WorldCount);

                // 3. PVP (Tỷ Thí) remaining tickets -> ON when > 0, adds to WorldCount independently!
                save.pvpDailyRemaining = 4;
                var pvpOn = InGameHudController.ComputeSmartBadges(save, eng, online);
                Assert.IsTrue(pvpOn.PvpTickets, "Remaining PvP attempts must turn Pvp red dot ON.");
                Assert.AreEqual(2, pvpOn.WorldCount, "WorldCount must count SecretRealm + PvP independently (2).");

                // 4. DAO VAN points available (post-tutorial bug fix!)
                save.daoPoints = 2;
                var dvOn = InGameHudController.ComputeSmartBadges(save, eng, online);
                Assert.IsTrue(dvOn.DaoVan, "Upgradeable Dao Van node with daoPoints > 0 must turn DaoVan red dot ON.");
                Assert.AreEqual(1, dvOn.PowerCount);

                // 5. FRIENDS unread DM red dot
                online.Friends.Add(new RemakeOnlineService.FriendEntry
                {
                    userId = "friend-1",
                    username = "daohuu1",
                    displayName = "Bạch Vân",
                    state = 0,
                    hasUnreadDm = true
                });
                var dmOn = InGameHudController.ComputeSmartBadges(save, eng, online);
                Assert.IsTrue(dmOn.Friends, "Unread private DM from friend must turn Friends red dot ON.");
                Assert.AreEqual(3, dmOn.WorldCount);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(onlineGo);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void P8_WorldChatAndFriendsUi_BottomCenterTaskbar_NoGoTvButton_TimestampsAnd2ColSplit()
        {
            var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Game/UI/UXML/InGameHud.uxml");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            Assert.IsNull(root.Q("btn-world-chat-icon"), "Old top-right World Chat icon button must be removed.");
            Assert.IsNotNull(root.Q("world-chat-anchor"), "Bottom-center World Chat anchor must exist.");
            Assert.IsNotNull(root.Q("btn-world-chat-bar"), "Collapsed World Chat taskbar (Ref #3) must exist.");
            Assert.IsNotNull(root.Q("world-chat-expanded"), "Expanded World Chat panel (Ref #1) must exist.");
            Assert.IsNotNull(root.Q("world-chat-emote-tray"), "World Chat Emote picker tray (Ref #2) must exist.");
            Assert.IsNotNull(root.Q("badge-pvp"), "Luận Kiếm PvP red-dot badge must exist.");
            Assert.IsNotNull(root.Q("pvp-duel-hud"), "3D Turn-Based PvP HUD must exist.");

            string hhmm = RemakeOnlineService.FormatLocalHHmm(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            Assert.IsTrue(hhmm.Length == 5 && hhmm[2] == ':', $"Expected HH:mm timestamp format, got '{hhmm}'.");

            var richMsg = RemakeDrawerViews.BuildRichEmoteContent("Chào đạo hữu [cuoi] đi tỷ thí [kiem] nào!", 12f, Color.white);
            Assert.GreaterOrEqual(richMsg.childCount, 4, "Emote tokens must parse into inline sprite elements alongside text.");

            // Friends 2-column split check & zero "Gõ TV" button
            var friendsBody = new VisualElement();
            RemakeDrawerViews.BuildFriends(friendsBody);
            Assert.IsNotNull(friendsBody.Q("friends-split-shell"), "Friends UI must use 2-column split container.");
            Assert.IsNotNull(friendsBody.Q("friends-left-col"), "Friends UI must have left Avatar/Name column.");
            Assert.IsNotNull(friendsBody.Q("friends-right-col"), "Friends UI must have right Private DM column.");
            bool hasGoTvBtn = friendsBody.Query<Button>().ToList().Any(b => b.text != null && b.text.Contains("Gõ TV"));
            Assert.IsFalse(hasGoTvBtn, "Friends DM must allow direct Vietnamese typing without a 'Gõ TV' button.");

            var chatBody = new VisualElement();
            RemakeDrawerViews.BuildWorldChat(chatBody);
            bool chatHasGoTvBtn = chatBody.Query<Button>().ToList().Any(b => b.text != null && b.text.Contains("Gõ TV"));
            Assert.IsFalse(chatHasGoTvBtn, "World Chat must allow direct Vietnamese typing without a 'Gõ TV' button.");
        }

        [Test]
        public void P8_SmartAutoAi_HuntsMonstersDirectly_AndNeverJittersAgainstMapColliders()
        {
            // Scenario A: Player starts near outer NE wall (10.5, 0, 9.6) while a monster is at (3.0, 0, 2.5).
            // Run 180 ticks of context-steering AI + SlideMove and verify smooth approach into melee range with ZERO jitter!
            Vector3 pos = new Vector3(10.5f, 0f, 9.6f);
            Vector3 monsterPos = new Vector3(3.0f, 0f, 2.5f);
            Vector3 smoothedDir = Vector3.zero;
            Vector3 prevMoveDir = Vector3.zero;
            int sharpReversals = 0;
            bool reachedMeleeRange = false;
            float dt = 0.04f;

            for (int step = 0; step < 180; step++)
            {
                float dist = Vector3.Distance(pos, monsterPos);
                if (dist <= RemakePlayerActionController.MeleeEngageRange)
                    reachedMeleeRange = true;

                Vector3 rep = (pos - monsterPos).normalized;
                Vector3 rawDir = RemakePlayerActionController.ComputeSmartAutoMoveDirection(
                    pos,
                    hasThreat: true,
                    nearestPos: monsterPos,
                    nearestDist: dist,
                    repulsionDir: rep,
                    nearbyCount: dist < 4.5f ? 1 : 0,
                    orbitSign: 1f,
                    ridingActive: false);

                if (rawDir.sqrMagnitude < 0.01f)
                    smoothedDir = Vector3.Lerp(smoothedDir, Vector3.zero, 1f - Mathf.Exp(-14f * dt));
                else
                    smoothedDir = smoothedDir.sqrMagnitude < 0.01f ? rawDir : Vector3.Lerp(smoothedDir, rawDir, 1f - Mathf.Exp(-10f * dt));

                if (smoothedDir.sqrMagnitude > 0.04f)
                {
                    Vector3 norm = smoothedDir.normalized;
                    if (prevMoveDir.sqrMagnitude > 0.5f && Vector3.Dot(prevMoveDir, norm) < -0.55f)
                        sharpReversals++;
                    prevMoveDir = norm;
                    pos = RemakeArenaBounds.SlideMove(pos, norm * (RemakePlayerActionController.MoveSpeed * dt), 0.45f);
                }
            }

            Assert.IsTrue(reachedMeleeRange, "Smart Auto-AI must directly approach monsters into melee strike range instead of orbiting away.");
            Assert.LessOrEqual(sharpReversals, 2, $"Smart Auto-AI must glide smoothly without collider jitter reversals (saw {sharpReversals}).");
            Assert.IsFalse(RemakeArenaBounds.IsInsideBlockedZone(pos, 0.35f), "Final AI position must remain cleanly outside all blocked map zones.");

            // Scenario B: Once inside melee strike range in open arena, AI holds steady fighting stance (no circle running!)
            Vector3 stanceDir = RemakePlayerActionController.ComputeSmartAutoMoveDirection(
                new Vector3(1.0f, 0f, 1.0f),
                hasThreat: true,
                nearestPos: new Vector3(2.4f, 0f, 1.0f),
                nearestDist: 1.4f,
                repulsionDir: Vector3.left,
                nearbyCount: 2,
                orbitSign: 1f,
                ridingActive: false);
            Assert.Less(stanceDir.magnitude, 0.05f, "In open arena melee range with 1-2 monsters, AI should hold steady fighting stance instead of running circles.");
        }
    }
}
