namespace TownHunts;

/// <summary>Everything here can be changed in Settings.json beside the mod. Shares are fractions: 0.5 is 50%.</summary>
public sealed class Settings
{
    /// <summary>Hours from handing a hunt in until it can be taken again. 0: at once.</summary>
    public double RepeatHours { get; set; } = 20;

    /// <summary>Above this level a hunt can still be done once, but not repeated.</summary>
    public int RepeatUntilLevel { get; set; } = 80;

    /// <summary>Experience, as a share of what the character's level takes: 1 is one whole level. The server's experience rates don't change it.</summary>
    public double FirstXp { get; set; } = 1;
    public double RepeatXp { get; set; } = 0.5;

    /// <summary>Experience stops growing this many levels above the hunt's own.</summary>
    public int XpLevelsAbove { get; set; } = 10;

    /// <summary>A kill counts for everyone in the fellowship who is near and on the same hunt.</summary>
    public bool ShareWithFellowship { get; set; } = true;

    /// <summary>The hunters take one number each from here on. They exist only in memory.</summary>
    public uint FirstWeenieClassId { get; set; } = 901000;

    public List<Hunt> Hunts { get; set; } = Defaults.Hunts();
    public ArmorSettings Armor { get; set; } = new();
    public WeaponSettings Weapon { get; set; } = new();
}

/// <summary>One hunt and the hunter who gives it. Progress is kept under Id, so don't change the Id of one that players are on.</summary>
public sealed class Hunt
{
    public string Id { get; set; } = "";
    public string Town { get; set; } = "";
    public int Level { get; set; }

    /// <summary>What is said after a number: "drudges".</summary>
    public string Monsters { get; set; } = "";
    public List<CreatureType> Kinds { get; set; } = new();
    /// <summary>Weaker ones don't count.</summary>
    public int MinMonsterLevel { get; set; }
    public int Kills { get; set; }

    /// <summary>Pyreals, paid in the fewest trade notes that make it up.</summary>
    public int Pyreals { get; set; }

    /// <summary>Weenie numbers of the pieces given the first time.</summary>
    public List<uint> Armor { get; set; } = new();
    public string ArmorPrefix { get; set; } = "Hunter's";
    public int ArmorLevel { get; set; }
    /// <summary>Level of the spells on the armor, 1 to 7.</summary>
    public int SpellLevel { get; set; }
    public bool Cantrips { get; set; }

    /// <summary>Finishing it gives the choice of a weapon, once for each character whatever number of hunts have this.</summary>
    public bool Weapon { get; set; }

    public string HunterName { get; set; } = "";
    /// <summary>What the hunter wears, weenie numbers.</summary>
    public List<uint> Wears { get; set; } = new();
    public Place At { get; set; } = new(0, 0, 0, 0, 1, 0);
}

public sealed record Place(uint Cell, float X, float Y, float Z, float W, float RotationZ);

public sealed class ArmorSettings
{
    /// <summary>Weight of the pieces against the ordinary ones.</summary>
    public double Burden { get; set; } = 0.5;
    public int Mana { get; set; } = 1200;
    /// <summary>Mana used each second while worn.</summary>
    public double ManaPerSecond { get; set; } = 1 / 30d;

    /// <summary>The spells of each piece, by the name of their first level. Impenetrability is on all.</summary>
    public Dictionary<uint, List<SpellId>> Spells { get; set; } = new()
    {
        [Defaults.AmuliCoat] = new() { SpellId.StrengthSelf1, SpellId.EnduranceSelf1, SpellId.FocusSelf1 },
        [Defaults.AmuliLeggings] = new() { SpellId.CoordinationSelf1, SpellId.QuicknessSelf1, SpellId.WillpowerSelf1 },
        [Defaults.CeldonBreastplate] = new() { SpellId.StrengthSelf1, SpellId.EnduranceSelf1 },
        [Defaults.CeldonGirth] = new() { SpellId.RegenerationSelf1 },
        [Defaults.CeldonLeggings] = new() { SpellId.CoordinationSelf1, SpellId.QuicknessSelf1 },
        [Defaults.CeldonSleeves] = new() { SpellId.FocusSelf1, SpellId.WillpowerSelf1 },
        [Defaults.KoujiaBreastplate] = new() { SpellId.StrengthSelf1, SpellId.EnduranceSelf1 },
        [Defaults.KoujiaLeggings] = new() { SpellId.CoordinationSelf1, SpellId.QuicknessSelf1 },
        [Defaults.KoujiaSleeves] = new() { SpellId.FocusSelf1, SpellId.WillpowerSelf1 },
    };

    /// <summary>What Cantrips adds for each spell above.</summary>
    public Dictionary<SpellId, SpellId> Cantrips { get; set; } = new()
    {
        [SpellId.StrengthSelf1] = SpellId.CANTRIPSTRENGTH1,
        [SpellId.EnduranceSelf1] = SpellId.CANTRIPENDURANCE1,
        [SpellId.CoordinationSelf1] = SpellId.CANTRIPCOORDINATION1,
        [SpellId.QuicknessSelf1] = SpellId.CANTRIPQUICKNESS1,
        [SpellId.FocusSelf1] = SpellId.CANTRIPFOCUS1,
        [SpellId.WillpowerSelf1] = SpellId.CANTRIPWILLPOWER1,
        [SpellId.RegenerationSelf1] = SpellId.CANTRIPIMPENETRABILITY1,
    };
}

public sealed class WeaponSettings
{
    /// <summary>Extra damage of the weapon's element at any skill. The Rend itself does nothing until about 160 base skill, and takes over where it is more.</summary>
    public double Rend { get; set; } = 0.5;
    /// <summary>Chance of a critical hit. An ordinary weapon has 0.1, an ordinary caster 0.05.</summary>
    public double BitingStrike { get; set; } = 0.25;
    public double CasterBitingStrike { get; set; } = 0.15;
    public double Offense { get; set; } = 1.06;
    public double Defense { get; set; } = 1.06;
    public int SpellLevel { get; set; } = 3;
    public int Level { get; set; } = 5;
    public List<WeaponKind> Kinds { get; set; } = Defaults.Weapons();
}

public sealed class WeaponKind
{
    public string Name { get; set; } = "";
    /// <summary>None: whichever of Heavy, Light and Finesse Weapons the character is best at.</summary>
    public Skill Skill { get; set; }
    /// <summary>Highest damage, with Heavy or Two Handed; LessDamage is with Light or Finesse.</summary>
    public int Damage { get; set; }
    public int LessDamage { get; set; }
    /// <summary>Launchers: what the ammunition's damage is multiplied by. Casters: what matching spells are.</summary>
    public double Multiplier { get; set; }
    /// <summary>Weenie number for each element.</summary>
    public Dictionary<DamageType, uint> Elements { get; set; } = new();
}
