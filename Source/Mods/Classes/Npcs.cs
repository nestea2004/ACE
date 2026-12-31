using System.Collections.Concurrent;

namespace Classes;

/// <summary>Creatures this mod adds. They exist only in memory: nothing goes in the world or shard database.</summary>
[HarmonyPatch]
public static class Npcs
{
    private static readonly Dictionary<uint, Weenie> ours = new();

    private static TrainerSettings T => Mod.Settings.Trainers;

    public static void Inject()
    {
        Add(Trainer());
        Add(HavenPortal());
    }

    private static void Add(Weenie weenie)
    {
        ours[weenie.WeenieClassId] = weenie;
        DatabaseManager.World.weenieCache[weenie.WeenieClassId] = weenie;
        DatabaseManager.World.weenieClassNameToClassIdCache[weenie.ClassName] = weenie.WeenieClassId;
    }

    public static void Remove()
    {
        foreach (var weenie in ours.Values)
        {
            DatabaseManager.World.weenieCache.TryRemove(weenie.WeenieClassId, out _);
            DatabaseManager.World.weenieClassNameToClassIdCache.TryRemove(weenie.ClassName, out _);
        }
        ours.Clear();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(WorldDatabaseWithEntityCache), nameof(WorldDatabaseWithEntityCache.ClearWeenieCache))]
    private static void Cleared() => Mod.Safely("weenies", Inject);

    [HarmonyPostfix, HarmonyPatch(typeof(WorldObject), nameof(WorldObject.IsDynamicThatShouldPersistToShard))]
    private static void NeverSaved(WorldObject __instance, ref bool __result)
    {
        if (__instance is Fae || ours.ContainsKey(__instance.WeenieClassId)) __result = false;
    }

    private static Weenie Trainer() => new()
    {
        WeenieClassId = T.WeenieClassId,
        ClassName = "classtrainer",
        WeenieType = WeenieType.Creature,
        PropertiesInt = new Dictionary<PropertyInt, int>
        {
            [PropertyInt.ItemType] = (int)ItemType.Creature,
            [PropertyInt.CreatureType] = (int)CreatureType.Human,
            [PropertyInt.ItemsCapacity] = -1,
            [PropertyInt.ContainersCapacity] = -1,
            [PropertyInt.Mass] = 120,
            [PropertyInt.ItemUseable] = (int)Usable.Remote,
            [PropertyInt.Level] = 275,
            [PropertyInt.ArmorType] = 0,
            [PropertyInt.PhysicsState] = 2098200, // as other townsfolk
            [PropertyInt.RadarBlipColor] = (int)RadarColor.Yellow,
            [PropertyInt.ShowableOnRadar] = (int)RadarBehavior.ShowAlways,
            [PropertyInt.PlayerKillerStatus] = (int)PlayerKillerStatus.RubberGlue,
        },
        PropertiesBool = new Dictionary<PropertyBool, bool>
        {
            [PropertyBool.Stuck] = true,
            [PropertyBool.ReportCollisions] = true,
            [PropertyBool.Ethereal] = false,
            [PropertyBool.Attackable] = false,
            [PropertyBool.ReportCollisionsAsEnvironment] = true,
            [PropertyBool.AiImmobile] = true,
        },
        PropertiesFloat = new Dictionary<PropertyFloat, double>
        {
            [PropertyFloat.TimeToRot] = -1,
            [PropertyFloat.HeartbeatInterval] = 5,
            [PropertyFloat.HeartbeatTimestamp] = 0,
            [PropertyFloat.UseRadius] = 3,
            [PropertyFloat.ObviousRadarRange] = 10,
        },
        PropertiesString = new Dictionary<PropertyString, string>
        {
            [PropertyString.Name] = T.Name,
            [PropertyString.Sex] = "Female",
            [PropertyString.HeritageGroup] = "Aluvian",
            [PropertyString.Template] = "Class Trainer",
        },
        // The looks of Magus Guthima the Wise (692).
        PropertiesDID = new Dictionary<PropertyDataId, uint>
        {
            [PropertyDataId.Setup] = 0x0200004E,
            [PropertyDataId.MotionTable] = 0x09000001,
            [PropertyDataId.SoundTable] = 0x20000002,
            [PropertyDataId.CombatTable] = 0x30000000,
            [PropertyDataId.Icon] = 0x06001036,
        },
        PropertiesAttribute = Enum.GetValues<PropertyAttribute>().Where(x => x != PropertyAttribute.Undef).ToDictionary(x => x, _ => new PropertiesAttribute { InitLevel = 100 }),
        PropertiesAttribute2nd = new Dictionary<PropertyAttribute2nd, PropertiesAttribute2nd>
        {
            [PropertyAttribute2nd.MaxHealth] = new() { InitLevel = 200, CurrentLevel = 250 },
            [PropertyAttribute2nd.MaxStamina] = new() { InitLevel = 200, CurrentLevel = 300 },
            [PropertyAttribute2nd.MaxMana] = new() { InitLevel = 200, CurrentLevel = 300 },
        },
        PropertiesCreateList = new List<PropertiesCreateList>
        {
            new() { DestinationType = DestinationType.Wield, WeenieClassId = 134, Palette = 14, Shade = 1 }, // tunic
            new() { DestinationType = DestinationType.Wield, WeenieClassId = 127, Palette = 9, Shade = 0.5f }, // pants
            new() { DestinationType = DestinationType.Wield, WeenieClassId = 132, Palette = 9, Shade = 0.5f }, // shoes
        },
    };

    /// <summary>The game's own portal to Adventurer's Haven (2080): any level, and the same look. It only stands elsewhere.</summary>
    private static Weenie HavenPortal() => new()
    {
        WeenieClassId = T.PortalWeenieClassId,
        ClassName = "classhavenportal",
        WeenieType = WeenieType.Portal,
        PropertiesInt = new Dictionary<PropertyInt, int>
        {
            [PropertyInt.ItemType] = (int)ItemType.Portal,
            [PropertyInt.ItemUseable] = (int)Usable.Remote,
            [PropertyInt.PhysicsState] = 3084,
            [PropertyInt.PortalBitmask] = (int)PortalBitmask.Unrestricted,
            [PropertyInt.ShowableOnRadar] = (int)RadarBehavior.ShowAlways,
        },
        PropertiesBool = new Dictionary<PropertyBool, bool>
        {
            [PropertyBool.Stuck] = true,
            [PropertyBool.IgnoreCollisions] = false,
            [PropertyBool.ReportCollisions] = true,
            [PropertyBool.Ethereal] = true,
            [PropertyBool.LightsStatus] = true,
        },
        PropertiesFloat = new Dictionary<PropertyFloat, double>
        {
            [PropertyFloat.TimeToRot] = -1,
            [PropertyFloat.UseRadius] = -0.1,
        },
        PropertiesString = new Dictionary<PropertyString, string> { [PropertyString.Name] = "Adventurer's Haven" },
        PropertiesDID = new Dictionary<PropertyDataId, uint>
        {
            [PropertyDataId.Setup] = 0x020001B3,
            [PropertyDataId.MotionTable] = 0x09000003,
            [PropertyDataId.Icon] = 0x0600106B,
        },
        PropertiesPosition = new Dictionary<PositionType, PropertiesPosition>
        {
            [PositionType.Destination] = new() { ObjCellId = 0x01AC010C, PositionX = 10.28f, PositionY = -19.9f, PositionZ = 0, RotationW = 0.709017f, RotationZ = -0.705191f },
        },
    };

    /// <summary>Where players find a portal to the trainers, or nothing if the trainers or the portals aren't there.</summary>
    public static string PortalsTo() => T.Portals.Count == 0 || !T.Places.Exists(x => x.Cell >> 16 == 0x01AC) ? ""
        : $"Portals to Adventurer's Haven are in {string.Join(", ", T.Portals.Select(x => x.Name))}.";

    /// <summary>Using a trainer tells a newcomer the classes, and offers anyone else the next tier.</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Creature), nameof(Creature.ActOnUse))]
    private static void Used(Creature __instance, WorldObject worldObject)
    {
        if (__instance.WeenieClassId != T.WeenieClassId || worldObject is not Player player) return;
        Mod.Safely("trainer", () =>
        {
            Commands.Mine(player);
            if (Tiers.Of(player) == ClassId.None) { player.SendMessage(Commands.List()); return; }
            int tier = Tiers.Tier(player);
            if (tier < Mod.Settings.Tiers.Count && Mod.Settings.Tiers[tier].Level <= (player.Level ?? 1)) Commands.Buy(player);
        });
    }

    /// <summary>Trainers and portals come with their landblock, as the townsfolk do.</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Landblock), "CreateWorldObjects")]
    private static void Populate(Landblock __instance) => Mod.Safely("trainers", () =>
    {
        foreach (var (kind, places) in new[] { (Trainers, T.Places), (Portals, T.Portals) })
            foreach (var place in places.Where(x => x.Cell >> 16 == __instance.Id.Landblock).ToList())
                __instance.EnqueueAction(new ActionEventDelegate(() => Mod.Safely(kind.What, () => Place(kind, place))));
    });

    /// <summary>What stands at a list of places, and the command for it.</summary>
    private sealed record Kind(string What, string Command, Func<uint> Weenie, Func<List<TrainerPlace>> Places)
    {
        /// <summary>How each place turned out since the start.</summary>
        public readonly ConcurrentDictionary<string, string> Outcome = new(StringComparer.OrdinalIgnoreCase);
    }
    private static readonly Kind Trainers = new("class trainer", "classtrainer", () => T.WeenieClassId, () => T.Places);
    private static readonly Kind Portals = new("Haven portal", "havenportal", () => T.PortalWeenieClassId, () => T.Portals);

    /// <summary>The spot itself, then around it: something may already stand there.</summary>
    public static IEnumerable<Position> Spots(TrainerPlace at)
    {
        yield return new Position(at.Cell, at.X, at.Y, at.Z, 0, 0, at.RotationZ, at.W);
        if ((at.Cell & 0xFFFF) >= 0x100) yield break; // indoors: next to it may be a wall or another room
        foreach (float far in new[] { 1.5f, 3f })
            for (int i = 0; i < 8; i++)
            {
                float x = at.X + far * MathF.Cos(i * MathF.PI / 4), y = at.Y + far * MathF.Sin(i * MathF.PI / 4);
                if (x is > 0 and < 192 && y is > 0 and < 192) yield return new Position(at.Cell & 0xFFFF0000, x, y, at.Z, 0, 0, at.RotationZ, at.W);
            }
    }

    private static bool Place(Kind kind, TrainerPlace at)
    {
        foreach (var spot in Spots(at))
        {
            if (WorldObjectFactory.CreateNewWorldObject(kind.Weenie()) is not { } made)
            {
                kind.Outcome[at.Name] = "couldn't be made";
                ModManager.Log($"Classes: the {kind.What} for {at.Name} couldn't be made", ModManager.LogLevel.Error);
                return false;
            }
            made.Location = spot;
            if (made.EnterWorld())
            {
                kind.Outcome[at.Name] = $"came at {spot.ToLOCString()}";
                ModManager.Log($"Classes: {kind.What} in {at.Name} at {spot.ToLOCString()}");
                return true;
            }
            made.Destroy();
        }
        kind.Outcome[at.Name] = "didn't fit";
        ModManager.Log($"Classes: the {kind.What} doesn't fit at {at.Name}. Stand somewhere better and use /{kind.Command} here {at.Name}", ModManager.LogLevel.Warn);
        return false;
    }

    [CommandHandler("classtrainer", AccessLevel.Developer, CommandHandlerFlag.RequiresWorld, "Puts a class trainer where you stand, or takes one away.", "here <name> | remove <name>")]
    public static void HandleTrainer(Session session, params string[] parameters) => Handle(Trainers, session.Player, parameters);

    [CommandHandler("havenportal", AccessLevel.Developer, CommandHandlerFlag.RequiresWorld, "Puts a portal to Adventurer's Haven where you stand, or takes one away.", "here <name> | remove <name>")]
    public static void HandlePortal(Session session, params string[] parameters) => Handle(Portals, session.Player, parameters);

    private static void Handle(Kind kind, Player player, string[] parameters)
    {
        var places = kind.Places();
        string verb = parameters.Length == 0 ? "" : parameters[0].ToLowerInvariant(), name = string.Join(" ", parameters.Skip(1)).Trim();
        if (verb is not ("here" or "remove") || name == "")
        {
            player.SendMessage($"/{kind.Command} here <name>, or /{kind.Command} remove <name>. The name is what players are told, such as a town's.\n"
                + string.Join("\n", places.Select(x => $"{x.Name}: {kind.Outcome.GetValueOrDefault(x.Name, "not yet, it comes when someone first goes near")}")));
            return;
        }
        bool known = places.RemoveAll(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) > 0;
        if (verb == "remove")
        {
            Mod.Save();
            player.SendMessage(known ? $"No {kind.What} in {name} from the next start. /delete removes the one standing there." : $"There is no {kind.What} called {name}.");
            return;
        }
        var p = player.Location;
        var at = new TrainerPlace(name, p.Cell, p.PositionX, p.PositionY, p.PositionZ, p.RotationW, p.RotationZ);
        places.Add(at);
        Mod.Save();
        player.SendMessage((Place(kind, at) ? $"A {kind.What} is here now, called {name} in the list." : $"Saved, but the {kind.What} didn't fit here just now.")
            + (known ? " The old one stays until the next start; /delete removes it." : ""));
    }
}
