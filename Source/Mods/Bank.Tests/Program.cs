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
const uint Pyreal = 273, Token = 44240, Sword = 351, Durable = 51954, Aged = 48746;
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
Kind(Durable, WeenieType.Key, "Durable Legendary Key", 1, 100000).PropertiesInt[PropertyInt.MaxStructure] = 10;
Kind(Aged, WeenieType.Key, "Aged Legendary Key", 1, 10000).PropertiesInt[PropertyInt.MaxStructure] = 1;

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
foreach (string c in new[] { "b", "bank", "cash", "lum", "ddt" }) Check($"/{c}", 1, CommandManager.GetCommandByName(c).Count());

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
const long Mmd = 250_000;
long Loose(Player p) => p.GetProperty((PropertyInt64)CashProp) ?? 0;
long Notes(Player p) => p.GetProperty((PropertyInt64)40000) ?? 0;
long Cash(Player p) => Notes(p) * Mmd + Loose(p);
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

Player Rich(int pyreals, long cash, long notes)
{
    var p = Someone(pyreals, cash);
    p.SetProperty((PropertyInt64)40000, notes);
    p.UpdateCoinValue();
    return p;
}
var rich = Rich(0, 106_939, 250);
Check("250 MMD and 106,939 banked: vendors see all of it", 62_606_939, rich.CoinValue);
Check("  a 200,000 purchase", true, Buy(rich, 200_000)); Check("  breaks one MMD", "249 and 156939", $"{Notes(rich)} and {Loose(rich)}");
Check("  all but one pyreal", true, Buy(rich, 62_406_938)); Check("  leaves it", "0 and 1", $"{Notes(rich)} and {Loose(rich)}");
Check("  nothing more", false, Buy(rich, 2));

