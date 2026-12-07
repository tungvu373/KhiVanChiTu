using System;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public readonly struct HairStyleMeta
    {
        public readonly int id;
        public readonly string name;
        public readonly string shortDesc;

        public HairStyleMeta(int id, string name, string shortDesc)
        {
            this.id = id;
            this.name = name;
            this.shortDesc = shortDesc;
        }
    }

    public readonly struct HairColorMeta
    {
        public readonly int id;
        public readonly string name;
        public readonly Color tint;
        public readonly float tintStrength;

        public HairColorMeta(int id, string name, Color tint, float tintStrength = 0.88f)
        {
            this.id = id;
            this.name = name;
            this.tint = tint;
            this.tintStrength = tintStrength;
        }
    }

    public readonly struct FaceStyleMeta
    {
        public readonly int id;
        public readonly string name;
        public readonly string shortDesc;
        public readonly string textureSuffix;

        public FaceStyleMeta(int id, string name, string shortDesc, string textureSuffix)
        {
            this.id = id;
            this.name = name;
            this.shortDesc = shortDesc;
            this.textureSuffix = textureSuffix;
        }
    }

    public readonly struct OutfitVisualPalette
    {
        public readonly Color robePrimary;
        public readonly float primaryStrength;
        public readonly Color robeAccent;
        public readonly float accentStrength;
        public readonly Color rimAuraColor;
        public readonly float rimAuraPower;
        public readonly Color accessoryMetalColor;
        public readonly Color ribbonColor;
        public readonly int auraTier; // 0=none, 1=Huyen, 2=Dia, 3=Thien

        public OutfitVisualPalette(
            Color robePrimary,
            float primaryStrength,
            Color robeAccent,
            float accentStrength,
            Color rimAuraColor,
            float rimAuraPower,
            Color accessoryMetalColor,
            Color ribbonColor,
            int auraTier)
        {
            this.robePrimary = robePrimary;
            this.primaryStrength = primaryStrength;
            this.robeAccent = robeAccent;
            this.accentStrength = accentStrength;
            this.rimAuraColor = rimAuraColor;
            this.rimAuraPower = rimAuraPower;
            this.accessoryMetalColor = accessoryMetalColor;
            this.ribbonColor = ribbonColor;
            this.auraTier = auraTier;
        }
    }

    /// <summary>
    /// Central catalog for 3D Character Customization (Hair Style, Hair Color, Face Expression)
    /// and Equipment-driven Outfit Multi-Region Colors + Accessories + High-Tier Aura VFX.
    /// </summary>
    public static class CharacterAppearanceCatalog
    {
        public const int MaxHairStyleId = 5;
        public const int MaxHairColorId = 7;
        public const int MaxFaceStyleId = 5;

        public static readonly HairStyleMeta[] HairStyles =
        {
            new HairStyleMeta(0, "Nguyên Bản", "Kiểu tóc tiên gia mặc định"),
            new HairStyleMeta(1, "Búi Đạo Trâm Ngọc", "Búi tóc cao cài trâm thanh ngọc"),
            new HairStyleMeta(2, "Đuôi Ngựa Lăng Vân", "Đuôi ngựa cao buông bay sau lưng"),
            new HairStyleMeta(3, "Song Kế Tiên Tử", "Song kế cổ phong kèm dải lụa mềm"),
            new HairStyleMeta(4, "Trường Phát Tiêu Dao", "Tóc dài xõa vai phong thái kiếm tiên"),
            new HairStyleMeta(5, "Đế Tôn Kim Quan", "Búi vương miện kim liên uy nghiêm")
        };

        public static readonly HairColorMeta[] HairColors =
        {
            new HairColorMeta(0, "Mặc Hắc",   new Color(0.14f, 0.15f, 0.20f, 1f), 0.00f), // 0 = preserve original base diffuse hair color
            new HairColorMeta(1, "Tuyết Bạch", new Color(0.92f, 0.95f, 0.99f, 1f), 0.92f),
            new HairColorMeta(2, "Ngân Nguyệt", new Color(0.68f, 0.78f, 0.92f, 1f), 0.88f),
            new HairColorMeta(3, "Kim Đế",     new Color(0.94f, 0.76f, 0.30f, 1f), 0.88f),
            new HairColorMeta(4, "Bích Ngọc",  new Color(0.22f, 0.72f, 0.62f, 1f), 0.86f),
            new HairColorMeta(5, "Tử Hà",      new Color(0.58f, 0.32f, 0.82f, 1f), 0.88f),
            new HairColorMeta(6, "Chu Tước",   new Color(0.84f, 0.20f, 0.24f, 1f), 0.88f),
            new HairColorMeta(7, "Thanh Lam",  new Color(0.20f, 0.48f, 0.88f, 1f), 0.86f)
        };

        public static readonly FaceStyleMeta[] FaceStyles =
        {
            new FaceStyleMeta(0, "Ôn Hòa",      "Ánh mắt thanh tú nguyên bản",           "face_00"),
            new FaceStyleMeta(1, "Lạnh Lùng",   "Đôi mắt băng lãnh, mày kiếm sắc",      "face_01"),
            new FaceStyleMeta(2, "Kiếm Khí",    "Ánh nhìn sắc bén, chu sa ấn giữa trán","face_02"),
            new FaceStyleMeta(3, "Tinh Nghịch", "Đôi mắt linh động, má ửng đào hoa",    "face_03"),
            new FaceStyleMeta(4, "Tiên Đế",     "Đồng tử kim quang, đạo ấn hoàng kim",  "face_04"),
            new FaceStyleMeta(5, "Hồ Tiên",     "Đôi mắt phượng mị ảnh, ấn hoa sen",    "face_05")
        };

        public static HairStyleMeta GetHairStyle(int id) => HairStyles[Mathf.Clamp(id, 0, HairStyles.Length - 1)];
        public static HairColorMeta GetHairColor(int id) => HairColors[Mathf.Clamp(id, 0, HairColors.Length - 1)];
        public static FaceStyleMeta GetFaceStyle(int id) => FaceStyles[Mathf.Clamp(id, 0, FaceStyles.Length - 1)];

        /// <summary>
        /// Computes multi-region outfit dye colors, 3D accessory accent, and tier aura intensity
        /// from the player's equipped Robe & highest rarity equipment.
        /// When no special gear is equipped (Pham/None), primaryStrength=0 preserves 100% original sculpt diffuse.
        /// </summary>
        public static OutfitVisualPalette ResolveOutfitPalette(
            RemakeCharacterGender gender,
            RemakeRarity robeRarity,
            RemakeEquipSet robeSet,
            RemakeRarity highestEquippedRarity,
            bool hasEquippedRobe)
        {
            int auraTier = highestEquippedRarity switch
            {
                RemakeRarity.Thien => 3,
                RemakeRarity.Dia   => 2,
                RemakeRarity.Huyen => 1,
                _ => 0
            };

            if (!hasEquippedRobe)
            {
                Color baseRim = auraTier switch
                {
                    3 => new Color(1.00f, 0.56f, 0.16f, 1f),
                    2 => new Color(1.00f, 0.84f, 0.30f, 1f),
                    1 => new Color(0.58f, 0.38f, 1.00f, 1f),
                    _ => Color.clear
                };
                float rimPow = auraTier == 3 ? 1.35f : (auraTier == 2 ? 0.85f : (auraTier == 1 ? 0.42f : 0f));
                return new OutfitVisualPalette(
                    Color.white, 0f,
                    Color.white, 0f,
                    baseRim, rimPow,
                    new Color(0.86f, 0.72f, 0.36f),
                    gender == RemakeCharacterGender.Female ? new Color(0.95f, 0.62f, 0.74f) : new Color(0.45f, 0.84f, 0.96f),
                    auraTier);
            }

            // Set + Rarity harmonized Xianxia robes (high-contrast noble palettes)
            Color primary;
            Color accent;
            Color ribbon;
            Color metal;

            switch (robeSet)
            {
                case RemakeEquipSet.ThanhVan:
                    primary = robeRarity >= RemakeRarity.Dia
                        ? new Color(0.76f, 0.96f, 0.92f, 1f) // Immortal Jade Silk
                        : new Color(0.46f, 0.82f, 0.78f, 1f);
                    accent = robeRarity >= RemakeRarity.Thien
                        ? new Color(1.00f, 0.84f, 0.32f, 1f)
                        : new Color(0.14f, 0.46f, 0.52f, 1f);
                    ribbon = new Color(0.44f, 0.95f, 0.86f, 1f);
                    metal = new Color(0.95f, 0.84f, 0.42f, 1f);
                    break;

                case RemakeEquipSet.HuyenVu:
                    primary = robeRarity >= RemakeRarity.Dia
                        ? new Color(0.24f, 0.36f, 0.68f, 1f) // Deep Starlight Indigo
                        : new Color(0.28f, 0.40f, 0.56f, 1f);
                    accent = robeRarity >= RemakeRarity.Thien
                        ? new Color(0.78f, 0.92f, 1.00f, 1f)
                        : new Color(0.86f, 0.74f, 0.38f, 1f);
                    ribbon = new Color(0.42f, 0.74f, 1.00f, 1f);
                    metal = new Color(0.82f, 0.90f, 1.00f, 1f);
                    break;

                case RemakeEquipSet.DanTong:
                    primary = robeRarity >= RemakeRarity.Dia
                        ? new Color(0.88f, 0.24f, 0.24f, 1f) // Vermilion Phoenix Crimson
                        : new Color(0.76f, 0.32f, 0.28f, 1f);
                    accent = new Color(1.00f, 0.82f, 0.28f, 1f); // Imperial Gold
                    ribbon = new Color(1.00f, 0.54f, 0.22f, 1f);
                    metal = new Color(1.00f, 0.80f, 0.28f, 1f);
                    break;

                default:
                    // Rarity-driven robe colors when wearing non-set gear
                    switch (robeRarity)
                    {
                        case RemakeRarity.Linh:
                            primary = new Color(0.58f, 0.88f, 0.68f, 1f);
                            accent  = new Color(0.20f, 0.54f, 0.42f, 1f);
                            ribbon  = new Color(0.52f, 0.92f, 0.66f, 1f);
                            metal   = new Color(0.80f, 0.84f, 0.76f, 1f);
                            break;
                        case RemakeRarity.Huyen:
                            primary = new Color(0.54f, 0.44f, 0.86f, 1f);
                            accent  = new Color(0.92f, 0.78f, 0.42f, 1f);
                            ribbon  = new Color(0.72f, 0.56f, 1.00f, 1f);
                            metal   = new Color(0.90f, 0.82f, 0.50f, 1f);
                            break;
                        case RemakeRarity.Dia:
                            primary = new Color(0.98f, 0.88f, 0.56f, 1f);
                            accent  = new Color(0.72f, 0.22f, 0.18f, 1f);
                            ribbon  = new Color(1.00f, 0.84f, 0.34f, 1f);
                            metal   = new Color(1.00f, 0.86f, 0.36f, 1f);
                            break;
                        case RemakeRarity.Thien:
                            primary = new Color(0.98f, 0.94f, 0.86f, 1f); // Celestial White-Gold Sovereign Robe
                            accent  = new Color(0.92f, 0.22f, 0.16f, 1f); // Phoenix Crimson-Gold Trim
                            ribbon  = new Color(1.00f, 0.68f, 0.24f, 1f);
                            metal   = new Color(1.00f, 0.88f, 0.38f, 1f);
                            break;
                        default:
                            primary = Color.white;
                            accent  = Color.white;
                            ribbon  = gender == RemakeCharacterGender.Female ? new Color(0.95f, 0.65f, 0.76f) : new Color(0.52f, 0.82f, 0.94f);
                            metal   = new Color(0.76f, 0.74f, 0.68f, 1f);
                            break;
                    }
                    break;
            }

            bool allowRobeDye = RemakeCharacterAppearanceController.EnableExperimentalRobeDye;
            float pStr = (!allowRobeDye || (robeSet == RemakeEquipSet.None && robeRarity == RemakeRarity.Pham)) ? 0f : 0.78f;
            float aStr = (!allowRobeDye || (robeSet == RemakeEquipSet.None && robeRarity == RemakeRarity.Pham)) ? 0f : 0.72f;
            if (!allowRobeDye)
            {
                primary = Color.white;
                accent = Color.white;
            }

            Color rim = auraTier switch
            {
                3 => new Color(1.00f, 0.58f, 0.18f, 1f),
                2 => new Color(1.00f, 0.86f, 0.34f, 1f),
                1 => new Color(0.62f, 0.44f, 1.00f, 1f),
                _ => Color.clear
            };
            float rimPower = auraTier == 3 ? 1.45f : (auraTier == 2 ? 0.92f : (auraTier == 1 ? 0.45f : 0f));

            return new OutfitVisualPalette(primary, pStr, accent, aStr, rim, rimPower, metal, ribbon, auraTier);
        }
    }
}
