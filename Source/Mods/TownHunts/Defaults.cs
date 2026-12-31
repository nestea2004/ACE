namespace TownHunts;

/// <summary>What Settings.json starts with. Monsters were picked from the public world data: what spawns within about three landblocks of the town.</summary>
public static class Defaults
{
    public const uint KoujiaBreastplate = 6003, KoujiaLeggings = 6004, KoujiaSleeves = 6005, CeldonGirth = 6043, CeldonBreastplate = 6044,
        CeldonLeggings = 6045, AmuliCoat = 6046, AmuliLeggings = 6047, CeldonSleeves = 6048;

    private static readonly uint[] amuli = { AmuliCoat, AmuliLeggings, 132 }, celdon = { CeldonBreastplate, CeldonGirth, CeldonLeggings, CeldonSleeves, 132 },
        koujia = { KoujiaBreastplate, KoujiaLeggings, KoujiaSleeves, 132 };

    public static List<Hunt> Hunts() => new()
    {
        New("Yaraq", 5, "skeletons", 4, 10, 50_000, amuli, At(0x7D64000D, 29.9f, 101.1f, 12f, 0.966f, -0.259f), new[] { AmuliCoat }, CreatureType.Skeleton),
        New("Tufa", 12, "skeletons or undead", 8, 15, 100_000, amuli, At(0x876C0008, 2f, 182.9f, 18f, 1f, 0f), new[] { AmuliLeggings }, CreatureType.Undead, CreatureType.Skeleton),
        New("Samsur", 20, "armoredillos or golems", 8, 15, 150_000, amuli, At(0x977B0004, 22.3f, 75.9f, 0.01f, 0.5f, -0.866f), new[] { AmuliCoat }, CreatureType.Armoredillo, CreatureType.Golem),
        New("Zaikhal", 30, "monougas", 20, 20, 150_000, amuli, At(0x80900013, 68.9f, 55.7f, 124.01f, 0.707f, 0.707f), new[] { AmuliLeggings }, CreatureType.Monouga),
        New("Xarabydun", 40, "reedsharks or burun", 30, 20, 200_000, amuli, At(0x934B0021, 112.3f, 6.1f, 17.88f, 0.707f, 0.707f), new[] { AmuliCoat }, CreatureType.Reedshark, CreatureType.Burun),
        New("Khayyaban", 50, "undead", 30, 25, 250_000, amuli, At(0x9F440019, 90f, 20.6f, 36.51f, 1f, 0f), new[] { AmuliLeggings }, CreatureType.Undead),

        New("Holtburg", 5, "drudges", 4, 10, 50_000, celdon, At(0xA9B40019, 88f, 7.1f, 94.01f, 0.707f, 0.707f), new[] { CeldonBreastplate }, CreatureType.Drudge),
        New("Rithwic", 12, "golems, banderlings or shreths", 8, 15, 100_000, celdon, At(0xC98C0028, 117.7f, 190.3f, 22f, 0.707f, 0.707f), new[] { CeldonGirth, CeldonLeggings }, CreatureType.Golem, CreatureType.Banderling, CreatureType.Shreth),
        New("Lytelthorpe", 20, "reedsharks or gromnies", 15, 15, 150_000, celdon, At(0xC0800007, 11.7f, 159.6f, 33.03f, 0f, -1f), new[] { CeldonSleeves }, CreatureType.Reedshark, CreatureType.Gromnie),
        New("Eastham", 30, "skeletons", 20, 20, 150_000, celdon, At(0xCE940035, 151.1f, 108.6f, 17.41f, 1f, 0f), new[] { CeldonBreastplate }, CreatureType.Skeleton),
        New("Cragstone", 40, "drudges", 40, 20, 200_000, celdon, At(0xBB9F0040, 172.9f, 170.3f, 54.01f, 0.5f, 0.866f), new[] { CeldonGirth, CeldonLeggings }, CreatureType.Drudge),
        New("Glenden Wood", 50, "olthoi or grievvers", 30, 25, 250_000, celdon, At(0xA0A40026, 96.3f, 123.8f, 59.96f, 0f, -1f), new[] { CeldonSleeves }, CreatureType.Olthoi, CreatureType.Grievver),

        New("Shoushi", 5, "mosswarts", 4, 10, 50_000, koujia, At(0xDA55001C, 82.8f, 95.5f, 20f, 0.966f, -0.259f), new[] { KoujiaBreastplate }, CreatureType.Mosswart),
        New("Hebian-to", 12, "mattekars or shreths", 8, 15, 100_000, koujia, At(0xE64E002F, 134.8f, 163.9f, 19.79f, 0.5f, -0.866f), new[] { KoujiaLeggings }, CreatureType.Mattekar, CreatureType.Shreth),
        New("Yanshi", 20, "ursuins or reedsharks", 8, 15, 150_000, koujia, At(0xB46F0016, 71.2f, 124.1f, 34.62f, 0.707f, -0.707f), new[] { KoujiaSleeves }, CreatureType.Ursuin, CreatureType.Reedshark),
        New("Baishi", 30, "tuskers or monougas", 20, 20, 150_000, koujia, At(0xCE410007, 12.6f, 156.8f, 55.05f, 0f, -1f), new[] { KoujiaBreastplate }, CreatureType.Tusker, CreatureType.Monouga),
        New("Mayoi", 40, "lugians", 20, 20, 200_000, koujia, At(0xE6320021, 107.4f, 6.8f, 29.9f, 1f, 0f), new[] { KoujiaLeggings }, CreatureType.GotrokLugian, CreatureType.Lugian),
        New("Sawato", 50, "burun", 40, 25, 250_000, koujia, At(0xC95B0001, 18.3f, 2.3f, 12f, 0.5f, 0.866f), new[] { KoujiaSleeves }, CreatureType.Burun),
    };

