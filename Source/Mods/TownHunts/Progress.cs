using ACE.Database.Models.Shard;

namespace TownHunts;

/// <summary>Where a character stands. Kept in the character's own quest list, so it lasts through logins and restarts and leaves with the character.</summary>
public static class Progress
{
    private const string Prefix = "TownHunt.", Choice = Prefix + "Weapon";

    private static string Active(Hunt hunt) => Prefix + hunt.Id;
    private static string Finished(Hunt hunt) => Prefix + hunt.Id + ".Done";

    private static CharacterPropertiesQuestRegistry Get(Player player, string name) => player.QuestManager.GetQuest(name);

    // Not through QuestManager.SetQuestCompletions: that caps the number at 0 for a quest the world database doesn't list.
    private static void Set(Player player, string name, int number)
    {
        var entry = player.Character.GetOrCreateQuest(name, player.CharacterDatabaseLock, out bool created);
        if (created) entry.CharacterId = player.Guid.Full;
        entry.NumTimesCompleted = number;
        entry.LastTimeCompleted = (uint)Time.GetUnixTime();
        player.CharacterChangesDetected = true;
    }

    /// <summary>Kills so far, or null when not on this hunt.</summary>
    public static int? Kills(Player player, Hunt hunt) => Get(player, Active(hunt))?.NumTimesCompleted;

    public static int TimesDone(Player player, Hunt hunt) => Get(player, Finished(hunt))?.NumTimesCompleted ?? 0;

    public static void Start(Player player, Hunt hunt) => Set(player, Active(hunt), 0);

    /// <summary>For tests: any number of kills.</summary>
    public static void SetKills(Player player, Hunt hunt, int kills) => Set(player, Active(hunt), kills);

    public static void Finish(Player player, Hunt hunt)
    {
        int times = TimesDone(player, hunt) + 1;
        player.QuestManager.Erase(Active(hunt));
        Set(player, Finished(hunt), times);
    }

    public static void Forget(Player player, Hunt hunt)
    {
        player.QuestManager.Erase(Active(hunt));
        player.QuestManager.Erase(Finished(hunt));
    }

    /// <summary>Time until this hunt can be taken again. Zero or less: now.</summary>
    public static TimeSpan Wait(Player player, Hunt hunt) => Get(player, Finished(hunt)) is not { } done ? TimeSpan.Zero
        : TimeSpan.FromSeconds(done.LastTimeCompleted + Mod.Settings.RepeatHours * 3600 - Time.GetUnixTime());

    /// <summary>Above RepeatUntilLevel a hunt is there once.</summary>
    public static bool Outgrown(Player player, Hunt hunt) => TimesDone(player, hunt) > 0 && (player.Level ?? 1) > Mod.Settings.RepeatUntilLevel;

    public enum WeaponChoice { NotYet, Open, Taken }

    public static WeaponChoice Weapon(Player player) => (WeaponChoice)(Get(player, Choice)?.NumTimesCompleted ?? 0);
    public static void SetWeapon(Player player, WeaponChoice choice) => Set(player, Choice, (int)choice);

    /// <summary>One more kill, if the character is on the hunt and still needs it.</summary>
    public static void Count(Player player, Hunt hunt)
    {
        if (Kills(player, hunt) is not { } kills || kills >= hunt.Kills) return;
        Set(player, Active(hunt), ++kills);
        player.SendMessage(kills < hunt.Kills ? $"{hunt.Town} hunt: {kills} of {hunt.Kills} {hunt.Monsters}."
            : $"{hunt.Town} hunt: {kills} of {hunt.Kills} {hunt.Monsters}. Done! Go back to the {hunt.HunterName} in {hunt.Town} for your reward.");
    }
}

[HarmonyPatch]
public static class Kills
{
    /// <summary>Everyone who hurt it, with their own hands or a pet, and with them the fellows near them. Each counts it once.</summary>
    public static HashSet<Player> Hunters(Creature dead)
    {
        var hunters = new HashSet<Player>();
        foreach (var damage in dead.DamageHistory.TotalDamage.Values)
        {
            if (damage.TotalDamage <= 0) continue;
            var player = damage.TryGetAttacker() as Player ?? (damage.PetOwner is null ? null : damage.TryGetPetOwner());
            if (player is null) continue;
            hunters.Add(player);
            if (Mod.Settings.ShareWithFellowship && player.Fellowship is { } fellowship) hunters.UnionWith(fellowship.WithinRange(player));
        }
        return hunters;
    }

    public static bool Counts(Hunt hunt, Creature dead) => dead.CreatureType is { } kind && hunt.Kinds.Contains(kind) && (dead.Level ?? 0) >= hunt.MinMonsterLevel;

    [HarmonyPrefix, HarmonyPatch(typeof(Creature), nameof(Creature.OnDeath), typeof(DamageHistoryInfo), typeof(DamageType), typeof(bool))]
    private static void Died(Creature __instance)
    {
        // The server asks again for the message of a death it has dealt with.
        if (__instance.onDeathEntered || __instance is Player or Pet) return;
        Mod.Safely("kill", () =>
        {
            var hunts = Mod.Settings.Hunts.Where(x => Counts(x, __instance)).ToList();
            if (hunts.Count == 0) return;
            foreach (var player in Hunters(__instance))
                player.EnqueueAction(new ActionEventDelegate(() => Mod.Safely("kill", () => hunts.ForEach(x => Progress.Count(player, x)))));
        });
    }
}
