// Runs the TownHunts mod's rules inside the server's own code. Needs no DAT files or database.
// Usage: TownHunts.Tests <mods directory that holds TownHunts> [loader] (a scratch one: its Settings.json is reset)
using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using ACE.Common;
using ACE.Database;
using ACE.Entity;
using ACE.Entity.Enum;
using ACE.Entity.Enum.Properties;
using ACE.Entity.Models;
using ACE.Server.Command;
using ACE.Server.Entity;
using ACE.Server.Entity.Actions;
using ACE.Server.Managers;
using ACE.Server.Mods;
using ACE.Server.Network;
using ACE.Server.Network.Managers;
using ACE.Server.WorldObjects;
using HarmonyLib;
using TownHunts;

if (args.Length is not (1 or 2) || !File.Exists(Path.Combine(args[0], "TownHunts", "TownHunts.dll")))
{
    Console.Error.WriteLine("Usage: TownHunts.Tests <mods directory that holds TownHunts> [loader]");
    return 2;
}
System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
Environment.SetEnvironmentVariable("ACE_NONINTERACTIVE_CONSOLE", "True");
int failed = 0;
void Check(string what, object expected, object actual)
{
    bool ok = Equals(Convert.ToString(expected), Convert.ToString(actual));
    if (!ok) failed++;
    Console.WriteLine($"{(ok ? "ok   " : "WRONG")} {what}: {actual}{(ok ? "" : $", expected {expected}")}");
}

var config = new MasterConfiguration();
config.Server.ModsDirectory = Path.GetFullPath(args[0]);
ConfigManager.Initialize(config);
CommandManager.Initialize();
DatabaseManager.World.weenieCache[99999] = null;
foreach (string portal in Enumerable.Range(1, 5).SelectMany(i => new[] { $"portalpkarenanew{i}", $"portalpklarenanew{i}" }).Append("portalmarketplace"))
    DatabaseManager.World.weenieClassNameToClassIdCache[portal] = 99999;
foreach (var (wcid, name) in Defaults.Hunts().SelectMany(x => x.Armor).Distinct().Select(x => (x, $"Piece {x}")))
    DatabaseManager.World.weenieCache[wcid] = new Weenie { WeenieClassId = wcid, ClassName = name, WeenieType = WeenieType.Clothing, PropertiesString = new Dictionary<PropertyString, string> { [PropertyString.Name] = name } };

// Harmony mixes up two copies of a mod in one process, so the server's own loader is tried in a run by itself.
if (args.Length > 1)
{
    File.Delete(Path.Combine(args[0], "TownHunts", "Settings.json"));
    ModManager.Mods = ModManager.LoadMods(ModManager.ModPath);
    var mod = ModManager.Mods.Single(m => m.Meta.Name == "TownHunts");
    mod.Initialize();
    mod.Enable();
    Check("the server's loader", ModStatus.Active, mod.Status);
    typeof(WorldManager).GetProperty(nameof(WorldManager.WorldStatus)).SetValue(null, WorldManager.WorldStatusState.Open);
    Thread.Sleep(1500);
    foreach (string word in new[] { "hunt", "hunter" }) Check($"/{word}", 1, CommandManager.GetCommandByName(word).Count());
    Check("wrote its settings", true, File.Exists(Path.Combine(args[0], "TownHunts", "Settings.json")));
    mod.Disable();
    Check("the hunters go with it", false, DatabaseManager.World.weenieCache.ContainsKey(901000));
    return failed;
}

// The settings it starts with.
File.Delete(Mod.SettingsPath);
new Mod().Initialize();
string written = File.ReadAllText(Mod.SettingsPath);
Mod.Load();
Check("settings read back as written", true, written == System.Text.Json.JsonSerializer.Serialize(Mod.Settings, Mod.json));
var hunts = Mod.Settings.Hunts;
Check("hunts", 18, hunts.Count);
Check("each has its own Id", 18, hunts.Select(x => x.Id).Distinct().Count());
Check("three at each level", "5x3 12x3 20x3 30x3 40x3 50x3", string.Join(" ", hunts.GroupBy(x => x.Level).OrderBy(x => x.Key).Select(x => $"{x.Key}x{x.Count()}")));
Check("pyreals from a D note to an MMD", "50000 to 250000", $"{hunts.Min(x => x.Pyreals)} to {hunts.Max(x => x.Pyreals)}");
Check("each has monsters, kills, armor and a place", true, hunts.All(x => x.Kinds.Count > 0 && x.Kills > 0 && x.Armor.Count > 0 && x.ArmorLevel > 0 && x.At.Cell != 0));
Check("facings are whole turns", true, hunts.All(x => Math.Abs(x.At.W * x.At.W + x.At.RotationZ * x.At.RotationZ - 1) < 0.01));
Check("armor gets better with level", true, hunts.GroupBy(x => x.Wears[0]).All(g => g.OrderBy(x => x.Level).Zip(g.OrderBy(x => x.Level).Skip(1)).All(p => p.First.ArmorLevel < p.Second.ArmorLevel)));
Check("each region completes its set", "2 4 3", string.Join(" ", hunts.Select(x => x.Wears).Distinct().GroupBy(x => x[0]).Select(g => hunts.Where(h => h.Wears[0] == g.Key).SelectMany(h => h.Armor).Distinct().Count())));
Check("weapon kinds", 13, Mod.Settings.Weapon.Kinds.Count);
Check("the hunters are known", 18, Enumerable.Range(901000, 18).Count(x => DatabaseManager.World.GetCachedWeenie((uint)x)?.ClassName.StartsWith("townhunter") == true));

