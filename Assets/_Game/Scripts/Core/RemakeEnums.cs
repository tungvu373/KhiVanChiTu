namespace KhiVanChiTu.Remake
{
    public enum RemakeRealmId
    {
        LuyenKhi = 0,
        TrucCo = 1,
        KimDan = 2,
        NguyenAnh = 3,
        HoaThan = 4,
        LuyenHu = 5,
        HopThe = 6,
        DaiThua = 7,
        DoKiep = 8
    }

    public enum RemakeDifficulty
    {
        PhamGioi = 0,
        YeuVuc = 1,
        MaUyen = 2,
        TienKiep = 3
    }

    public enum RemakeMonsterArchetype
    {
        FastMelee = 0,
        FlyingAgile = 1,
        ArmoredTank = 2,
        BossGuardian = 3
    }

    public enum RemakeSwordStyle
    {
        KiemXuyen = 0,
        PhaGiap = 1
    }

    public enum RemakePillQuality
    {
        PheDan = 0,
        HaPham = 1,
        TrungPham = 2,
        ThuongPham = 3,
        CucPham = 4
    }

    public enum RemakeRarity
    {
        Pham = 0,
        Linh = 1,
        Huyen = 2,
        Dia = 3,
        Thien = 4
    }

    public enum RemakeEquipSlot
    {
        Robe = 0,
        Crown = 1,
        Boots = 2,
        Amulet = 3,
        Bracer = 4,
        Ring = 5
    }

    public enum RemakeEquipSet
    {
        None = 0,
        ThanhVan = 1,
        HuyenVu = 2,
        DanTong = 3
    }

    public enum RemakeEquipStatType
    {
        FlatSwordAtk = 0,
        SwordDamagePct = 1,
        CritChancePct = 2,
        MaxHpPct = 3,
        TuViGainPct = 4,
        LinhThachPct = 5
    }

    public enum RemakeGraphicsPreset
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    public enum RemakeShadowMode
    {
        Off = 0,
        Low = 1,
        High = 2
    }

    public enum RemakeVfxDensity
    {
        Minimal = 0,
        Full = 1
    }

    public enum RemakeFeatureId
    {
        CombatAndSwordPath = 0,
        DaoVanTree = 1,
        SkillLoiPhat = 2,
        Alchemy = 3,
        EquipmentLoot = 4,
        Formation1 = 5,
        BreakthroughTrucCo = 6,
        OnlineFeatures = 7,
        FormationSubSlot = 8,
        SkillYinYang = 9,
        SkillSwordRain = 10,
        SkillPalm = 11,
        ImmortalTower = 12,
        SecretRealm = 13,
        PvpComingSoon = 14,
        PvpArena = 15,
        Companions = 16,
        CodexCollection = 17,
        SwordRiding = 18
    }

    public enum RemakeEliteAffix
    {
        None = 0,
        StoneArmor = 1, // Hộ Giáp Nham Thạch (-50% DMG, countered by Ngự Kiếm Armor Pen)
        Berserk = 2,    // Cuồng Bạo (+45% Speed & ATK below 40% HP)
        LifeLeech = 3,  // Hấp Linh (Heals 8% Max HP on hit)
        VenomNova = 4   // Lôi Độc (Explodes r=3.2m AoE ring on death)
    }

    public enum RemakeArenaMode
    {
        Campaign = 0,
        DemonTower = 1,
        SecretRealm = 2,
        PvpDuel = 3
    }

    public enum RemakeSecretRealmKind
    {
        SwordTomb = 0,
        HerbGarden = 1,
        OreCavern = 2
    }

    public enum RemakeCharacterGender
    {
        Female = 0,
        Male = 1
    }

    public enum RemakeCompanionId
    {
        None = 0,
        AzureCrane = 1,
        WhiteFox = 2,
        JadeTurtle = 3,
        ThunderSpirit = 4
    }

    public enum RemakeNotifyCategory
    {
        Breakthrough = 0,
        Tribulation = 1,
        BossCombat = 2,
        CombatWave = 3,
        LootDrop = 4,
        SwordPath = 5,
        Alchemy = 6,
        Equipment = 7,
        DaoVan = 8,
        Skill = 9,
        Formation = 10,
        QuestDiary = 11,
        Codex = 12,
        Companion = 13,
        ImmortalGate = 14,
        KyNgo = 15,
        Social = 16,
        Warning = 17,
        Error = 18,
        TreasureShop = 19
    }

    public enum RemakeNotifyZone
    {
        Auto = 0,
        GrandTop = 1,
        CombatTicker = 2,
        DrawerInline = 3
    }

    public enum RemakeMonsterAudioFamily
    {
        Auto = 0,
        Beast = 1,
        Avian = 2,
        Armored = 3,
        SpiritInsect = 4,
        Boss = 5
    }

    public enum RemakeVoiceLineId
    {
        SelectPreview = 0,
        RealmTrucCo = 1,
        RealmKimDan = 2,
        RealmNguyenAnh = 3,
        RealmHoaThan = 4,
        RealmDaiThua = 5,
        SkillLoiPhat = 6,
        SkillAmDuong = 7,
        SkillVanKiem = 8,
        SkillAnChuong = 9,
        TribulationStart = 10,
        BossEncounter = 11,
        BreakthroughFail = 12,
        PlayerRespawn = 13,
        IdleLine1 = 14,
        IdleLine2 = 15,
        IdleLine3 = 16,
        IdleLine4 = 17,
        EnterWorld = 18,
        RealmLuyenHu = 19,
        RealmHopThe = 20,
        SkillLoiPhat2 = 21,
        SkillAmDuong2 = 22,
        SkillVanKiem2 = 23,
        SkillAnChuong2 = 24,
        SwordRidingStart = 25,
        BossDefeated = 26,
        PvpDuelStart = 27,
        PvpDuelWin = 28,
        AlchemySuccess = 29,
        SwordMergeSuccess = 30,
        LootRare = 31,
        IdleLine5 = 32,
        IdleLine6 = 33
    }

    public enum RemakeVoiceDuckMode
    {
        Standard = 0,
        FullCinematic = 1
    }

    public enum RemakeAmbienceZone
    {
        None = 0,
        MenuMountain = 1,
        Act1Meadow = 2,
        Act2Wasteland = 3,
        Act3JadePeaks = 4,
        DemonTower = 5,
        SecretSword = 6,
        SecretHerb = 7,
        SecretOre = 8,
        TribulationStorm = 9
    }
}
