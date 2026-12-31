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
    /// <summary>In the hall behind the first door of Adventurer's Haven, looking at whoever comes in.</summary>
    public List<TrainerPlace> Places { get; set; } = new() { new("Adventurer's Haven", 0x01AC0117, 33.5f, -18f, 0.005f, 0.7071f, 0.7071f) };

    public uint PortalWeenieClassId { get; set; } = 900917;
    /// <summary>Portals to Adventurer's Haven, which is a long and dangerous run otherwise. An empty list takes them all away.</summary>
    public List<TrainerPlace> Portals { get; set; } = new()
    {
        // At least 5 m from doors and townsfolk, so that nobody walks into one by accident.
        new("Holtburg", 0xA9B4002A, 137f, 31.5f, 94f, 1f, 0f), // by the inn, 12 m east of Novedion the Gem Seller
        new("Shoushi", 0xDA55001D, 84f, 114f, 20f, 1f, 0f),
        new("Yaraq", 0x7D64001A, 82f, 42f, 12f, 1f, 0f),
        new("Sanamar", 0x33D9000C, 40f, 77f, 52f, 1f, 0f),
    };

    /// <summary>
    /// False in a settings file from when the trainers stood in the towns. Its places give way to today's, those set by hand too.
    /// The file itself changes only when a command saves it, which writes true.
    /// </summary>
    public bool InHaven { get; set; }

    public void Renew()
    {
        if (InHaven) return;
        Places = new TrainerSettings().Places;
        InHaven = true;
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