var stub = new Harmony("townhunts.tests");
void Stub(MethodBase what, string with) => stub.Patch(what, new HarmonyMethod(typeof(Stubs), with) { priority = Priority.Last });
Stub(AccessTools.Method(typeof(ModManager), "Log"), nameof(Stubs.Fault));
Stub(AccessTools.Method(typeof(Player), "SendMessage"), nameof(Stubs.Hear));
Stub(AccessTools.Method(typeof(Player), "EnqueueAction"), nameof(Stubs.Now));
Stub(AccessTools.Method(typeof(Player), "SavePlayerToDatabase"), nameof(Stubs.Saved));
Stub(AccessTools.Method(typeof(Player), "GrantXP", [typeof(long), typeof(XpType), typeof(ShareType)]), nameof(Stubs.Xp));
Stub(AccessTools.Method(typeof(Player), "GetXPBetweenLevels"), nameof(Stubs.LevelXp));
Stub(AccessTools.Method(typeof(Rewards), "Notes"), nameof(Stubs.Notes));
Stub(AccessTools.Method(typeof(Rewards), "Armor"), nameof(Stubs.Armor));
Stub(AccessTools.Method(typeof(Rewards), "Give"), nameof(Stubs.Give));
Stub(AccessTools.Method(typeof(Fellowship), "WithinRange"), nameof(Stubs.Near));
Stub(AccessTools.Method(typeof(DamageHistoryInfo), "TryGetAttacker"), nameof(Stubs.Attacker));
Stub(AccessTools.Method(typeof(DamageHistoryInfo), "TryGetPetOwner"), nameof(Stubs.Owner));

uint next = 0x50000001;
T Make<T>(CreatureType kind = CreatureType.Human, int level = 1) where T : Creature
{
    var o = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    var w = new Weenie { WeenieClassId = 1, WeenieType = WeenieType.Creature };
    void Set(string name, object value) => AccessTools.Field(typeof(WorldObject), $"<{name}>k__BackingField").SetValue(o, value);
    Set("Weenie", w);
    Set("Biota", ACE.Entity.Adapter.WeenieConverter.ConvertToBiota(w, next, false, true));
    Set("Guid", new ObjectGuid(next++));
    AccessTools.Method(typeof(WorldObject), "InitializePropertyDictionaries").Invoke(o, null);
    for (var type = o.GetType(); type != typeof(object); type = type.BaseType)
        foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            if (f.GetValue(o) is null && f.FieldType.GetConstructor(Type.EmptyTypes) is { } make && (f.FieldType.Name.StartsWith("Dictionary") || f.FieldType == typeof(ReaderWriterLockSlim)))
                f.SetValue(o, make.Invoke(null));
    o.SetProperty(PropertyInt.CreatureType, (int)kind);
    o.SetProperty(PropertyInt.Level, level);
    return o;
}
Player Someone(int level)
{
    var p = Make<Player>(level: level);
    AccessTools.Field(typeof(Player), "<Character>k__BackingField").SetValue(p, new ACE.Database.Models.Shard.Character { Id = p.Guid.Full, Name = "Test" });
    AccessTools.Field(typeof(Creature), "_questManager").SetValue(p, new ACE.Server.Managers.QuestManager(p));
    p.ContractManager = new ACE.Server.WorldObjects.Managers.ContractManager(p);
    return p;
}
Hunt At(string id) => hunts.Single(x => x.Id == id);
void Dies(Creature dead, params (Player Who, bool Pet, float Damage)[] by)
{
    dead.DamageHistory = new DamageHistory(dead);
    Stubs.By.Clear();
    foreach (var (who, pet, damage) in by)
    {
        var info = (DamageHistoryInfo)RuntimeHelpers.GetUninitializedObject(typeof(DamageHistoryInfo));
        info.TotalDamage = damage;
        if (pet) AccessTools.Field(typeof(DamageHistoryInfo), "PetOwner").SetValue(info, new WeakReference<Player>(who));
        Stubs.By[info] = (who, pet);
        dead.DamageHistory.TotalDamage[new ObjectGuid(next++)] = info;
    }
    AccessTools.Method(typeof(Kills), "Died").Invoke(null, [dead]);
}
Creature Drudge(int level = 8) => Make<Creature>(CreatureType.Drudge, level);

