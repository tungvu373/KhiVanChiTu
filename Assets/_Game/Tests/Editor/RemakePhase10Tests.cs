using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace KhiVanChiTu.Remake.Tests
{
    /// <summary>
    /// Phase 10 Verification Suite (6 deterministic checks):
    ///   - Hair/Face/Meditation mask disabled & back-floating non-clipping Halo Aura
    ///   - Character Select 2D Showcase restored
    ///   - Sculpted Xianxia Human Celestial Palm 3D mesh + Golden Palm Seal + free CFXR impacts
    ///   - @vibeggvn CombatFeelController (White Flash, Blink Tether, 3-Layer HDR Lightning, Impact Callouts) & Transition Flush
    ///   - Deduplicated HordeAnim WebGL Fast-Load mapping
    ///   - WebGL Loading Mini-Game x2/x3 Flying Swords & intact Unity template macros
    /// </summary>
    public sealed class RemakePhase10Tests
    {
        [Test]
        public void P10_01_ExperimentalHairFaceDisabled_AndAuraFloatsCleanlyBehindBack()
        {
            Assert.IsFalse(RemakeCharacterAppearanceController.EnableExperimentalHairAndFace,
                "Experimental hair, face overlays, and closed-eye meditation mask must be disabled.");
            Assert.LessOrEqual(RemakeCharacterAppearanceController.AuraBackOffsetZ, -0.55f,
                "Halo aura must float well behind the character's back so it never clips into the body.");
            Assert.GreaterOrEqual(RemakeCharacterAppearanceController.AuraMoteBaseRadius, 0.80f,
                "Orbiting aura motes must clear the character body cleanly.");

            Assert.IsNull(Resources.Load<Texture2D>("CodexDrop/CharacterMasks/Female/face_meditate"),
                "Unused Female face_meditate mask must be removed from Resources.");
            Assert.IsNull(Resources.Load<Texture2D>("CodexDrop/CharacterMasks/Male/face_meditate"),
                "Unused Male face_meditate mask must be removed from Resources.");

            var host = new GameObject("TestP10CharacterVisual");
            try
            {
                var head = new GameObject("Head").transform;
                head.SetParent(host.transform, false);
                var spine2 = new GameObject("Spine2").transform;
                spine2.SetParent(host.transform, false);

                var ctrl = RemakeCharacterAppearanceController.Ensure(host);
                ctrl.ApplyAppearance(
                    RemakeCharacterGender.Female,
                    hairStyleId: 4,
                    hairColorId: 5,
                    faceStyleId: 3,
                    robeRarity: RemakeRarity.Thien,
                    robeSet: RemakeEquipSet.ThanhVan,
                    highestEquippedRarity: RemakeRarity.Thien,
                    hasEquippedRobe: true,
                    crownVisualTier: 5);
                ctrl.SetMeditatingExpression(true);

                Assert.IsNull(head.Find("ModularHair_Root"), "Disabled modular hair must NOT spawn.");
                Assert.IsNull(head.Find("EquipCrown_Root"), "Disabled head crown must NOT spawn.");

                Transform auraRoot = host.transform.Find("EquipTierAura_Root");
                Assert.IsNotNull(auraRoot, "High-tier aura must be parented directly to character root, NOT Spine2!");
                Assert.LessOrEqual(auraRoot.localPosition.z, -0.55f, "Aura root must sit cleanly behind the back (-Z).");

                Transform motesRoot = host.transform.Find("EquipTierAuraMotes_Root");
                Assert.IsNotNull(motesRoot, "Spirit motes orbit root must be parented directly to character root.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void P10_02_CharacterSelect_Uses2DShowcaseAndHidesAppearancePicker()
        {
            Assert.IsTrue(CharacterSelectController.Use2DCharacterShowcase,
                "Character Select must default to 2D showcase mode.");

            string uxmlPath = Path.GetFullPath("Assets/_Game/UI/UXML/CharacterSelect.uxml");
            Assert.IsTrue(File.Exists(uxmlPath));
            string uxml = File.ReadAllText(uxmlPath);
            Assert.IsFalse(uxml.Contains("name=\"charselect-bg-slot\" picking-mode=\"Ignore\" class=\"full-screen art-slot art-slot-cover\" style=\"display: none;\""),
                "2D Character Select background slot must be visible.");
            Assert.IsTrue(uxml.Contains("name=\"cs-appearance-picker\" style=\"display: none;"),
                "Experimental hair/face picker must be hidden in CharacterSelect.uxml.");
        }

        [Test]
        public void P10_03_SculptedCelestialPalm_IsAnatomicalHumanHandWithGoldenSeal()
        {
            var bank = RemakeStylizedVfxBankSO.Load();
            Assert.IsNotNull(bank, "RemakeStylizedVfxBank must load from Resources/VFX.");
            Assert.IsNotNull(bank.celestialPalmMesh, "Sculpted Celestial Palm 3D mesh must exist.");
            Assert.GreaterOrEqual(bank.celestialPalmMesh.vertexCount, 350,
                "Celestial Palm mesh must be the multi-section sculpted human hand (not primitive bear paw).");
            Assert.IsNotNull(bank.celestialPalmSealTex, "Golden Human Palm Seal decal texture must be bound.");
            Assert.IsNotNull(bank.matCelestialPalmSeal, "Golden Human Palm Seal material must be bound.");
            Assert.IsNotNull(bank.prefabPalmImpactYellow, "CFXR yellow 3D palm impact prefab must be bound.");
            Assert.IsNotNull(bank.prefabPalmLightBurst, "CFXR light burst prefab must be bound.");
            Assert.IsNotNull(bank.prefabSwordCrossHit, "CFXR sword cross contact flash prefab must be bound.");
        }

        [Test]
        public void P10_04_CombatFeelController_TriggersEffectsAndFlushesCleanlyOnTransition()
        {
            var ctrl = RemakeCombatFeelController.EnsureCreated();
            var targetGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            try
            {
                string lastCallout = null;
                ctrl.OnImpactCalloutRequested += (_, txt, __, ___) => lastCallout = txt;

                ctrl.TriggerWhiteHitFlash(targetGo.transform, 0.055f);
                ctrl.SpawnBlinkAfterimageAndTether(Vector3.zero, new Vector3(0f, 0f, 4f), Quaternion.identity, Color.cyan);
                ctrl.SpawnTriLayerHdrLightning(new Vector3(0f, 12f, 0f), Vector3.zero, Color.yellow, Color.cyan, true, 0.30f);
                ctrl.RequestImpactCallout(Vector3.up, "XOẸT!", Color.yellow, 1.2f, bypassThrottle: true);

                Assert.GreaterOrEqual(ctrl.ActiveWhiteFlashCount, 1);
                Assert.GreaterOrEqual(ctrl.ActiveTetherCount, 1);
                Assert.GreaterOrEqual(ctrl.ActiveTriLightningCount, 1);
                Assert.AreEqual("XOẸT!", lastCallout);

                // Transition flush must wipe ALL transient combat feel VFX immediately with zero leaks!
                SceneFlowController.FlushAllCombatAndVfxForTransition();
                Assert.AreEqual(0, ctrl.ActiveWhiteFlashCount, "White hit-flash must clear on map transition.");
                Assert.AreEqual(0, ctrl.ActiveTetherCount, "Blink lightning tether must clear on map transition.");
                Assert.AreEqual(0, ctrl.ActiveTriLightningCount, "3-layer HDR lightning must clear on map transition.");
            }
            finally
            {
                Object.DestroyImmediate(targetGo);
                if (ctrl != null) Object.DestroyImmediate(ctrl.gameObject);
            }
        }

        [Test]
        public void P10_05_HordeAnimDeduplication_MapsVariantsToCanonicalRigsAndRemovesDuplicates()
        {
            Assert.AreEqual("Monster_Act1_Turtle", RemakeHordeManager.ResolveCanonicalHordeAnimName("Monster_Act2_SandTurtle"));
            Assert.AreEqual("Monster_Act1_Turtle", RemakeHordeManager.ResolveCanonicalHordeAnimName("Monster_Act3_JadeTurtle"));
            Assert.AreEqual("Monster_Act1_Bird", RemakeHordeManager.ResolveCanonicalHordeAnimName("Monster_Act3_JadeCrane"));
            Assert.AreEqual("Monster_Act1_Wolf", RemakeHordeManager.ResolveCanonicalHordeAnimName("Monster_Act1_Wolf"));

            Assert.IsFalse(File.Exists(Path.GetFullPath("Assets/_Game/Resources/HordeAnims/HordeAnim_Monster_Act2_SandTurtle.asset")),
                "Duplicate SandTurtle HordeAnim asset must be removed to shrink WebGL download.");
            Assert.IsFalse(File.Exists(Path.GetFullPath("Assets/_Game/Resources/HordeAnims/HordeAnim_Monster_Act3_JadeTurtle.asset")),
                "Duplicate JadeTurtle HordeAnim asset must be removed to shrink WebGL download.");
            Assert.IsFalse(File.Exists(Path.GetFullPath("Assets/_Game/Resources/HordeAnims/HordeAnim_Monster_Act3_JadeCrane.asset")),
                "Duplicate JadeCrane HordeAnim asset must be removed to shrink WebGL download.");

            Assert.IsNotNull(Resources.Load<HordeBakedAnimationAsset>("HordeAnims/HordeAnim_Monster_Act1_Turtle"));
            Assert.IsNotNull(Resources.Load<HordeBakedAnimationAsset>("HordeAnims/HordeAnim_Monster_Act1_Bird"));
        }

        [Test]
        public void P10_06_WebGlLoadingTemplate_HasX2X3FlyingSwordsAndValidMacros()
        {
            string htmlPath = Path.GetFullPath("Assets/WebGLTemplates/KhiVanDaylight/index.html");
            Assert.IsTrue(File.Exists(htmlPath));
            string html = File.ReadAllText(htmlPath);

            Assert.IsTrue(html.Contains("kv-mg-sword-pill"), "Loading HUD must include Kiếm x1/x2/x3 pill.");
            Assert.IsTrue(html.Contains("SONG KIẾM HỢP BÍCH"), "Loading mini-game must evolve to x2 Flying Swords.");
            Assert.IsTrue(html.Contains("TAM KIẾM TRẬN PHÁP"), "Loading mini-game must evolve to x3 Flying Swords.");
            Assert.IsTrue(html.Contains("getSwordFormationPositions"), "Loading mini-game must compute x1/x2/x3 sword formation.");
            Assert.IsFalse(html.Contains("JSON ."), "Unity template macros must never contain broken spaces.");
            Assert.IsFalse(html.Contains("stringify ("), "Unity template macros must never contain broken spaces.");
        }
    }
}
