// Loads the built FellowshipCommands mod through the server's own mod loader and types /fship at it.
// Needs no DAT files or database. Usage: FellowshipCommands.Tests <mods directory that holds FellowshipCommands>
using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using ACE.Common;
using ACE.Entity;
using ACE.Entity.Enum;
using ACE.Entity.Enum.Properties;
using ACE.Entity.Models;
using ACE.Database;
using ACE.Server.Command;
using ACE.Server.Entity;
using ACE.Server.Entity.Actions;
using ACE.Server.Managers;
using ACE.Server.Mods;
using ACE.Server.Network;
using ACE.Server.Network.GameMessages;
using ACE.Server.Network.Managers;
using ACE.Server.Network.Structure;
using ACE.Server.WorldObjects;
using ACE.Server.WorldObjects.Entity;
using ACE.Server.WorldObjects.Managers;
using HarmonyLib;

if (args.Length != 1 || !File.Exists(Path.Combine(args[0], "FellowshipCommands", "FellowshipCommands.dll")))
{
    Console.Error.WriteLine("Usage: FellowshipCommands.Tests <mods directory that holds FellowshipCommands>");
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
ModManager.Mods = ModManager.LoadMods(ModManager.ModPath);
var mod = ModManager.Mods.Single(m => m.Meta.Name == "FellowshipCommands");
mod.Initialize();
mod.Enable();
Check("the server's loader", ModStatus.Active, mod.Status);
var command = CommandManager.GetCommandByName("fship").Single();
Check("for every player", AccessLevel.Player, command.Attribute.Access);

// Stood in for: the network, the DAT files behind vitals and motions, timers and stored settings.
var stub = new Harmony("fship.tests");
void Stub(MethodBase m, string with) => stub.Patch(m, new HarmonyMethod(typeof(Stubs), with));
Stub(AccessTools.Method(typeof(NetworkSession), "EnqueueSend", [typeof(GameMessage[])]), nameof(Stubs.Send));
Stub(AccessTools.PropertyGetter(typeof(CreatureVital), "MaxValue"), nameof(Stubs.Vital));
Stub(AccessTools.PropertyGetter(typeof(CreatureVital), "Current"), nameof(Stubs.Vital));
Stub(AccessTools.Method(typeof(Player), "SendMotionAsCommands"), nameof(Stubs.Bow));
Stub(AccessTools.Method(typeof(ActionChain), "EnqueueChain"), nameof(Stubs.Skip));
Stub(AccessTools.Method(typeof(PropertyManager), "GetBool"), nameof(Stubs.Default));
Stub(AccessTools.Method(typeof(PropertyManager), "GetLong"), nameof(Stubs.Fifty));

SocketManager.listeners = [];
uint next = 0x50000001;
Landblock town = (Landblock)RuntimeHelpers.GetUninitializedObject(typeof(Landblock)), far = (Landblock)RuntimeHelpers.GetUninitializedObject(typeof(Landblock));
Player Someone(string name, Landblock where = null)
{
    var p = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player));
    var w = new Weenie { WeenieClassId = 1, WeenieType = WeenieType.Creature };
    void Set(Type type, string field, object value) => AccessTools.Field(type, $"<{field}>k__BackingField").SetValue(p, value);
    Set(typeof(WorldObject), "Weenie", w);
    Set(typeof(WorldObject), "Biota", ACE.Entity.Adapter.WeenieConverter.ConvertToBiota(w, next, false, true));
    Set(typeof(WorldObject), "Guid", new ObjectGuid(next++));
    Set(typeof(WorldObject), "Sequences", new ACE.Server.Network.Sequence.SequenceManager());
    AccessTools.Method(typeof(WorldObject), "InitializePropertyDictionaries").Invoke(p, null);
    foreach (var type in new[] { typeof(WorldObject), typeof(Container), typeof(Creature) })
        foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            if (f.GetValue(p) is null && f.FieldType.GetConstructor(Type.EmptyTypes) is { } make && (f.FieldType.Name.StartsWith("Dictionary") || f.FieldType == typeof(ReaderWriterLockSlim)))
                f.SetValue(p, make.Invoke(null));
    var session = new Session(new ConnectionListener(IPAddress.Loopback, 0), new IPEndPoint(IPAddress.Loopback, 12345), 1, 1);
    AccessTools.Property(typeof(Session), "Player").SetValue(session, p);
    AccessTools.Property(typeof(Session), "Account").SetValue(session, name);
    Set(typeof(Player), "Session", session);
    Set(typeof(Player), "Character", new ACE.Database.Models.Shard.Character());
    foreach (var vital in new[] { PropertyAttribute2nd.MaxHealth, PropertyAttribute2nd.MaxStamina, PropertyAttribute2nd.MaxMana })
        p.Vitals[vital] = (CreatureVital)RuntimeHelpers.GetUninitializedObject(typeof(CreatureVital));
    p.SetProperty(PropertyString.Name, name);
    p.SetProperty(PropertyInt.Level, 60);
    p.CurrentMotionState = new Motion(MotionStance.NonCombat);
    p.ConfirmationManager = new ConfirmationManager(p);
    p.SquelchManager = (SquelchManager)RuntimeHelpers.GetUninitializedObject(typeof(SquelchManager));
    p.SquelchManager.Squelches = new SquelchDB([], new SquelchMask());
    p.CurrentLandblock = where ?? town;
    PlayerManager.onlinePlayers[p.Guid.Full] = p;
    return p;
}
void Clear() => PlayerManager.onlinePlayers.Clear();
string Say(Player p, string line)
{
    Stubs.Sent.Clear();
    CommandManager.ParseCommand(("fship " + line).Trim(), out _, out var parameters);
    command.Handler.DynamicInvoke(p.Session, parameters);
    var said = string.Join(" | ", Stubs.Sent.Where(x => x.To == p.Session.Network).Select(x => x.Text).Where(x => x != ""));
    Console.WriteLine($"      {p.Name}: /fship {line}: {said.Replace("\n", " / ")}");
    return said;
}
void Has(string what, string part, string said) => Check(what, true, said.Contains(part) ? true : said);
string In(Player p) => p.Fellowship is { } f ? $"{f.FellowshipName} ({f.GetFellowshipMembers().Count})" : "none";
void Accepts(Player p, bool yes = true)
{
    var c = p.ConfirmationManager.confirmations[ConfirmationType.Fellowship];
    p.ConfirmationManager.HandleResponse(ConfirmationType.Fellowship, c.ContextId, yes);
}

