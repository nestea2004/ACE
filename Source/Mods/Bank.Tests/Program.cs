// Loads the built Bank mod through the server's own mod loader and buys, sells and dies with it.
// Needs no DAT files or database. Usage: Bank.Tests <mods directory that holds Bank> (a scratch one: its Settings.json is reset)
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
using ACE.Server.Managers;
using ACE.Server.Mods;
using ACE.Server.Network;
using ACE.Server.Network.Managers;
using ACE.Server.Network.Structure;
using ACE.Server.WorldObjects;
using ACE.Server.Entity;
using HarmonyLib;

if (args.Length != 1 || !File.Exists(Path.Combine(args[0], "Bank", "Bank.dll")))
{
    Console.Error.WriteLine("Usage: Bank.Tests <mods directory that holds Bank>");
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
const uint Pyreal = 273, Token = 44240, Sword = 351;
const int CashProp = 39999, TokenProp = 40003;
Weenie Kind(uint id, WeenieType type, string name, int max, int value) => DatabaseManager.World.weenieCache[id] = new Weenie
{
    WeenieClassId = id, ClassName = name, WeenieType = type,
    PropertiesString = new Dictionary<PropertyString, string> { [PropertyString.Name] = name },
    PropertiesInt = new Dictionary<PropertyInt, int> { [PropertyInt.MaxStackSize] = max, [PropertyInt.StackSize] = 1, [PropertyInt.Value] = value, [PropertyInt.StackUnitValue] = value, [PropertyInt.ItemType] = 1 },
};
// Player looks these up when it is first used; without them it has its own fallbacks.
DatabaseManager.World.weenieCache[99999] = null;
foreach (string portal in Enumerable.Range(1, 5).SelectMany(i => new[] { $"portalpkarenanew{i}", $"portalpklarenanew{i}" }).Append("portalmarketplace"))
    DatabaseManager.World.weenieClassNameToClassIdCache[portal] = 99999;
Kind(Pyreal, WeenieType.Coin, "Pyreal", 25000, 1);
Kind(Token, WeenieType.Stackable, "A'nekshay Token", 1000, 1);
Kind(Sword, WeenieType.Generic, "Sword", 1, 1000);

// As on a first start: the mod makes its own settings.
File.Delete(Path.Combine(args[0], "Bank", "Settings.json"));
ModManager.Mods = ModManager.LoadMods(ModManager.ModPath);
var bank = ModManager.Mods.Single(m => m.Meta.Name == "Bank");
bank.Initialize();
bank.Enable();
Check("the server's loader", ModStatus.Active, bank.Status);
typeof(WorldManager).GetProperty(nameof(WorldManager.WorldStatus)).SetValue(null, WorldManager.WorldStatusState.Open);
bool Patched(MethodBase m) => Harmony.GetPatchInfo(m) is not null;
var spend = AccessTools.Method(typeof(Player), "SpendCurrency");
for (int i = 0; i < 50 && !(Patched(spend) && Patched(AccessTools.Method(typeof(Player), "HandleActionSellItem"))); i++) Thread.Sleep(100);
Check("still active with the world open", ModStatus.Active, bank.Status);
foreach (var m in new MethodBase[]
{
    spend, AccessTools.Method(typeof(Player), "UpdateCoinValue"), AccessTools.Method(typeof(Player), "FinalizeBuyTransaction"), AccessTools.Method(typeof(Vendor), "BuyItems_ValidateTransaction"),
    AccessTools.Method(typeof(Container), "GetNumInventoryItemsOfWCID"), AccessTools.Method(typeof(Player), "HandleActionSellItem"), AccessTools.Method(typeof(Player), "GetNumCoinsDropped"),
    AccessTools.Constructor(typeof(ACE.Server.Network.GameEvent.Events.GameEventApproachVendor), [typeof(Session), typeof(Vendor), typeof(uint)]),
}) Check($"patched {m.DeclaringType.Name}.{m.Name}", true, Patched(m));
foreach (string c in new[] { "bank", "cash", "lum", "ddt" }) Check($"/{c}", 1, CommandManager.GetCommandByName(c).Count());

// What needs the DAT files or the world is stood in for: how a stack shrinks, and giving the goods.
var stub = new Harmony("bank.tests");
stub.Patch(AccessTools.Method(typeof(Player), "TryConsumeFromInventoryWithNetworking", [typeof(WorldObject), typeof(int)]), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Consume)));
stub.Patch(AccessTools.Method(typeof(Player), "TryCreateInInventoryWithNetworking", [typeof(WorldObject), typeof(Container).MakeByRefType()]), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Give)));
stub.Patch(AccessTools.Method(typeof(Vendor), "ApproachVendor"), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Skip)));
stub.Patch(AccessTools.Method(typeof(Vendor), "CleanupCreatedItems"), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Skip)));
stub.Patch(AccessTools.PropertyGetter(typeof(ACE.Server.Entity.ItemsToReceive), "PlayerExceedsLimits"), new HarmonyMethod(typeof(Stubs), nameof(Stubs.No)));
stub.Patch(AccessTools.Method(typeof(ACE.Server.Entity.ItemsToReceive), "Add"), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Skip)));
stub.Patch(AccessTools.Method(typeof(Player), "GetAvailableBurden"), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Plenty)));
stub.Patch(AccessTools.Method(typeof(Player), "CheckUniques", [typeof(List<WorldObject>), typeof(WorldObject)]), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Yes)));
stub.Patch(AccessTools.Method(typeof(PropertyManager), "GetBool"), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Default)));
stub.Patch(AccessTools.Method(typeof(Vendor), "GetSellCost", [typeof(WorldObject)]), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Price)));