    /// <summary>A few steps from where the town's portal lets people out, looking at them.</summary>
    private static Place At(uint cell, float x, float y, float z, float w, float rotation) => new(cell, x, y, z, w, rotation);

    private static Hunt New(string town, int level, string monsters, int from, int kills, int pyreals, uint[] wears, Place at, uint[] armor, params CreatureType[] kinds) => new()
    {
        Id = town.Replace(" ", "").Replace("-", ""), Town = town, Level = level, Monsters = monsters, Kinds = kinds.ToList(), MinMonsterLevel = from, Kills = kills, Pyreals = pyreals,
        Armor = armor.ToList(), Wears = wears.ToList(), At = at, Weapon = level == 5,
        HunterName = $"{kinds[0] switch { CreatureType.GotrokLugian => "Lugian", var x => x.ToString() }} Hunter",
        ArmorPrefix = level < 20 || level == 20 && armor[0] != AmuliCoat ? "Hunter's" : level >= 40 && armor[0] is AmuliCoat or AmuliLeggings ? "Master Hunter's" : "Veteran Hunter's",
        ArmorLevel = level switch { 5 => 200, 12 => 215, 20 => 230, 30 => 250, 40 => 270, _ => 290 },
        SpellLevel = level switch { 5 or 12 => 3, 20 => 4, 30 or 40 => 5, _ => 6 },
        Cantrips = level >= 30,
    };

    public static List<WeaponKind> Weapons() => new()
    {
        Melee("Sword", 26, 22, 3883, 3884, 3881, 3882),
        Melee("Axe", 28, 24, 3752, 3753, 3750, 3751),
        Melee("Mace", 24, 21, 3836, 3837, 3834, 3835),
        Melee("Dagger", 26, 22, 3780, 3781, 3778, 3779),
        Melee("Spear", 27, 23, 3875, 3876, 3873, 3874),
        Melee("Staff", 25, 21, 22166, 22167, 22164, 22165),
        Melee("Claw", 22, 19, 3820, 3821, 3818, 3819),
        Melee("Two-hander", 15, 15, 40763, 40764, 40761, 40762, Skill.TwoHandedCombat),
        All("Bow", Skill.MissileWeapons, 2.2, 29241, 29242, 29238, 29240, 29244, 29243, 29239),
        All("Crossbow", Skill.MissileWeapons, 2.5, 29248, 29249, 29245, 29247, 29251, 29250, 29246),
        All("Atlatl", Skill.MissileWeapons, 2.4, 29255, 29256, 29252, 29254, 29258, 29257, 29253),
        All("Wand", Skill.WarMagic, 1.05, 29262, 29263, 29259, 29261, 29265, 29264, 29260),
        new() { Name = "Void", Skill = Skill.VoidMagic, Multiplier = 1.05, Elements = new() { [DamageType.Nether] = 43381 } },
    };

    private static WeaponKind Melee(string name, int damage, int less, uint fire, uint cold, uint acid, uint electric, Skill skill = Skill.None) => new()
    {
        Name = name, Skill = skill, Damage = damage, LessDamage = less,
        Elements = new() { [DamageType.Fire] = fire, [DamageType.Cold] = cold, [DamageType.Acid] = acid, [DamageType.Electric] = electric },
    };

    private static WeaponKind All(string name, Skill skill, double multiplier, uint fire, uint cold, uint acid, uint electric, uint slash, uint pierce, uint bludgeon) => new()
    {
        Name = name, Skill = skill, Multiplier = multiplier,
        Elements = new()
        {
            [DamageType.Fire] = fire, [DamageType.Cold] = cold, [DamageType.Acid] = acid, [DamageType.Electric] = electric,
            [DamageType.Slash] = slash, [DamageType.Pierce] = pierce, [DamageType.Bludgeon] = bludgeon,
        },
    };
}