var ann = Someone("Ann Lee"); var bob = Someone("Bob"); var cat = Someone("Cat", far); var dan = Someone("Dan");
Has("/fship with none: says so, with help", "/fship create", Say(ann, ""));
foreach (var verb in new[] { "add Bob", "addlandblock", "open", "close", "password x", "quit", "disband" }) Has($"/fship {verb} with none", "not in a fellowship", Say(ann, verb));
Say(ann, "create The Night Watch"); Check("create", "The Night Watch (1)", In(ann)); Check("  starts open", true, ann.Fellowship.Open);
Say(ann, "create Again"); Check("  a second one is refused", "The Night Watch (1)", In(ann));
Say(bob, $"create {new string('x', 41)}"); Check("  too long a name is refused", "none", In(bob));
Say(bob, "create"); Check("  without a name", "Bob's Fellowship (1)", In(bob)); Say(bob, "quit"); Check("quit", "none", In(bob));

Say(cat, "join ann lee"); Check("join by a name with a space, from anywhere", "The Night Watch (2)", In(cat));
Check("  the joiner bows, not the leader", "Cat", string.Join(",", Stubs.Bowed)); Check("  the leader is told", true, Stubs.Sent.Any(x => x.To == ann.Session.Network && x.Type == "GameEventFellowshipUpdateFellow"));
Has("details", "Ann Lee, level 60 (leader)", Say(cat, ""));
foreach (var verb in new[] { "open", "close", "password", "disband" }) { Has($"{verb} by a member", "Only the", Say(cat, verb)); }
Say(ann, "password Moon"); Has("password shown to the leader", "Moon", Say(ann, "password"));
Has("list", "The Night Watch, led by Ann Lee: 2 of 9, password", Say(bob, "list")); Check("  without the word itself", false, Say(bob, "list").Contains("Moon"));
Say(bob, "join ann lee"); Check("join without the password", "none", In(bob));
Say(bob, "join Ann Lee moon"); Check("  with a wrong one", "none", In(bob));
Say(bob, "join Ann Lee Moon"); Check("  with the right one", "The Night Watch (3)", In(bob));
Say(bob, "quit"); Say(ann, "close"); Say(bob, "join Ann Lee Moon"); Check("closed: the password doesn't open it", "none", In(bob));
Has("  not listed", "no open", Say(bob, "list")); Has("  a member can't invite", "closed", Say(cat, "add Bob"));
Say(ann, "add bob"); Check("add: asked first", "none", In(bob)); Accepts(bob, false); Check("  no", "none", In(bob));
Say(ann, "add bob"); Accepts(bob); Check("  yes", "The Night Watch (3)", In(bob));
Say(ann, "open"); Say(ann, "password off"); Say(dan, "join bob"); Check("join through a member, password off", "The Night Watch (4)", In(dan));
Say(ann, "quit"); Check("leader quits: the others stay", "none, The Night Watch (3)", $"{In(ann)}, {In(cat)}");
var leader = new[] { bob, cat, dan }.Single(p => p.Guid.Full == p.Fellowship.FellowshipLeaderGuid);
Say(leader, "disband"); Check("disband", "none, none, none", $"{In(bob)}, {In(cat)}, {In(dan)}");
Has("add someone offline", "not online", Say(bob, "create B") + Say(bob, "add Nobody Here")); Has("add oneself", "already", Say(bob, "add Bob")); Say(bob, "disband");
Has("join someone without one", "not in a fellowship", Say(dan, "join Bob")); Has("join no one", "Usage", Say(dan, "join"));

