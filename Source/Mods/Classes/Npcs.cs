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

    /// <summary>Trainers come with their landblock, as the townsfolk do.</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Landblock), "CreateWorldObjects")]
    private static void Populate(Landblock __instance) => Mod.Safely("trainers", () =>
    {
        foreach (var place in T.Places.Where(x => x.Cell >> 16 == __instance.Id.Landblock))
            __instance.EnqueueAction(new ActionEventDelegate(() => Mod.Safely("trainer", () => Place(place))));
    });

    /// <summary>How each place turned out since the start, for /classtrainer.</summary>
    private static readonly ConcurrentDictionary<string, string> outcome = new(StringComparer.OrdinalIgnoreCase);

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

    private static bool Place(TrainerPlace at)
    {
        foreach (var spot in Spots(at))
        {
            if (WorldObjectFactory.CreateNewWorldObject(T.WeenieClassId) is not { } trainer)
            {
                outcome[at.Name] = "couldn't be made";
                ModManager.Log($"Classes: the trainer for {at.Name} couldn't be made", ModManager.LogLevel.Error);
                return false;
            }
            trainer.Location = spot;
            if (trainer.EnterWorld())
            {
                outcome[at.Name] = $"came at {spot.ToLOCString()}";
                ModManager.Log($"Classes: trainer in {at.Name} at {spot.ToLOCString()}");
                return true;
            }
            trainer.Destroy();
        }
        outcome[at.Name] = "didn't fit";
        ModManager.Log($"Classes: the trainer doesn't fit at {at.Name}. Stand somewhere better and use /classtrainer here {at.Name}", ModManager.LogLevel.Warn);
        return false;
    }

    [CommandHandler("classtrainer", AccessLevel.Developer, CommandHandlerFlag.RequiresWorld, "Puts a class trainer where you stand, or takes one away.", "here <name> | remove <name>")]
    public static void HandleTrainer(Session session, params string[] parameters)
    {
        var player = session.Player;
        string verb = parameters.Length == 0 ? "" : parameters[0].ToLowerInvariant(), name = string.Join(" ", parameters.Skip(1)).Trim();
        if (verb is not ("here" or "remove") || name == "")
        {
            player.SendMessage("/classtrainer here <name>, or /classtrainer remove <name>. The name is what players are told, such as a town's.\n"
                + string.Join("\n", T.Places.Select(x => $"{x.Name}: {outcome.GetValueOrDefault(x.Name, "not yet, trainers come when someone first goes near")}")));
            return;
        }
        bool known = T.Places.RemoveAll(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) > 0;
        if (verb == "remove")
        {
            Mod.Save();
            player.SendMessage(known ? $"No trainer in {name} from the next start. /delete removes the one standing there." : $"There is no trainer called {name}.");
            return;
        }
        var p = player.Location;
        var at = new TrainerPlace(name, p.Cell, p.PositionX, p.PositionY, p.PositionZ, p.RotationW, p.RotationZ);
        T.Places.Add(at);
        Mod.Save();
        player.SendMessage((Place(at) ? $"A trainer is here now, called {name} in the list." : "Saved, but the trainer didn't fit here just now.")
            + (known ? " The old one stays until the next start; /delete removes it." : ""));
    }
}