// Taking a hunt.
var holtburg = At("Holtburg");
var a = Someone(4);
Check("level 4 is sent away", true, Hunters.Talk(a, holtburg).Contains("Come back at level 5")); Check("  not on it", null, Progress.Kills(a, holtburg));
Dies(Drudge(), (a, false, 10)); Check("  kills before it don't count", null, Progress.Kills(a, holtburg));
a.SetProperty(PropertyInt.Level, 5);
Check("level 5 takes it", true, Hunters.Talk(a, holtburg).StartsWith("Kill 10 drudges of level 4 or more")); Check("  at none", 0, Progress.Kills(a, holtburg));

// What counts.
Dies(Drudge(), (a, false, 10)); Check("a drudge", 1, Progress.Kills(a, holtburg));
Dies(Drudge(3), (a, false, 10)); Check("too weak a drudge", 1, Progress.Kills(a, holtburg));
Dies(Make<Creature>(CreatureType.Mosswart, 8), (a, false, 10)); Check("a mosswart", 1, Progress.Kills(a, holtburg));
Dies(Drudge(), (a, true, 10)); Check("by a pet", 2, Progress.Kills(a, holtburg));
Dies(Drudge(), (a, false, 10), (a, true, 10)); Check("by both, once", 3, Progress.Kills(a, holtburg));
Dies(Drudge(), (a, false, 0)); Check("without hurting it", 3, Progress.Kills(a, holtburg));
var handled = Drudge(); handled.onDeathEntered = true; Dies(handled, (a, false, 10)); Check("a death already dealt with", 3, Progress.Kills(a, holtburg));
var b = Someone(5); var c = Someone(5); Hunters.Talk(b, holtburg);
a.Fellowship = b.Fellowship = c.Fellowship = (Fellowship)RuntimeHelpers.GetUninitializedObject(typeof(Fellowship));
Stubs.Fellows = [b, c];
Dies(Drudge(), (a, false, 10)); Check("a fellow's kill, for the killer", 4, Progress.Kills(a, holtburg)); Check("  for a fellow on the hunt", 1, Progress.Kills(b, holtburg)); Check("  for a fellow who isn't", null, Progress.Kills(c, holtburg));
Mod.Settings.ShareWithFellowship = false; Dies(Drudge(), (a, false, 10)); Check("sharing turned off", "5, 1", $"{Progress.Kills(a, holtburg)}, {Progress.Kills(b, holtburg)}"); Mod.Settings.ShareWithFellowship = true;
Check("too early", true, Hunters.Talk(a, holtburg).StartsWith("You have 5 of 10 drudges")); Check("  nothing given", 0, Stubs.Given.Count);

// Being paid.
for (int i = 0; i < 7; i++) Dies(Drudge(), (a, false, 10));
Check("stops at the number asked", 10, Progress.Kills(a, holtburg)); Check("  and says so", true, Stubs.Said.Any(x => x.Contains("Go back to the Drudge Hunter in Holtburg")));
Stubs.Room = false;
Check("no room", true, Hunters.Talk(a, holtburg).Contains("can't carry it")); Check("  keeps the kills", 10, Progress.Kills(a, holtburg)); Check("  no experience", 0, Stubs.Experience);
Stubs.Room = true;
Check("paid", true, Hunters.Talk(a, holtburg).StartsWith("Well hunted! Here is your reward")); Check("  notes and armor", "50000 6044", string.Join(" ", Stubs.Given)); Check("  one level", 1000, Stubs.Experience);
Check("  saved at once", 1, Stubs.Saves); Check("  done once", 1, Progress.TimesDone(a, holtburg)); Check("  weapon to pick", Progress.WeaponChoice.Open, Progress.Weapon(a));
Check("then a wait", true, Hunters.Talk(a, holtburg).Contains("again in 19 h 59 min") || Hunters.Talk(a, holtburg).Contains("again in 20 h")); Check("  not on it", null, Progress.Kills(a, holtburg));