// An old invitation, answered after joining elsewhere.
Say(ann, "create A"); Say(cat, "create C"); Say(ann, "add Bob"); Say(bob, "join Cat"); Accepts(bob);
Check("late yes: still in one fellowship only", "C (2), A (1)", $"{In(bob)}, {In(ann)}");
Say(bob, "quit"); Say(ann, "add Bob"); Say(ann, "disband"); Accepts(bob); Check("yes to a fellowship that is gone", "none", In(bob));
Say(cat, "disband");

Clear(); ann = Someone("Ann"); bob = Someone("Bob"); cat = Someone("Cat", far); dan = Someone("Dan");
var shy = Someone("Shy"); shy.Character.CharacterOptions1 = (int)CharacterOptions1.IgnoreFellowshipRequests;
var eve = Someone("Eve"); eve.Character.CharacterOptions1 = (int)CharacterOptions1.AutoAcceptFellowRequest;
var ghost = Someone("Ghost"); ghost.CloakStatus = CloakStatus.On;
var cross = Someone("Cross"); cross.SquelchManager.Squelches.Accounts["Ann"] = 1;
var bug = Someone("Bug"); AccessTools.Field(typeof(Player), "<IsOlthoiPlayer>k__BackingField")?.SetValue(bug, true);
Check("(an Olthoi)", true, bug.IsOlthoiPlayer);
Say(ann, "create A"); Has("addlandblock", "You invite 3 nearby", Say(ann, "addlandblock"));
Check("  who accepts by themselves is in", "A (2)", In(eve));
Check("  asked", "Bob,Dan", string.Join(",", PlayerManager.GetAllOnline().Where(p => p.ConfirmationManager.confirmations.Count > 0).Select(p => p.Name)));
Has("  not again at once", "Wait", Say(ann, "addlandblock"));
Has("add one who ignores requests", "not accepting", Say(ann, "add Shy"));
Say(bug, "join Ann"); Check("Olthoi can't join", "none", In(bug)); Say(bug, "create X"); Check("  or create", "none", In(bug));
ann.Fellowship.IsLocked = true; Say(bob, "join Ann"); Check("locked", "none", In(bob)); Has("  not listed", "no open", Say(bob, "list")); ann.Fellowship.IsLocked = false;
bob.IsBusy = true; Say(bob, "join Ann"); Check("busy", "none", In(bob)); bob.IsBusy = false;

