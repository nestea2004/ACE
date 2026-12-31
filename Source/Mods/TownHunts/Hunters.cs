using System.Collections.Concurrent;
using ACE.Server.Network.GameEvent.Events;

namespace TownHunts;

/// <summary>The townsfolk who give the hunts. They exist only in memory: nothing goes in the world or shard database.</summary>
[HarmonyPatch]
public static class Hunters
{
    private static readonly Dictionary<uint, (Weenie Weenie, Hunt Hunt)> ours = new();

    public static void Inject()
    {
        uint next = Mod.Settings.FirstWeenieClassId;
        foreach (var hunt in Mod.Settings.Hunts)
        {
            var weenie = Hunter(next++, hunt);
            ours[weenie.WeenieClassId] = (weenie, hunt);
            DatabaseManager.World.weenieCache[weenie.WeenieClassId] = weenie;
            DatabaseManager.World.weenieClassNameToClassIdCache[weenie.ClassName] = weenie.WeenieClassId;
        }
    }

    public static void Remove()
    {
        foreach (var (weenie, _) in ours.Values)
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
        if (ours.ContainsKey(__instance.WeenieClassId)) __result = false;
    }

    private static Weenie Hunter(uint number, Hunt hunt) => new()
    {
        WeenieClassId = number,
        ClassName = $"townhunter{hunt.Id.ToLowerInvariant()}",
        WeenieType = WeenieType.Creature,
        PropertiesInt = new Dictionary<PropertyInt, int>
        {
            [PropertyInt.ItemType] = (int)ItemType.Creature,
            [PropertyInt.CreatureType] = (int)CreatureType.Human,
            [PropertyInt.ItemsCapacity] = -1,
            [PropertyInt.ContainersCapacity] = -1,
            [PropertyInt.Mass] = 120,
            [PropertyInt.ItemUseable] = (int)Usable.Remote,
            [PropertyInt.Level] = 80,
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
            [PropertyString.Name] = hunt.HunterName,
            [PropertyString.Sex] = "Male",
            [PropertyString.HeritageGroup] = hunt.Wears.Contains(Defaults.AmuliCoat) ? "Gharu'ndim" : hunt.Wears.Contains(Defaults.KoujiaBreastplate) ? "Sho" : "Aluvian",
            [PropertyString.Template] = "Hunter",
        },
        PropertiesDID = new Dictionary<PropertyDataId, uint>
        {
            [PropertyDataId.Setup] = 0x02000001,
            [PropertyDataId.MotionTable] = 0x09000001,
            [PropertyDataId.SoundTable] = 0x20000001,
            [PropertyDataId.CombatTable] = 0x30000000,
            [PropertyDataId.Icon] = 0x06001036,
        },
        PropertiesAttribute = Enum.GetValues<PropertyAttribute>().Where(x => x != PropertyAttribute.Undef).ToDictionary(x => x, _ => new PropertiesAttribute { InitLevel = 200 }),
        PropertiesAttribute2nd = new Dictionary<PropertyAttribute2nd, PropertiesAttribute2nd>
        {
            [PropertyAttribute2nd.MaxHealth] = new() { InitLevel = 200, CurrentLevel = 300 },
            [PropertyAttribute2nd.MaxStamina] = new() { InitLevel = 200, CurrentLevel = 400 },
            [PropertyAttribute2nd.MaxMana] = new() { InitLevel = 200, CurrentLevel = 400 },
        },
        PropertiesCreateList = hunt.Wears.Select(x => new PropertiesCreateList { DestinationType = DestinationType.Wield, WeenieClassId = x }).ToList(),
    };

    private static void Tell(Creature hunter, Player player, string text) =>
        player.Session.Network.EnqueueSend(new GameEventTell(hunter, text, player, ChatMessageType.Tell));

    /// <summary>One use does whatever comes next: takes the hunt, tells how it stands, or pays.</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Creature), nameof(Creature.ActOnUse))]
    private static void Used(Creature __instance, WorldObject worldObject)
    {
        if (worldObject is Player player && ours.TryGetValue(__instance.WeenieClassId, out var hunter))
            Mod.Safely("hunter", () => Tell(__instance, player, Talk(player, hunter.Hunt)));
    }