// Again.
Mod.Settings.RepeatHours = 0; Stubs.Clear();
Progress.SetWeapon(a, Progress.WeaponChoice.Taken);
Hunters.Talk(a, holtburg); Progress.SetKills(a, holtburg, 10); Hunters.Talk(a, holtburg);
Check("a repeat gives notes only", "50000", string.Join(" ", Stubs.Given)); Check("  half a level", 500, Stubs.Experience); Check("  no second weapon", Progress.WeaponChoice.Taken, Progress.Weapon(a));
Stubs.Clear(); a.SetProperty(PropertyInt.Level, 60);
var shoushi = At("Shoushi"); Hunters.Talk(a, shoushi); Progress.SetKills(a, shoushi, 10); Hunters.Talk(a, shoushi);
Check("another hunt has its own armor", "50000 6003", string.Join(" ", Stubs.Given)); Check("  experience as for level 15", 15, Stubs.AskedLevel);
a.SetProperty(PropertyInt.Level, 81);
Check("past level 80 no repeats", true, Hunters.Talk(a, holtburg).Contains("too good")); Check("  but a new one, once", true, Hunters.Talk(a, At("Yaraq")).StartsWith("Kill 10 skeletons"));

// The command.
string Said(Player p, params string[] words) { Stubs.Said.Clear(); Commands.Handle(new Fake(p).Session, words); return string.Join("\n", Stubs.Said); }
Check("/hunt list has every hunt", 19, Said(b, "list").Split('\n').Length);
Check("/hunt shows progress, shared kills included", true, Said(b).Contains("10 drudges, 8 of 10"));
Check("/hunt weapon before earning it", true, Said(b, "weapon").StartsWith("You earn a weapon")); Check("  after having it", "You have had your weapon.", Said(a, "weapon"));
Progress.SetWeapon(b, Progress.WeaponChoice.Open);
Check("  lists the kinds", true, Said(b, "weapon").Contains("Two-hander")); Check("  asks for the element", "Which element? Two-hander: fire, frost, acid, lightning.", Said(b, "weapon", "twohander"));

// Settings a person has broken.
File.WriteAllText(Mod.SettingsPath, "{ \"RepeatHours\": 3, \"Hunts\": [ { \"Id\": \"Mine\", \"Kills\": 2 } ] }"); Mod.Load();
Check("a list in the file replaces the built-in one", "3, 1", $"{Mod.Settings.RepeatHours}, {Mod.Settings.Hunts.Count}");
Check("no faults so far", 0, Stubs.Faults.Count); foreach (var x in Stubs.Faults) Console.WriteLine("     " + x);
File.WriteAllText(Mod.SettingsPath, "{ nonsense"); Mod.Load();
Check("an unreadable file", 18, Mod.Settings.Hunts.Count); Check("  is reported", 1, Stubs.Faults.Count); Check("  and left alone", "{ nonsense", File.ReadAllText(Mod.SettingsPath));
File.Delete(Mod.SettingsPath);
Console.WriteLine(failed == 0 ? "All good." : $"{failed} WRONG");
return failed;

sealed class Fake
{
    public readonly Session Session = (Session)RuntimeHelpers.GetUninitializedObject(typeof(Session));
    public Fake(Player player) => AccessTools.Property(typeof(Session), "Player").SetValue(Session, player);
}

static class Stubs
{
    public static readonly List<string> Said = new(), Faults = new(), Given = new();
    public static readonly Dictionary<DamageHistoryInfo, (Player Who, bool Pet)> By = new(ReferenceEqualityComparer.Instance);
    public static List<Player> Fellows = [];
    public static bool Room = true;
    public static long Experience;
    public static int Saves, AskedLevel;
    private static List<string> offered = new();
    public static void Clear() { Said.Clear(); Given.Clear(); Experience = 0; Saves = 0; }
    public static bool Fault(string message) { Faults.Add(message); return false; }
    public static bool Hear(string msg) { Said.Add(msg); return false; }
    public static bool Now(IAction action) { action.Act(); return false; }
    public static bool Saved() { Saves++; return false; }
    public static bool Xp(long amount) { Experience += amount; return false; }
    public static bool LevelXp(int levelA, ref ulong __result) { AskedLevel = levelA; __result = 1000; return false; }
    public static bool Notes(int pyreals, ref List<WorldObject> __result) { offered = [pyreals.ToString()]; __result = []; return false; }
    public static bool Armor(uint weenie, ref WorldObject __result) { offered.Add(weenie.ToString()); __result = null; return false; }
    public static bool Give(ref bool __result) { __result = Room; if (Room) Given.AddRange(offered); return false; }
    public static bool Near(ref List<Player> __result) { __result = Fellows; return false; }
    public static bool Attacker(DamageHistoryInfo __instance, ref WorldObject __result) { __result = By[__instance] is { Pet: false } x ? x.Who : null; return false; }
    public static bool Owner(DamageHistoryInfo __instance, ref Player __result) { __result = By[__instance].Who; return false; }
}