Say(ann, "password key"); Say(dan, "create D"); Say(cat, "create Far");
Say(bob, "joinlandblock wrong"); Check("joinlandblock: the largest needs a password, so the open one", "D (2)", In(bob)); Say(bob, "quit");
Say(bob, "joinlandblock key"); Check("  with the password: that one", "A (3)", In(bob)); Say(bob, "quit");
Say(dan, "disband"); Has("  only one with a password", "need a password", Say(bob, "joinlandblock")); Has("  wrong password", "not the password", Say(bob, "joinlandblock wrong"));
Say(ann, "disband"); Has("  none nearby", "no fellowship nearby", Say(bob, "joinlandblock"));

Say(ann, "create Shut"); Say(ann, "close"); Say(bob, "join Ann"); Check("closed: join by name refused", "none", In(bob));
Say(bob, "joinlandblock"); Check("  joinlandblock gets in", "Shut (2)", In(bob)); Check("  still closed", false, ann.Fellowship.Open); Say(bob, "quit");
Say(ann, "password key"); Say(bob, "joinlandblock"); Check("  not without its password", "none", In(bob)); Say(bob, "joinlandblock key"); Check("  with it", "Shut (2)", In(bob)); Say(bob, "quit");
Say(ann, "password off"); ann.Fellowship.IsLocked = true; Say(bob, "joinlandblock"); Check("  not when locked by a quest", "none", In(bob)); ann.Fellowship.IsLocked = false;
Say(cat, "joinlandblock"); Say(cat, "quit"); Say(cat, "joinlandblock"); Check("  not from elsewhere", "none", In(cat)); Say(ann, "disband");

Clear(); ann = Someone("Ann"); Say(ann, "create Full");
for (int i = 1; i <= 8; i++) Say(Someone($"P{i}"), "join Ann");
bob = Someone("Bob"); Say(bob, "join Ann"); Check("a tenth is refused", "none, Full (9)", $"{In(bob)}, {In(ann)}"); Has("  not listed", "no open", Say(bob, "list")); Has("  addlandblock", "full", Say(ann, "addlandblock"));
Has("anything else: help", "/fship list", Say(bob, "dance"));

Console.WriteLine($"Message types sent: {string.Join(", ", Stubs.Types.Order())}");
mod.Disable();
Check("turned off: patch gone", false, Harmony.GetPatchInfo(AccessTools.Method(typeof(Fellowship), "AddConfirmedMember"))?.Prefixes.Any() ?? false);
Console.WriteLine(failed == 0 ? "All right." : $"{failed} wrong.");
return failed == 0 ? 0 : 1;

static class Stubs
{
    public static readonly List<(NetworkSession To, string Type, string Text)> Sent = [];
    public static readonly HashSet<string> Types = [];
    public static readonly List<string> Bowed = [];
    public static bool Send(NetworkSession __instance, GameMessage[] messages)
    {
        foreach (var m in messages)
        {
            string text = "";
            if (m is ACE.Server.Network.GameMessages.Messages.GameMessageSystemChat)
            {
                var bytes = ((MemoryStream)m.Data).ToArray();
                int length = BitConverter.ToUInt16(bytes, 4);
                text = System.Text.Encoding.GetEncoding(1252).GetString(bytes, 6, length);
            }
            Sent.Add((__instance, m.GetType().Name, text));
            Types.Add(m.GetType().Name);
        }
        return false;
    }
    public static bool Vital(ref uint __result) { __result = 100; return false; }
    public static bool Bow(Player __instance) { Bowed.Add(__instance.Name); return false; }
    public static bool Skip() => false;
    public static bool Default(bool fallback, ref Property<bool> __result, string key) { __result = new Property<bool>(fallback || key == "fellow_busy_no_recruit", ""); return false; }
    public static bool Fifty(ref Property<long> __result) { __result = new Property<long>(50, ""); return false; }
}