var said = new List<string>();
Stubs.Said = said;
var player_send = AccessTools.GetDeclaredMethods(typeof(Player)).Where(m => m.Name == "SendMessage");
foreach (var send in player_send) stub.Patch(send, new HarmonyMethod(typeof(Stubs), nameof(Stubs.Hear)));
stub.Patch(AccessTools.Method(typeof(Player), "TryRemoveFromInventoryWithNetworking", [typeof(ObjectGuid), typeof(WorldObject).MakeByRefType(), typeof(Player.RemoveFromInventoryAction)]), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Remove)));
stub.Patch(AccessTools.Method(typeof(WorldObject), "Destroy"), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Skip)));
void Say(Player p, string line)
{
    said.Clear();
    CommandManager.GetCommandByName("b").Single().Handler.DynamicInvoke(p.Session, line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    Console.WriteLine($"      /b {line}: {string.Join(" | ", said).Replace("\n", " / ")}");
}
var s = Someone(700, 300, tokens: 12, bankedTokens: 5);
Say(s, "list"); Check("/b list says pyreals and tokens", true, said.Any(x => x.Contains("300 pyreals in all") && x.Contains("5 banked, 12 held")));
Say(s, "d a'nekshay token 2"); Check("/b d with an amount", "7 banked, 10 held", $"{Tokens(s)} banked, {Held(s, Token)} held"); Check("  pyreals left alone", 700, Held(s, Pyreal));
Say(s, "d a'nek"); Check("/b d item: all of it", "17 banked, 0 held", $"{Tokens(s)} banked, {Held(s, Token)} held");
Say(s, "d sword"); Check("/b d something else: nothing moves", 17, Tokens(s));
Say(s, "d cash 5"); Check("/b d cash with an amount: nothing moves", 300, Cash(s));
s = Someone(700, 300, tokens: 12, bankedTokens: 5);
s.SetProperty(PropertyInt64.AvailableLuminance, 1500); s.SetProperty(PropertyInt64.MaximumLuminance, 2000);
long Lum(Player p) => p.GetProperty((PropertyInt64)39998) ?? 0;
Say(s, "d"); Check("  luminance too", "1500 banked, 0 left", $"{Lum(s)} banked, {s.AvailableLuminance ?? 0} left"); Check("/b d: everything", "1000 cash, 17 tokens, 0 and 0 held", $"{Cash(s)} cash, {Tokens(s)} tokens, {Held(s, Pyreal)} and {Held(s, Token)} held");
Say(s, "d"); Check("/b d again: nothing twice", "1000 cash, 17 tokens", $"{Cash(s)} cash, {Tokens(s)} tokens");
Say(s, "w lum"); Check("/b w lum", "0 banked, 1500 held", $"{Lum(s)} banked, {s.AvailableLuminance} held");
s = Rich(600_000, 106_939, 250);
Say(s, "list"); Check("/b list: pyreals left over beside the MMDs", true, said.Any(x => x.Contains("MMD: 250 banked (106,939P), 0 held")));
Say(s, "d"); Check("/b d: pyreals become MMDs", "252 and 206939, 63206939 at vendors", $"{Notes(s)} and {Loose(s)}, {s.CoinValue} at vendors");
s = Rich(0, 249_999, 0); s.Inventory.Clear(); var one = Make<GenericObject>(Pyreal); one.SetProperty(PropertyInt.StackSize, 1); one.SetProperty(PropertyInt.Value, 1); s.Inventory[one.Guid] = one;
Say(s, "d"); Check("  exactly enough", "1 and 0", $"{Notes(s)} and {Loose(s)}");
s = Rich(0, 1_000_000, 2);
Say(s, "list"); Check("/b list turns older pyreals into MMDs", "6 and 0", $"{Notes(s)} and {Loose(s)}");
const uint PyrealPea = 8330, GoldPea = 8327, SilverPea = 8331;
Kind(PyrealPea, WeenieType.SpellComponent, "Pyreal Pea", 100, 50_000); Kind(GoldPea, WeenieType.SpellComponent, "Gold Pea", 100, 25_000); Kind(SilverPea, WeenieType.SpellComponent, "Silver Pea", 100, 12_500);
void Peas(uint wcid, params int[] stacks)
{
    foreach (int n in stacks) { var o = Make<Stackable>(wcid); o.SetProperty(PropertyInt.StackSize, n); s.Inventory[o.Guid] = o; }
}
string Left() => $"{Held(s, PyrealPea)}, {Held(s, GoldPea)}, {Held(s, SilverPea)}";
s = Someone(100, 0); Peas(PyrealPea, 100, 3); Peas(GoldPea, 2); Peas(SilverPea, 3);
Say(s, "d gold peas 1"); Check("/b d one gold pea", "25000; 103, 1, 3 left", $"{Cash(s)}; {Left()} left");
Say(s, "d silver"); Check("/b d silver", "62500; 103, 1, 0 left", $"{Cash(s)}; {Left()} left");
Say(s, "d cash"); Check("/b d cash keeps the peas", "62600; 103, 1, 0 left", $"{Cash(s)}; {Left()} left");
Say(s, "d"); Check("/b d: the rest, as MMDs", "20 and 237600; 0, 0, 0 left", $"{Notes(s)} and {Loose(s)}; {Left()} left");
Say(s, "d peas"); Check("/b d peas with none: nothing", 5_237_600, Cash(s));
s = Someone(0, 0);
void Key(uint wcid, int uses) { var k = Make<Key>(wcid); k.Structure = (ushort)uses; s.Inventory[k.Guid] = k; }
string InPack(uint wcid) => string.Join(",", s.Inventory.Values.Where(x => x.WeenieClassId == wcid).Select(x => x.Structure).OrderDescending());
long Banked(int prop) => s.GetProperty((PropertyInt64)prop) ?? 0;
Key(Durable, 10); Key(Durable, 4); Key(Durable, 9); Key(Aged, 1); Key(Aged, 1);
Say(s, "d"); Check("/b d: keys by their uses", "23 and 2, none held", $"{Banked(40008)} and {Banked(40009)}, {(InPack(Durable) + InPack(Aged) == "" ? "none" : "some")} held");
Say(s, "list");
Stubs.Pack = true;
stub.Patch(AccessTools.Method(typeof(ACE.Server.Factories.WorldObjectFactory), "CreateNewWorldObject", [typeof(uint)]), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Create)));
Stubs.Make = wcid => Make<Key>(wcid);
Say(s, "w durable"); Check("/b w one: a full key", "10; 13 left", $"{InPack(Durable)}; {Banked(40008)} left");
Say(s, "w durable 5"); Check("/b w more than there are: the last has the rest", "10,10,3; 0 left", $"{InPack(Durable)}; {Banked(40008)} left");
Say(s, "w durable"); Check("/b w with none: nothing", "10,10,3", InPack(Durable));
Say(s, "w aged *"); Check("/b w aged *", "1,1; 0 left", $"{InPack(Aged)}; {Banked(40009)} left");
Say(s, "d durable 1"); Check("/b d one key", 2, Held(s, Durable));
s = Rich(0, 5, 3);
Kind(20630, WeenieType.Stackable, "MMD", 100, 250000); Kind(2624, WeenieType.Stackable, "L", 100, 5000);
Stubs.Make = wcid => { var o = Make<Stackable>(wcid); o.SetProperty(PropertyInt.StackSize, 1); return o; };
stub.Patch(AccessTools.Method(AccessTools.TypeByName("ACE.Server.Command.Handlers.AdminCommands"), "GetWeenieForCreate"), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Find)));
stub.Patch(AccessTools.Method(AccessTools.TypeByName("ACE.Server.Command.Handlers.AdminCommands"), "CreateObjectForCommand"), new HarmonyMethod(typeof(Stubs), nameof(Stubs.CreateFor)));
stub.Patch(AccessTools.Method(typeof(Container), "GetFreeInventorySlots"), new HarmonyMethod(typeof(Stubs), nameof(Stubs.Plenty)));
Say(s, "w mmd 2"); Check("/b w mmd 2", "1 and 5, 2 held, 250005 at vendors", $"{Notes(s)} and {Loose(s)}, {Held(s, 20630)} held, {s.CoinValue} at vendors");
Say(s, "w l 2"); Check("/b w a smaller note breaks an MMD", "0 and 240005, 2 held", $"{Notes(s)} and {Loose(s)}, {Held(s, 2624)} held");
Say(s, "w mmd"); Check("/b w mmd without enough: nothing", "0 and 240005", $"{Notes(s)} and {Loose(s)}");
s = Someone(0, 0); s.SetProperty((PropertyInt64)40008, 3);
Stubs.Pack = false; long before = Banked(40008);
Say(s, "w durable"); Check("/b w with a full pack: the bank keeps it", before, Banked(40008));