    public static string Talk(Player player, Hunt hunt)
    {
        if (Progress.Kills(player, hunt) is { } kills)
            return kills < hunt.Kills ? $"You have {kills} of {hunt.Kills} {hunt.Monsters}. Come back when you have them all." : Pay(player, hunt);
        if ((player.Level ?? 1) < hunt.Level) return $"The {hunt.Monsters} here would be the end of you. Come back at level {hunt.Level}.";
        if (Progress.Outgrown(player, hunt)) return "You are far too good for this hunt now. Leave it to the young ones.";
        if (Progress.Wait(player, hunt) is { Ticks: > 0 } wait) return $"Well hunted. I'll have work for you again in {Commands.Span(wait)}.";
        Progress.Start(player, hunt);
        return $"Kill {hunt.Kills} {hunt.Monsters} of level {hunt.MinMonsterLevel} or more. There are plenty near {hunt.Town}, but any of them will do. "
            + $"Then come back to me for {Commands.Reward(player, hunt)}.";
    }

    private static string Pay(Player player, Hunt hunt)
    {
        bool first = Progress.TimesDone(player, hunt) == 0;
        var items = Rewards.Notes(hunt.Pyreals);
        if (first) items.AddRange(hunt.Armor.Select(x => Rewards.Armor(hunt, x)).Where(x => x is not null));
        long xp = Rewards.Xp(player, hunt, first);
        if (!Rewards.Give(player, items)) return "Your reward is ready, but you can't carry it.";
        Progress.Finish(player, hunt);
        if (xp > 0) player.GrantXP(xp, XpType.Quest, ShareType.Allegiance);
        string thanks = "Well hunted! Here is your reward.";
        if (hunt.Weapon && Progress.Weapon(player) == Progress.WeaponChoice.NotYet)
        {
            Progress.SetWeapon(player, Progress.WeaponChoice.Open);
            thanks += " And you have earned a weapon of your choice. Type /hunt weapon to pick it.";
        }
        // Now, not in a few minutes: a crash in between would let the same hunt pay twice.
        player.SavePlayerToDatabase();
        return thanks;
    }

    /// <summary>Hunters come with their landblock, as the townsfolk do.</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Landblock), "CreateWorldObjects")]
    private static void Populate(Landblock __instance) => Mod.Safely("hunters", () =>
    {
        foreach (var (number, (_, hunt)) in ours.Where(x => x.Value.Hunt.At.Cell >> 16 == __instance.Id.Landblock))
            __instance.EnqueueAction(new ActionEventDelegate(() => Mod.Safely("hunter", () => Stand(number, hunt))));
    });

    /// <summary>How each place turned out since the start, for /hunter.</summary>
    public static readonly ConcurrentDictionary<string, string> Outcome = new();

    /// <summary>The spot itself, then around it: something may already stand there.</summary>
    private static IEnumerable<Position> Spots(Place at)
    {
        yield return new Position(at.Cell, at.X, at.Y, at.Z, 0, 0, at.RotationZ, at.W);
        if ((at.Cell & 0xFFFF) >= 0x100) yield break; // indoors: next to it may be a wall or another room
        foreach (float far in new[] { 1.5f, 3f, 5f })
            for (int i = 0; i < 8; i++)
            {
                float x = at.X + far * MathF.Cos(i * MathF.PI / 4), y = at.Y + far * MathF.Sin(i * MathF.PI / 4);
                if (x is > 0 and < 192 && y is > 0 and < 192) yield return new Position(at.Cell & 0xFFFF0000, x, y, at.Z, 0, 0, at.RotationZ, at.W);
            }
    }

    public static bool Stand(uint number, Hunt hunt)
    {
        foreach (var spot in Spots(hunt.At))
        {
            if (WorldObjectFactory.CreateNewWorldObject(number) is not { } hunter)
            {
                Outcome[hunt.Id] = "couldn't be made";
                ModManager.Log($"TownHunts: the hunter for {hunt.Town} couldn't be made", ModManager.LogLevel.Error);
                return false;
            }
            hunter.Location = spot;
            if (hunter.EnterWorld())
            {
                Outcome[hunt.Id] = $"came at {hunter.Location.ToLOCString()}";
                ModManager.Log($"TownHunts: hunter in {hunt.Town} at {hunter.Location.ToLOCString()}");
                return true;
            }
            hunter.Destroy();
        }
        Outcome[hunt.Id] = "didn't fit";
        ModManager.Log($"TownHunts: the hunter doesn't fit in {hunt.Town}. Stand somewhere better and use /hunter here {hunt.Id}", ModManager.LogLevel.Warn);
        return false;
    }

    public static uint NumberOf(Hunt hunt) => ours.First(x => x.Value.Hunt == hunt).Key;
}