SocketManager.listeners = [];
uint next = 0x80000001;
T Make<T>(uint wcid) where T : WorldObject
{
    var o = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    var w = DatabaseManager.World.weenieCache.TryGetValue(wcid, out var known) ? known : new Weenie { WeenieClassId = wcid, WeenieType = WeenieType.Creature };
    void Set(string name, object value) => AccessTools.Field(typeof(WorldObject), $"<{name}>k__BackingField").SetValue(o, value);
    Set("Weenie", w);
    Set("Biota", ACE.Entity.Adapter.WeenieConverter.ConvertToBiota(w, next, false, true));
    Set("Guid", new ObjectGuid(next++));
    Set("Sequences", new ACE.Server.Network.Sequence.SequenceManager());
    AccessTools.Method(typeof(WorldObject), "InitializePropertyDictionaries").Invoke(o, null);
    foreach (var type in new[] { typeof(WorldObject), typeof(Container), typeof(Vendor) })
        foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            if (type.IsInstanceOfType(o) && f.GetValue(o) is null && f.FieldType.GetConstructor(Type.EmptyTypes) is { } make && (f.FieldType.Name.StartsWith("Dictionary") || f.FieldType == typeof(ReaderWriterLockSlim)))
                f.SetValue(o, make.Invoke(null));
    return o;
}
Player Someone(int pyreals, long cash, int tokens = 0, long bankedTokens = 0)
{
    var p = Make<Player>(1);
    var session = new Session(new ConnectionListener(IPAddress.Loopback, 0), new IPEndPoint(IPAddress.Loopback, 12345), 1, 1);
    AccessTools.Property(typeof(Session), "Player").SetValue(session, p);
    AccessTools.Field(typeof(Player), "<Session>k__BackingField").SetValue(p, session);
    p.SetProperty(PropertyInt.Level, 50);
    void Hold(uint wcid, int n) { if (n == 0) return; var s = Make<GenericObject>(wcid); s.SetProperty(PropertyInt.StackSize, n); s.SetProperty(PropertyInt.Value, n); p.Inventory[s.Guid] = s; }
    Hold(Pyreal, pyreals);
    Hold(Token, tokens);
    p.SetProperty((PropertyInt64)CashProp, cash);
    p.SetProperty((PropertyInt64)TokenProp, bankedTokens);
    p.UpdateCoinValue();
    return p;
}
long Cash(Player p) => p.GetProperty((PropertyInt64)CashProp) ?? 0;
long Tokens(Player p) => p.GetProperty((PropertyInt64)TokenProp) ?? 0;
int Held(Player p, uint wcid) => p.Inventory.Values.Where(x => x.WeenieClassId == wcid).Sum(x => x.StackSize ?? 1);
bool Buy(Player p, uint price, uint? currency = null, int times = 1)
{
    var v = Make<Vendor>(2);
    if (currency is { } c) v.AlternateCurrency = c;
    var sword = Make<GenericObject>(Sword);
    v.UniqueItemsForSale[sword.Guid] = sword;
    Stubs.Cost = price;
    Stubs.Given = 0;
    return v.BuyItems_ValidateTransaction(Enumerable.Range(0, times).Select(_ => new ItemProfile(1, sword.Guid.Full)).ToList(), p);
}

