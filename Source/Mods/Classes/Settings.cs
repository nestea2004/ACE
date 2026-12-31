namespace Classes;

public enum Pay { Free, Pyreals, Luminance }

public sealed record TierCost(int Level, Pay Pay = Pay.Free, long Price = 0);

/// <summary>
/// Lists of five numbers are for tiers 1, 5, 10, 15 and 20. Shares and chances climb evenly in between; counts wait for the next step.
/// Shares are fractions: 0.5 is 50%.
/// </summary>
public sealed class Settings
{
    /// <summary>Classes that players can't have. Someone who already has one keeps it, asleep, until it is taken off this list.</summary>
    public List<ClassId> Disabled { get; set; } = new();

    public List<TierCost> Tiers { get; set; } = new()
    {
        new(5), new(10), new(20), new(30), new(40), new(50), new(65), new(80), new(100), new(125),
        new(150, Pay.Pyreals, 100_000), new(175, Pay.Pyreals, 250_000), new(200, Pay.Pyreals, 500_000), new(225, Pay.Pyreals, 1_000_000), new(250, Pay.Pyreals, 2_000_000),
        new(275, Pay.Luminance, 100_000), new(275, Pay.Luminance, 250_000), new(275, Pay.Luminance, 500_000), new(275, Pay.Luminance, 1_000_000), new(275, Pay.Luminance, 1_500_000),
    };

    /// <summary>Added to both class skills at every second tier.</summary>
    public int SkillPerTwoTiers { get; set; } = 5;

    /// <summary>Below this level changing class is free. From it on, it costs SwitchPrice pyreals and the tiers bought.</summary>
    public int FreeSwitchBelowLevel { get; set; } = 50;
    public long SwitchPrice { get; set; } = 100_000;

    /// <summary>Where the Bank mod keeps luminance, so that tiers can be paid from it. 0: only what the character carries.</summary>
    public int BankLuminanceProperty { get; set; } = 39998;

    public TrainerSettings Trainers { get; set; } = new();
    public ElementalistSettings Elementalist { get; set; } = new();
    public WarlockSettings Warlock { get; set; } = new();
    public PetSettings Pets { get; set; } = new();
    public SummonerSettings Summoner { get; set; } = new();
    public RangerSettings Ranger { get; set; } = new();
    public BloodLordSettings BloodLord { get; set; } = new();
    public RogueSettings Rogue { get; set; } = new();
    public GuardianSettings Guardian { get; set; } = new();
    public TreasureHunterSettings TreasureHunter { get; set; } = new();
}

public sealed class TrainerSettings
{
    public uint WeenieClassId { get; set; } = 900910;
    public string Name { get; set; } = "Class Trainer";
    public List<TrainerPlace> Places { get; set; } = new()
    {
        new("Holtburg", 0xA9B4002A, 128.5f, 31.5f, 94.01f, -0.091f, -0.996f), // beside Novedion the Gem Seller, by the inn
        new("Shoushi", 0xDA55001D, 84f, 106f, 20.005f, 0.402f, 0.916f),
        new("Yaraq", 0x7D64001A, 81.5f, 33.5f, 12.005f, 0.393f, -0.920f),
        new("Sanamar", 0x33D9000C, 36f, 77.3f, 52.005f, 0.016f, -1f),
    };

    /// <summary>Places this mod once gave by default. A settings file that still has one gets today's in its stead; a place set by hand is left alone.</summary>
    private static readonly TrainerPlace[] formerly = { new("Holtburg", 0xA9B4001F, 84f, 154f, 66.005f, 0.915f, -0.403f) };

    public bool Renew()
    {
        bool changed = false;
        for (int i = 0; i < Places.Count; i++)
            if (formerly.Contains(Places[i]) && new TrainerSettings().Places.Find(x => x.Name == Places[i].Name) is { } now) { Places[i] = now; changed = true; }
        return changed;
    }
}

public sealed record TrainerPlace(string Name, uint Cell, float X, float Y, float Z, float W, float RotationZ);

public sealed class ElementalistSettings
{
    public List<DamageType> Elements { get; set; } = new() { DamageType.Fire, DamageType.Slash, DamageType.Bludgeon };
    public float Range { get; set; } = 5;
    public int[] Extra { get; set; } = { 2, 3, 4, 5, 6 };
    public float[] Damage { get; set; } = { 0.5f, 0.6f, 0.7f, 0.8f, 1f };
}
