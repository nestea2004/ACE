// Runs the Classes mod's rules inside the server's own code. Needs no DAT files or database.
// Usage: Classes.Tests <mods directory that holds Classes> [loader] (a scratch one: its Settings.json is reset)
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
using ACE.Server.Network.GameEvent.Events;
using ACE.Server.Network.GameMessages.Messages;
using ACE.Server.Network.Managers;
using ACE.Server.WorldObjects;
using ACE.Server.WorldObjects.Entity;
using ACE.Server.WorldObjects.Managers;
using Classes;
using HarmonyLib;
using Position = ACE.Entity.Position;
using Spell = ACE.Server.Entity.Spell;
using Property = ACE.Entity.Enum.Properties.PropertyInt;

if (args.Length is not (1 or 2) || !File.Exists(Path.Combine(args[0], "Classes", "Classes.dll")))
{
    Console.Error.WriteLine("Usage: Classes.Tests <mods directory that holds Classes>");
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
void Near(string what, double expected, double actual) => Check(what, Math.Round(expected, 3), Math.Round(actual, 3));

var config = new MasterConfiguration();
config.Server.ModsDirectory = Path.GetFullPath(args[0]);
ConfigManager.Initialize(config);
CommandManager.Initialize();
DatabaseManager.World.weenieCache[99999] = null;
foreach (string portal in Enumerable.Range(1, 5).SelectMany(i => new[] { $"portalpkarenanew{i}", $"portalpklarenanew{i}" }).Append("portalmarketplace"))
    DatabaseManager.World.weenieClassNameToClassIdCache[portal] = 99999;
DatabaseManager.World.weenieCache[273] = new Weenie
{
    WeenieClassId = 273, ClassName = "pyreal", WeenieType = WeenieType.Coin,
    PropertiesString = new Dictionary<PropertyString, string> { [PropertyString.Name] = "Pyreal" },
    PropertiesInt = new Dictionary<PropertyInt, int> { [PropertyInt.MaxStackSize] = 25000, [PropertyInt.StackSize] = 1, [PropertyInt.Value] = 1, [PropertyInt.StackUnitValue] = 1 },
};

// Harmony mixes up two copies of a mod in one process, so the server's own loader is tried in a run by itself.
if (args.Length > 1)
{
    File.Delete(Path.Combine(args[0], "Classes", "Settings.json"));
    ModManager.Mods = ModManager.LoadMods(ModManager.ModPath);
    var mod = ModManager.Mods.Single(m => m.Meta.Name == "Classes");
    mod.Initialize();
    mod.Enable();
    Check("the server's loader", ModStatus.Active, mod.Status);
    typeof(WorldManager).GetProperty(nameof(WorldManager.WorldStatus)).SetValue(null, WorldManager.WorldStatusState.Open);
    Thread.Sleep(1500);
    foreach (string c in new[] { "class", "classset", "classtrainer" }) Check($"/{c}", 1, CommandManager.GetCommandByName(c).Count());
    Check("wrote its settings", true, File.Exists(Path.Combine(args[0], "Classes", "Settings.json")));
    mod.Disable();
    return failed;
}
var direct = new Mod();
File.Delete(Mod.SettingsPath);
direct.Initialize();
var written = File.ReadAllText(Mod.SettingsPath);
Mod.Load();
Check("settings read back as written", true, written == System.Text.Json.JsonSerializer.Serialize(Mod.Settings, Mod.json));
var patched = Harmony.GetAllPatchedMethods().Where(m => Harmony.GetPatchInfo(m).Owners.Contains(Mod.Id)).ToList();
Console.WriteLine($"     patched {patched.Count}: {string.Join(", ", patched.Select(m => $"{m.DeclaringType.Name}.{m.Name}"))}");
Check("each patch is in once", 1, patched.SelectMany(m => Harmony.GetPatchInfo(m).Postfixes).Where(x => x.owner == Mod.Id).GroupBy(x => x.PatchMethod).Max(x => x.Count()));
foreach (var m in new MethodBase[]
{
    AccessTools.Constructor(typeof(GameMessagePrivateUpdateSkill), [typeof(WorldObject), typeof(CreatureSkill)]), AccessTools.Method(typeof(GameEventPlayerDescription), "WriteEventBody"),
    AccessTools.Method(typeof(Player), "VerifySpellRange"), AccessTools.Method(typeof(WorldObject), "HandleCastSpell_FellowPortalSending"),
}) Check($"{m.DeclaringType.Name}.{m.Name} shows the class's bonus", 1, PatchProcessor.GetCurrentInstructions(m).Count(x => x.operand is MethodInfo { Name: "Shown" }));

var stub = new Harmony("classes.tests");
void Stub(MethodBase what, string with) => stub.Patch(what, new HarmonyMethod(typeof(Stubs), with) { priority = Priority.Last });
Stub(AccessTools.Method(typeof(ModManager), "Log"), nameof(Stubs.Fault));
Stub(AccessTools.Method(typeof(Player), "SendMessage"), nameof(Stubs.Hear));
Stub(AccessTools.Method(typeof(Player), "TryConsumeFromInventoryWithNetworking", [typeof(WorldObject), typeof(int)]), nameof(Stubs.Consume));
Stub(AccessTools.Method(typeof(Player), "RushNextPlayerSave"), nameof(Stubs.Skip));
Stub(AccessTools.Method(typeof(PropertyManager), "GetBool"), nameof(Stubs.Default));
Stub(AccessTools.Method(typeof(PropertyManager), "GetDouble"), nameof(Stubs.DefaultDouble));
Stub(AccessTools.Method(typeof(GameEventConfirmationRequest), "Write") ?? AccessTools.Method(typeof(Player), "RushNextPlayerSave"), nameof(Stubs.Skip));

SocketManager.listeners = [];
Stub(AccessTools.PropertyGetter(typeof(Confirmation), "Player"), nameof(Stubs.Answering));
uint next = 0x80000001;
T Make<T>(uint wcid) where T : WorldObject
{
    var o = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    var w = DatabaseManager.World.weenieCache.TryGetValue(wcid, out var known) && known is not null ? known : new Weenie { WeenieClassId = wcid, WeenieType = WeenieType.Creature };
    void Set(string name, object value) => AccessTools.Field(typeof(WorldObject), $"<{name}>k__BackingField").SetValue(o, value);
    Set("Weenie", w);
    Set("Biota", ACE.Entity.Adapter.WeenieConverter.ConvertToBiota(w, next, false, true));
    Set("Guid", new ObjectGuid(next++));
    Set("Sequences", new ACE.Server.Network.Sequence.SequenceManager());
    AccessTools.Method(typeof(WorldObject), "InitializePropertyDictionaries").Invoke(o, null);
    for (var type = o.GetType(); type != typeof(object); type = type.BaseType)
        foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            if (f.GetValue(o) is null && f.FieldType.GetConstructor(Type.EmptyTypes) is { } make && (f.FieldType.Name.StartsWith("Dictionary") || f.FieldType == typeof(ReaderWriterLockSlim) || f.FieldType == typeof(ActionQueue)))
                f.SetValue(o, make.Invoke(null));
    return o;
}
Player Someone(int level, int pyreals = 0, long luminance = 0, long banked = 0)
{
    var p = Make<Player>(1);
    var session = new Session(new ConnectionListener(IPAddress.Loopback, 0), new IPEndPoint(IPAddress.Loopback, 12345), 1, 1);
    AccessTools.Property(typeof(Session), "Player").SetValue(session, p);
    AccessTools.Field(typeof(Player), "<Session>k__BackingField").SetValue(p, session);
    p.ConfirmationManager = new ConfirmationManager(p);
    p.SetProperty(Property.Level, level);
    if (pyreals > 0) { var s = Make<GenericObject>(273); s.SetProperty(Property.StackSize, pyreals); s.SetProperty(Property.Value, pyreals); p.Inventory[s.Guid] = s; }
    p.SetProperty(PropertyInt64.AvailableLuminance, luminance);
    p.SetProperty(PropertyInt64.MaximumLuminance, 1_500_000);
    p.SetProperty((PropertyInt64)39998, banked);
    foreach (var id in Enum.GetValues<Skill>())
        p.Skills[id] = new CreatureSkill(p, id, new PropertiesSkill { InitLevel = 10, SAC = SkillAdvancementClass.Specialized });
    p.UpdateCoinValue();
    return p;
}
string Class(Player p, string command)
{
    Stubs.Said.Clear();
    Commands.Handle(p.Session, command.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    return string.Join("\n", Stubs.Said);
}
string Answer(Player p, bool yes)
{
    Stubs.Said.Clear();
    var asked = p.ConfirmationManager.confirmations.Values.SingleOrDefault();
    if (asked is null) return "no question";
    Stubs.Who = p;
    p.ConfirmationManager.HandleResponse(asked.ConfirmationType, asked.ContextId, yes);
    return string.Join("\n", Stubs.Said);
}
Player Is(ClassId id, int tier) { var p = Someone(275); Tiers.Set(p, id); Tiers.SetTest(p, tier); return p; }

// Choosing and climbing.
Console.WriteLine(Class(Someone(275), "list"));
Check("level 4 can't choose", "Classes open at level 5.", Class(Someone(4), "choose elem"));
var a = Someone(5);
Check("no class, no tier shown", ClassId.None, Tiers.Of(a));
Class(a, "choose elementalist");
Check("level 5 becomes", ClassId.Elementalist, Tiers.Of(a)); Check("  tier", 1, Tiers.Tier(a));
foreach (var (level, tier) in new[] { (9, 1), (10, 2), (20, 3), (30, 4), (40, 5), (50, 6), (65, 7), (80, 8), (100, 9), (125, 10), (149, 10), (275, 10) })
{
    a.SetProperty(Property.Level, level);
    Check($"free tier at level {level}", tier, Tiers.Tier(a));
}
var b = Someone(149, 400_000); Class(b, "choose elem");
Check("tier 11 waits for level 150", true, Class(b, "buy").StartsWith("Next is tier 11 at level 150 for 100,000 pyreals"));
b.SetProperty(Property.Level, 150);
Class(b, "buy"); Check("buying asks first", 10, Tiers.Tier(b)); Check("  costs nothing yet", 400_000, b.CoinValue);
Answer(b, false); Check("  no is no", 400_000, b.CoinValue);
Class(b, "buy"); Answer(b, true); Check("  yes buys", 11, Tiers.Tier(b)); b.UpdateCoinValue(); Check("  for 100,000", 300_000, b.CoinValue);
Class(b, "buy"); Check("tier 12 waits for level 175", 11, Tiers.Tier(b));
b.SetProperty(Property.Level, 275);
Class(b, "buy"); Answer(b, true); Check("tier 12", 12, Tiers.Tier(b)); b.UpdateCoinValue(); Check("  for 250,000", 50_000, b.CoinValue);
Check("too poor for tier 13", true, Class(b, "buy").StartsWith("That takes 500,000 pyreals")); Check("  not asked", "no question", Answer(b, true));
b.SetProperty((PropertyInt)39902, 5); Check("tier 15", 15, Tiers.Tier(b));
b.AvailableLuminance = 30_000; b.SetProperty((PropertyInt64)39998, 60_000L);
Class(b, "buy"); Check("90,000 luminance doesn't buy tier 16", "no question", Answer(b, true));
b.SetProperty((PropertyInt64)39998, 100_000L);
Class(b, "buy"); Answer(b, true); Check("tier 16", 16, Tiers.Tier(b)); Check("  carried first", 0, b.AvailableLuminance); Check("  then the bank", 30_000, b.GetProperty((PropertyInt64)39998));
b.SetProperty((PropertyInt)39902, 10); Check("tier 20", 20, Tiers.Tier(b)); Check("  is the last", "You have every tier of Elementalist.", Class(b, "buy"));

// A question left open can't be used once things have changed.
var late = Someone(150, 200_000); Class(late, "choose elem"); Class(late, "buy"); late.Inventory.Clear(); late.UpdateCoinValue(); Answer(late, true);
Check("spent it before saying yes", 10, Tiers.Tier(late));

// Skills.
var s = Is(ClassId.Elementalist, 20);
Check("tier 20 war magic, shown to the client", 60, SkillPatches.Shown(s.Skills[Skill.WarMagic]));
Check("  counted by the server", 50, s.Skills[Skill.WarMagic].GetAugBonus_Base(s) - Someone(275).Skills[Skill.WarMagic].GetAugBonus_Base(s));
Check("  other skills alone", 10, SkillPatches.Shown(s.Skills[Skill.LifeMagic]));
s.Skills[Skill.MagicDefense].PropertiesSkill.SAC = SkillAdvancementClass.Untrained;
Check("  untrained gets nothing", 10, SkillPatches.Shown(s.Skills[Skill.MagicDefense]));
Check("the saved skill is untouched", 10, s.Skills[Skill.WarMagic].InitLevel);
Tiers.SetTest(s, 1); Check("tier 1 bonus", 10, SkillPatches.Shown(s.Skills[Skill.WarMagic]));
Tiers.SetTest(s, 3); Check("tier 3 bonus", 15, SkillPatches.Shown(s.Skills[Skill.WarMagic]));
float[] shares = { 0.5f, 0.6f, 0.7f, 0.8f, 1f };
foreach (var (tier, share) in new[] { (1, 0.5), (3, 0.55), (5, 0.6), (10, 0.7), (15, 0.8), (18, 0.92), (20, 1.0) }) Near($"share at tier {tier}", share, Tiers.Climb(shares, tier));
Check("counts step", "2 2 3 3 4 5 6", string.Join(" ", new[] { 1, 4, 5, 9, 10, 15, 20 }.Select(t => Tiers.Step([2, 3, 4, 5, 6], t))));

// Elementalist. Who is near and what a spell does are stood in for.
Stub(AccessTools.Method(typeof(Splash), "Nearby"), nameof(Stubs.Near));
Stub(AccessTools.Method(typeof(SpellProjectile), "CalculateDamage"), nameof(Stubs.SpellDamage));
Stub(AccessTools.Method(typeof(SpellProjectile), "DamageTarget"), nameof(Stubs.SpellHit));
Stub(AccessTools.Method(typeof(Player), "OnAttackMonster"), nameof(Stubs.Skip));
Stub(AccessTools.Method(typeof(CombatPet), "PetOnAttackMonster"), nameof(Stubs.Skip));
Creature Monster(int health = 1000) { var m = Make<Creature>(2); m.SetProperty(PropertyString.Name, "Drudge"); AccessTools.Field(typeof(WorldObject), "EnchantmentManager").SetValue(m, new EnchantmentManagerWithCaching(m)); return m; }
SpellProjectile Bolt(WorldObject caster, DamageType type, ProjectileSpellType shape = ProjectileSpellType.Bolt, MagicSchool school = MagicSchool.WarMagic)
{
    var bolt = Make<SpellProjectile>(3);
    bolt.ProjectileSource = caster;
    bolt.SpellType = shape;
    var spell = (Spell)RuntimeHelpers.GetUninitializedObject(typeof(Spell));
    spell._spell = new ACE.Database.Models.World.Spell { EType = (uint)type };
    spell._spellBase = (ACE.DatLoader.Entity.SpellBase)RuntimeHelpers.GetUninitializedObject(typeof(ACE.DatLoader.Entity.SpellBase));
    AccessTools.Property(typeof(ACE.DatLoader.Entity.SpellBase), "School").SetValue(spell._spellBase, school);
    bolt.Spell = spell;
    return bolt;
}
string Cast(SpellProjectile bolt) { Stubs.Hits.Clear(); bolt.DamageTarget(Monster(), 200, false, false, false); return string.Join(" ", Stubs.Hits); }
Stubs.Around = Enumerable.Range(0, 8).Select(_ => Monster()).ToList();
Check("tier 1 fire bolt", "200 50 50", Cast(Bolt(Is(ClassId.Elementalist, 1), DamageType.Fire)));
Check("tier 20 blade arc", "200 100 100 100 100 100 100", Cast(Bolt(Is(ClassId.Elementalist, 20), DamageType.Slash, ProjectileSpellType.Arc)));
Check("frost doesn't spread", "200", Cast(Bolt(Is(ClassId.Elementalist, 20), DamageType.Cold)));
Check("a streak doesn't", "200", Cast(Bolt(Is(ClassId.Elementalist, 20), DamageType.Fire, ProjectileSpellType.Streak)));
Check("no class, no spread", "200", Cast(Bolt(Someone(275), DamageType.Fire)));
Check("a monster's bolt doesn't spread", "200", Cast(Bolt(Monster(), DamageType.Fire)));

// Warlock.
foreach (var m in typeof(EnchantmentManager).GetMethods().Where(m => m.Name == "GetEnchantments_TopLayer")) Stub(m, nameof(Stubs.NoEnchantments));
foreach (var m in typeof(AttributeFormula).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.Name == "GetFormula")) Stub(m, nameof(Stubs.Fifty));
Stub(AccessTools.Method(typeof(Creature), "GenerateNewFace"), nameof(Stubs.Skip));
Stub(AccessTools.Method(typeof(GuidManager), "NewDynamicGuid"), nameof(Stubs.NewGuid));
Stub(AccessTools.Method(typeof(Spell), "Init", [typeof(uint), typeof(bool)]), nameof(Stubs.LoadSpell));
Stub(AccessTools.Method(typeof(Splash), "SameGroup"), nameof(Stubs.Yes));
Stub(AccessTools.Method(typeof(WorldObject), "IsVisibleTarget"), nameof(Stubs.Yes));
Stub(AccessTools.Method(typeof(EnchantmentManager), "GetEnchantments", [typeof(SpellCategory)]), nameof(Stubs.NoEnchantments));
Stub(AccessTools.Method(typeof(CreatureSkill), "get_Current"), nameof(Stubs.SkillOf));
var w = Is(ClassId.Warlock, 1);
Check("tier 1 calls", "Ember", string.Join(",", Companions.Chosen(w, 1)));
Check("  and a second from tier 15", "Ember,Leech", string.Join(",", Companions.Chosen(w, 15)));
Class(w, "fae ember"); Check("chose", "Ember", string.Join(",", Companions.Chosen(w, 1)));
Check("one at a time", "One Fae until tier 15, then two.", Class(w, "fae ember hex"));
Check("no queen yet", "The Fae Queen answers at tier 20.", Class(w, "fae queen"));
Check("tier 15 calls a second", "Ember,Leech", string.Join(",", Companions.Chosen(w, 15)));
Tiers.SetTest(w, 20); Class(w, "fae queen gloom"); Check("tier 20", "Queen,Gloom", string.Join(",", Companions.Chosen(w, 20)));
Check("  back at tier 15 the queen waits", "Gloom,Ember", string.Join(",", Companions.Chosen(w, 15)));
Check("others have none", "Only Warlocks have Fae.", Class(Is(ClassId.Elementalist, 20), "summon"));
Check("spell levels", "1 2 3 4 5 6 7 8", string.Join(" ", new[] { 10, 80, 130, 180, 230, 280, 380, 420 }.Select(Fae.LevelFor)));
foreach (var kind in Enum.GetValues<FaeKind>().Where(x => x != FaeKind.None))
{
    Stubs.Skill = 500;
    var f = new Fae(w, kind, 20, 500, 300) { AttackTarget = Monster() };
    Console.WriteLine($"     {f.Name}: health {f.Health.MaxValue}, damage rating {f.DamageRating}, casts {string.Join(", ", Enumerable.Range(0, 60).Select(_ => f.TryRollSpell() ? $"{(SpellId)f.CurrentSpell.Id}" : "claws").Distinct())}");
    Check("  kept out of the database", false, f.IsDynamicThatShouldPersistToShard());
    Check("  never hurts players", false, f.CanDamage(w));
}
var ember = new Fae(w, FaeKind.Ember, 10, 60, 180) { AttackTarget = Monster() };
Companions.Of(w).Element = DamageType.Cold; ember.TryRollSpell();
Check("Ember follows the owner's element", true, $"{(SpellId)ember.CurrentSpell.Id}" is "FrostBolt1" or "FrostArc1");
Check("Ember's bolts at tier 10", "200 100", Cast(Bolt(ember, DamageType.Fire)));
Check("  not at tier 9", "200", Cast(Bolt(new Fae(w, FaeKind.Ember, 9, 60, 180), DamageType.Fire)));
Cast(Bolt(w, DamageType.Acid)); Check("a bolt sets the element", DamageType.Acid, Companions.Of(w).Element);

// Holding.
AccessTools.Property(typeof(WorldObject), "PhysicsObj").SetValue(ember, RuntimeHelpers.GetUninitializedObject(typeof(ACE.Server.Physics.PhysicsObj)));
var held = Monster(); held.IsAwake = true; held.AttackTarget = w; held.Tolerance = 0;
Hold.Take(held, ember, 10); Check("held at once", true, held.AttackTarget == ember);
Check("  and counted", true, Hold.IsHeld(held));

Stub(AccessTools.Method(typeof(DamageEvent), "CalculateDamage"), nameof(Stubs.Weigh));
// Coming by themselves. Appearing in the world and the player's queue are stood in for.
Stub(AccessTools.Method(typeof(Fae), "Appear"), nameof(Stubs.Appear));
Stub(AccessTools.Method(typeof(Player), "EnqueueAction"), nameof(Stubs.Later));
Stub(AccessTools.Method(typeof(WorldObject), "EnqueueAction"), nameof(Stubs.Later));
Stub(AccessTools.Method(typeof(WorldObject), "Destroy"), nameof(Stubs.Destroyed));
AccessTools.Property(typeof(WorldObject), "CurrentLandblock").SetValue(w, RuntimeHelpers.GetUninitializedObject(typeof(Landblock)));
w.Location = new Position(0xA9B40001, 10, 10, 10, 0, 0, 0, 1); w.Biota.PropertiesAttribute2nd = new Dictionary<PropertyAttribute2nd, PropertiesAttribute2nd>();
w.Vitals[PropertyAttribute2nd.MaxHealth] = new CreatureVital(w, PropertyAttribute2nd.MaxHealth); w.Vitals[PropertyAttribute2nd.MaxHealth].Current = 50;
Tiers.SetTest(w, 1);
var with = Companions.Of(w);
string Here() => string.Join(",", with.Out().Select(x => x.Kind));
void Fight(bool cooled = true) { if (cooled) with.nextSummon = 0; w.OnAttackMonster(held); w.OnAttackMonster(held); Stubs.RunQueue(); }
Class(w, "fae leech"); Fight(); Check("attacking brings the Fae, once", "Leech", Here());
with.Out()[0].Health.Current = 0; Fight(false); Check("  dead, it waits out the cooldown", "", Here());
Fight(); Check("  then comes back", "Leech", Here());
w.Location = new Position(0xA9B40001, 110, 10, 10, 0, 0, 0, 1); Fight(); Check("  one left 100 m behind is replaced", "Leech", Here()); Check("  beside its owner", true, with.Out()[0].Location.DistanceTo(w.Location) < 5);
Class(w, "dismiss"); Stubs.RunQueue(); Fight(); Check("dismissed, it stays away", "", Here());
with.nextSummon = 0; Class(w, "summon"); Check("  until summoned", "Leech", Here());
with.Out()[0].Health.Current = 0; Fight(); Check("  and comes by itself again", "Leech", Here());
with.Out()[0].Health.Current = 0; with.nextSummon = 0; DamageEvent.CalculateDamage(Monster(), w, null); Stubs.RunQueue(); Check("being attacked brings it too", "Leech", Here());
Mod.Settings.Warlock.ComeByThemselves = false; with.Out()[0].Health.Current = 0; Fight(); Check("switched off, it waits to be called", "", Here()); Mod.Settings.Warlock.ComeByThemselves = true;
// The whole way from a bolt's impact, with the server's own OnAttackMonster, and again once the runtime has recompiled it.
Stub(AccessTools.Method(typeof(SpellProjectile), "ProjectileImpact"), nameof(Stubs.Skip)); Stub(AccessTools.Method(typeof(WorldObject), "DoSpellEffects"), nameof(Stubs.Skip));
foreach (var m in typeof(Proficiency).GetMethods().Where(m => m.Name == "OnSuccessUse")) Stub(m, nameof(Stubs.Skip));
Stub(AccessTools.Method(typeof(Creature), "WakeUp"), nameof(Stubs.Skip));
foreach (var m in typeof(Creature).GetMethods().Where(m => m.Name == "SameFaction")) Stub(m, nameof(Stubs.Skip));
Stub(AccessTools.Method(typeof(WorldObject), "CheckPKStatusVsTarget"), nameof(Stubs.NoError)); Stub(AccessTools.Method(typeof(Player), "CheckPKStatusVsTarget"), nameof(Stubs.NoError));
stub.Unpatch(AccessTools.Method(typeof(Player), "OnAttackMonster"), AccessTools.Method(typeof(Stubs), "Skip"));
void Impact(bool cooled = true) { if (cooled) with.nextSummon = 0; Bolt(w, DamageType.Fire).OnCollideObject(held); Stubs.RunQueue(); }
with.Out().ForEach(x => x.Health.Current = 0); Impact(); Check("a bolt's impact brings the Fae", "Leech", Here());
for (int round = 0; round < 3; round++) { for (int i = 0; i < 60; i++) Impact(false); Thread.Sleep(300); }
with.Out().ForEach(x => x.Health.Current = 0); Impact(); Check("  and after 180 more", "Leech", Here());
w.SquelchManager = (SquelchManager)RuntimeHelpers.GetUninitializedObject(typeof(SquelchManager)); { var f = typeof(SquelchManager).GetField("Squelches"); f.SetValue(w.SquelchManager, RuntimeHelpers.GetUninitializedObject(f.FieldType)); foreach (var c in f.FieldType.GetMethods().Where(m => m.Name == "Contains")) Stub(c, nameof(Stubs.No)); }
Stubs.Miss = true; with.Out().ForEach(x => x.Health.Current = 0); with.nextSummon = 0; with.Target = null; var prey = new Creature(Fae.Looks(FaeKind.Ember, 1, 2500), new ObjectGuid(next++)) { MonsterState = Creature.State.Awake };
w.DamageTarget(prey, null); Stubs.RunQueue(); Check("a swing that misses brings it too", "Leech", Here()); Stubs.Miss = false;
Class(w, "dismiss"); Stubs.RunQueue(); Impact(); Check("  but not after /class dismiss", "", Here()); with.nextSummon = 0; Class(w, "summon");
Stub(AccessTools.Method(typeof(Player), "OnAttackMonster"), nameof(Stubs.Skip));
var other = Is(ClassId.Ranger, 20); other.OnAttackMonster(held); Stubs.RunQueue(); Check("other classes get none", 0, Companions.Of(other).Out().Count);

// Weapons. A hit always does 100 here.
Stub(AccessTools.Method(typeof(Player), "DamageTarget"), nameof(Stubs.Strike));
Stub(AccessTools.Method(typeof(Creature), "GetAnimSpeed"), nameof(Stubs.Speed));
Stub(AccessTools.Method(typeof(Creature), "GetEquippedMeleeWeapon"), nameof(Stubs.Wielded));
Stub(AccessTools.Method(typeof(WorldObject), "HandleCastSpell"), nameof(Stubs.PetSpell));
Stub(AccessTools.Method(typeof(Fae), "Heal"), nameof(Stubs.Healed));
Creature Full() => new(Fae.Looks(FaeKind.Ember, 1, 2500), new ObjectGuid(next++));
Stubs.Around = Enumerable.Range(0, 8).Select(_ => Full()).ToList();
var arrow = Make<GenericObject>(4); var sword = Make<MeleeWeapon>(5);
string Hit(Player p, bool missile) { Stubs.Hits.Clear(); Stubs.Heals = 0; arrow.ProjectileSource = p; p.DamageTarget(Full(), missile ? arrow : sword); return string.Join(" ", Stubs.Hits); }
Check("Ranger tier 1", "100 50 50", Hit(Is(ClassId.Ranger, 1), true));
Check("Ranger tier 20", "100 100 100 100 100 100 100", Hit(Is(ClassId.Ranger, 20), true));
Check("  a sword doesn't split", "100", Hit(Is(ClassId.Ranger, 20), false));
Check("Blood Lord tier 5", "100 60 60", Hit(Is(ClassId.BloodLord, 5), false)); Near("  heals 4% of 220", 8.8, Stubs.Heals);
Check("  arrows don't", "100", Hit(Is(ClassId.BloodLord, 5), true)); Near("  nor heal", 0, Stubs.Heals);
Check("no class", "100", Hit(Someone(275), true));
var rogue = Is(ClassId.Rogue, 20);
sword.WeaponSkill = Skill.FinesseWeapons; Stubs.Weapon = sword; Near("Rogue is faster", 1.5, rogue.GetAnimSpeed()); Stubs.BaseSpeed = 2.5f; Near("  up to 3", 3, rogue.GetAnimSpeed()); Stubs.BaseSpeed = 1;
Near("  others aren't", 1, Is(ClassId.BloodLord, 20).GetAnimSpeed());
Check("  plain hit", "100", Hit(rogue, false)); Stubs.Critical = true; Check("  critical hit", "130", Hit(rogue, false)); Check("  shown as a sneak attack", true, Stubs.Last.AttackConditions.HasFlag(AttackConditions.SneakAttack)); Stubs.Critical = false;
sword.WeaponSkill = Skill.HeavyWeapons; Near("  not with a heavy weapon", 1, rogue.GetAnimSpeed());

// Pets and Guardians.
Near("pet, one attacker", 0.25, Summoner.Resist(1, 0)); Near("  three", 0.35, Summoner.Resist(3, 0)); Near("  ten", 0.5, Summoner.Resist(10, 0)); Near("  ten on a tier 20 Summoner's", 0.6, Summoner.Resist(10, 0.1f));
float Blow(Creature by, Creature on) => DamageEvent.CalculateDamage(by, on, null).Damage;
var pet = Make<CombatPet>(6); pet.P_PetOwner = Someone(275);
Near("anyone's pet takes 25% less", 75, Blow(Monster(), pet)); Near("  and hits as before", 100, Blow(pet, Monster()));
pet.P_PetOwner = Is(ClassId.Summoner, 20); Stubs.PetSpells.Clear();
Near("a tier 20 Summoner's takes 35% less", 65, Blow(Monster(), pet)); Near("  and hits 50% harder", 150, Blow(pet, Monster()));
for (int i = 0; i < 2000; i++) Blow(pet, Monster());
Check($"  vulnerability on about 30% ({Stubs.PetSpells.Count / 20.0}%)", true, Stubs.PetSpells.Count is > 500 and < 700); Check("  matching the hit", "BladeVulnerabilityOther8", string.Join(",", Stubs.PetSpells.Distinct()));
pet.P_PetOwner.Skills[Skill.LifeMagic].PropertiesSkill.SAC = SkillAdvancementClass.Trained; Stubs.PetSpells.Clear(); for (int i = 0; i < 100; i++) Blow(pet, Monster());
Check("  none with Life Magic only trained", 0, Stubs.PetSpells.Count);
var guard = Is(ClassId.Guardian, 20); AccessTools.Property(typeof(WorldObject), "PhysicsObj").SetValue(guard, RuntimeHelpers.GetUninitializedObject(typeof(ACE.Server.Physics.PhysicsObj)));
guard.Biota.PropertiesAttribute2nd = new Dictionary<PropertyAttribute2nd, PropertiesAttribute2nd>(); guard.Vitals[PropertyAttribute2nd.MaxHealth] = new CreatureVital(guard, PropertyAttribute2nd.MaxHealth); guard.Vitals[PropertyAttribute2nd.MaxHealth].Current = 100;
var foe = Monster(); foe.IsAwake = true; foe.Tolerance = 0; foe.AttackTarget = w;
Near("tier 20 Guardian takes 20% less", 80, Blow(foe, guard)); Check("  and holds the attacker", true, foe.AttackTarget == guard);
Near("others take it all", 100, Blow(Monster(), Is(ClassId.Ranger, 20))); Near("player against player is untouched", 100, Blow(rogue, guard));
var fire = Bolt(Monster(), DamageType.Fire); Stubs.Hits.Clear(); fire.DamageTarget(guard, 200, false, false, false); fire.DamageTarget(pet, 200, false, false, false);
Check("spells on the Guardian and on a Summoner's pet", "160 130", string.Join(" ", Stubs.Hits));

// Treasure Hunter.
var hunter = Is(ClassId.TreasureHunter, 20); hunter.AvailableLuminance = 0;
hunter.AddLuminance(1000, XpType.Kill); Check("50% more luminance", 1500, hunter.AvailableLuminance);
hunter.AddLuminance(1000, XpType.Admin); Check("  not on what the bank hands back", 2500, hunter.AvailableLuminance);
foreach (var c in Tiers.All) Console.WriteLine($"     {Class(Is(c.Id, 20), "info")}\n     {Class(Is(c.Id, 7), "")}");

// Trainers come with their landblock. The landblock's own things and the entering are stood in for.
Stub(AccessTools.Method(typeof(Landblock), "CreateWorldObjects"), nameof(Stubs.Skip)); Stub(AccessTools.Method(typeof(Landblock), "EnqueueAction"), nameof(Stubs.Later)); Stub(AccessTools.Method(typeof(WorldObject), "EnterWorld"), nameof(Stubs.Enter));
foreach (uint worn in new uint[] { 134, 127, 132 }) DatabaseManager.World.weenieCache[worn] = null;
string Load(ushort id, int refuse = 0)
{
    Stubs.RunQueue(); Stubs.Entered.Clear(); Stubs.Refuse = refuse;
    var block = (Landblock)RuntimeHelpers.GetUninitializedObject(typeof(Landblock));
    AccessTools.Field(typeof(Landblock), "<Id>k__BackingField").SetValue(block, new LandblockId((uint)id << 16 | 0xFFFF));
    AccessTools.Method(typeof(Landblock), "CreateWorldObjects").Invoke(block, null);
    Stubs.RunQueue();
    return string.Join(" ", Stubs.Entered.Select(x => $"{x.Name} {x.Location.Cell:X8} {x.Location.PositionX:0.#} {x.Location.PositionY:0.#}"));
}
Check("a trainer comes with Adventurer's Haven", "Class Trainer 01AC0117 33.5 -18", Load(0x01AC));
foreach (var (town, id, spot) in new[] { ("Holtburg", 0xA9B4, "A9B4002A 137 31.5"), ("Shoushi", 0xDA55, "DA55001D 84 114"), ("Yaraq", 0x7D64, "7D64001A 82 42"), ("Sanamar", 0x33D9, "33D9000C 40 77") })
    Check($"  {town} has a portal there and no trainer", $"Adventurer's Haven {spot}", Load((ushort)id));
Check("  nowhere else", "", Load(0xA9B5)); Check("  next to a spot that's taken", "Adventurer's Haven A9B4002A 138.5 31.5", Load(0xA9B4, 1));
var gate = (Portal)Stubs.Entered[0]; Check("  the portal leads behind the Haven's entrance", "01AC010C 10.28 -19.9", $"{gate.Destination.Cell:X8} {gate.Destination.PositionX} {gate.Destination.PositionY}"); Check("  isn't saved", false, gate.IsDynamicThatShouldPersistToShard()); Check("  and takes any level", true, gate.MinLevel is null or 0);
foreach (var at in Mod.Settings.Trainers.Portals) Check($"  {at.Name}'s cell is right", at.Cell, new Position(at.Cell & 0xFFFF0000, at.X, at.Y, at.Z, 0, 0, at.RotationZ, at.W).Cell);
var older = System.Text.Json.JsonSerializer.Deserialize<TrainerSettings>("""{"Name":"Old Name","Places":[{"Name":"Holtburg","Cell":2847145002,"X":128.5,"Y":31.5,"Z":94.01},{"Name":"By hand","Cell":1,"X":1,"Y":1,"Z":1}]}""");
older.Renew(); Check("a settings file from the towns moves to the Haven", "Adventurer's Haven", string.Join(",", older.Places.Select(x => x.Name))); Check("  and keeps the rest", "Old Name", older.Name);
older.Places.Add(new("By hand", 1, 1, 1, 1, 1, 0)); older = System.Text.Json.JsonSerializer.Deserialize<TrainerSettings>(System.Text.Json.JsonSerializer.Serialize(older)); older.Renew(); Check("  a trainer placed after that stays", 2, older.Places.Count);
Stubs.Said.Clear(); AccessTools.Method(typeof(LevelPatches), "Invite").Invoke(null, new object[] { Someone(5) });
Check("level 5 is told where", "You can choose a class. /class list shows them, and /class choose <name> picks one from anywhere. Class Trainers are in Adventurer's Haven. Portals to Adventurer's Haven are in Holtburg, Shoushi, Yaraq, Sanamar.", Stubs.Said.LastOrDefault());

Check("faults", 0, Stubs.Faults);
direct.Dispose();
Console.WriteLine(failed == 0 ? "All good." : $"{failed} WRONG");
return failed == 0 ? 0 : 1;

static class Stubs
{
    public static readonly List<string> Said = new();
    public static readonly List<int> Hits = new();
    public static List<Creature> Around = new();
    public static bool Hear(string msg) { Said.Add(msg); return false; }
    public static Player Who;
    public static bool Answering(ref Player __result) { __result = Who; return false; }
    public static int Faults;
    public static bool Fault(string message, ModManager.LogLevel level) { if (level == ModManager.LogLevel.Info) return false; Console.WriteLine($"WRONG fault: {message}"); Faults++; return false; }
    public static bool Skip() => false;
    public static bool NoError(ref List<WeenieErrorWithString> __result) { __result = null; return false; }
    public static bool Default(bool fallback, ref Property<bool> __result) { __result = new Property<bool>(fallback, ""); return false; }
    public static bool DefaultDouble(double fallback, ref Property<double> __result) { __result = new Property<double>(fallback, ""); return false; }
    public static bool Near(int count, ref List<Creature> __result) { __result = Around.Take(count).ToList(); return false; }
    public static bool SpellDamage(ref float? __result) { __result = 100; return false; }
    public static bool SpellHit(float damage) { Hits.Add((int)Math.Round(damage)); return false; }
    private static uint guid = 0x80100000;
    public static bool NewGuid(ref ObjectGuid __result) { __result = new ObjectGuid(guid++); return false; }
    public static bool Fifty(ref uint __result) { __result = 50; return false; }
    public static uint Skill = 100;
    public static bool No(ref bool __result) { __result = false; return false; }
    public static bool Yes(ref bool __result) { __result = true; return false; }
    public static bool SkillOf(ref uint __result) { __result = Skill; return false; }
    public static bool NoEnchantments(ref List<PropertiesEnchantmentRegistry> __result) { __result = new(); return false; }
    public static bool LoadSpell(Spell __instance, uint spellID)
    {
        __instance._spell = new ACE.Database.Models.World.Spell { Id = spellID };
        __instance._spellBase = (ACE.DatLoader.Entity.SpellBase)RuntimeHelpers.GetUninitializedObject(typeof(ACE.DatLoader.Entity.SpellBase));
        AccessTools.Property(typeof(ACE.DatLoader.Entity.SpellBase), "MetaSpellId").SetValue(__instance._spellBase, spellID);
        return false;
    }
    private static readonly Queue<IAction> queue = new();
    public static int Refuse;
    public static readonly List<WorldObject> Entered = new();
    public static bool Enter(WorldObject __instance, ref bool __result) { __result = Refuse-- <= 0; if (__result) Entered.Add(__instance); return false; }
    public static bool Later(IAction action) { queue.Enqueue(action); return false; }
    public static void RunQueue() { while (queue.TryDequeue(out var next)) next.Act(); }
    public static bool Appear(Fae __instance, ref bool __result) { __instance.Location = new Position(__instance.P_PetOwner.Location); __result = true; return false; }
    public static bool Destroyed(WorldObject __instance) { AccessTools.Property(typeof(WorldObject), "IsDestroyed").SetValue(__instance, true); return false; }
    public static bool Critical, Miss;
    public static DamageEvent Last;
    public static float Heals, BaseSpeed = 1;
    public static WorldObject Weapon;
    public static readonly List<string> PetSpells = new();
    public static bool Weigh(ref DamageEvent __result) { __result = Last = new DamageEvent { Damage = 100, IsCritical = Critical, Evaded = Miss, SneakAttackMod = 1, CombatType = CombatType.Melee, DamageType = DamageType.Slash }; return false; }
    public static bool Strike(Player __instance, Creature target, WorldObject damageSource, ref DamageEvent __result) { __result = DamageEvent.CalculateDamage(__instance, target, damageSource); Hits.Add((int)Math.Round(__result.Damage)); return false; }
    public static bool Speed(ref float __result) { __result = BaseSpeed; return false; }
    public static bool Wielded(ref WorldObject __result) { __result = Weapon; return false; }
    public static bool PetSpell(Spell spell, ref bool __result) { PetSpells.Add($"{(SpellId)spell.Id}"); __result = true; return false; }
    public static bool Healed(float amount) { Heals += amount; return false; }
    public static bool Consume(Player __instance, WorldObject item, int amount, ref bool __result)
    {
        int left = (item.StackSize ?? 1) - amount;
        if (left <= 0) __instance.Inventory.Remove(item.Guid);
        else { item.SetProperty(PropertyInt.StackSize, left); item.SetProperty(PropertyInt.Value, left); }
        __instance.UpdateCoinValue();
        __result = true;
        return false;
    }
}