var a = Someone(1000, 5000);
Check("pyreals shown, held and banked", 6000, a.CoinValue);
Check("buy for 4,000: allowed", true, Buy(a, 4000));
Check("  from the bank", 1000, Cash(a)); Check("  not from the pack", 1000, Held(a, Pyreal)); Check("  goods", 1, Stubs.Given);
Check("buy for 1,500: allowed", true, Buy(a, 1500));
Check("  bank emptied", 0, Cash(a)); Check("  the rest from the pack", 500, Held(a, Pyreal));
Check("buy for 501 with 500: refused", false, Buy(a, 501));
var b = Someone(0, 100_000);
Check("100,000 banked doesn't buy 150,000", false, Buy(b, 150_000)); Check("  bank untouched", 100_000, Cash(b)); Check("  nothing given", 0, Stubs.Given);
var big = Someone(10, 5_000_000_000);
Check("over the 32-bit limit shows as the limit", int.MaxValue, big.CoinValue);
Check("  and buys", true, Buy(big, 3_000)); Check("  exactly", 4_999_997_000, Cash(big));
Check("the same item twice in one request: refused", false, Buy(Someone(0, 100_000), 10, times: 2));

var t = Someone(0, 0, tokens: 3, bankedTokens: 5);
Check("tokens: 9 with 3 held and 5 banked: refused", false, Buy(t, 9, Token));
Check("tokens: 7: allowed", true, Buy(t, 7, Token)); Check("  bank", 0, Tokens(t)); Check("  held", 1, Held(t, Token));
Check("  counts are of what is held afterwards", 1, t.GetNumInventoryItemsOfWCID(Token));

var d = Someone(1001, 9_000_000);
Check("lost on death: half of what is held", 500, d.GetNumCoinsDropped()); Check("  bank untouched", 9_000_000, Cash(d));
Check("  capped at the setting", 100_000, Someone(1_000_000, 0).GetNumCoinsDropped());

bank.Disable();
Check("turned off: patches gone", false, Harmony.GetPatchInfo(spend)?.Prefixes.Any(x => x.owner.Contains("Bank")) ?? false);
Console.WriteLine(failed == 0 ? "All right." : $"{failed} wrong.");
return failed == 0 ? 0 : 1;

static class Stubs
{
    public static uint Cost;
    public static int Given;
    public static bool Plenty(ref int __result) { __result = 100_000; return false; }
    public static bool Default(bool fallback, ref Property<bool> __result) { __result = new Property<bool>(fallback, ""); return false; }
    public static bool Skip() => false;
    public static bool No(ref bool __result) => __result = false;
    public static bool Yes(ref bool __result) { __result = true; return false; }
    public static bool Price(ref uint __result) { __result = Cost; return false; }
    public static bool Give(ref bool __result) { Given++; __result = true; return false; }
    public static bool Consume(Player __instance, WorldObject item, int amount, ref bool __result)
    {
        int left = (item.StackSize ?? 1) - amount;
        if (left <= 0) __instance.Inventory.Remove(item.Guid);
        else { item.SetProperty(PropertyInt.StackSize, left); item.SetProperty(PropertyInt.Value, left); }
        if (item.WeenieType == WeenieType.Coin) __instance.UpdateCoinValue();
        __result = true;
        return false;
    }
}