Say(s, "x"); Check("/b with something else: help", true, said.Any(x => x.Contains("/b d")));

bank.Disable();
Check("turned off: patches gone", false, Harmony.GetPatchInfo(spend)?.Prefixes.Any(x => x.owner.Contains("Bank")) ?? false);
Console.WriteLine(failed == 0 ? "All right." : $"{failed} wrong.");
return failed == 0 ? 0 : 1;

static class Stubs
{
    public static uint Cost;
    public static int Given;
    public static List<string> Said;
    public static bool Hear(object[] __args) { Said.Add($"{__args[0]}"); return false; }
    public static bool Remove(Player __instance, ObjectGuid objectGuid, ref bool __result) { __result = __instance.Inventory.Remove(objectGuid); return false; }
    public static bool Plenty(ref int __result) { __result = 100_000; return false; }
    public static bool Default(bool fallback, ref Property<bool> __result) { __result = new Property<bool>(fallback, ""); return false; }
    public static bool Skip() => false;
    public static bool No(ref bool __result) => __result = false;
    public static bool Yes(ref bool __result) { __result = true; return false; }
    public static bool Price(ref uint __result) { __result = Cost; return false; }
    public static bool Give(Player __instance, WorldObject item, ref bool __result)
    {
        Given++;
        __result = Pack != false;
        if (Pack == true) __instance.Inventory[item.Guid] = item;
        return false;
    }
    public static bool? Pack; // true: goods go in the pack; false: it is full
    public static Func<uint, WorldObject> Make;
    public static bool Find(string weenieDesc, ref Weenie __result) { __result = DatabaseManager.World.GetCachedWeenie(uint.Parse(weenieDesc)); return false; }
    public static bool CreateFor(Weenie weenie, ref WorldObject __result) { __result = Make(weenie.WeenieClassId); return false; }
    public static bool Create(uint weenieClassId, ref WorldObject __result) { __result = Make(weenieClassId); return false; }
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
