using System;
using System.Collections.Generic;
using System.Linq;
using CIS580.Settings;
using MechaHorde.Simulation;

namespace MechaHorde.Progress;

/// <summary>
/// One of the game's achievements
/// </summary>
/// <param name="Id">How the game refers to it when reporting progress</param>
/// <param name="Name">Its name, shown when it's unlocked</param>
/// <param name="Description">How to earn it</param>
/// <param name="Target">The progress that unlocks it (e.g. 10 for "survive 10 waves")</param>
public sealed record Achievement(string Id, string Name, string Description, uint Target);

/// <summary>
/// The game's achievements: it is the <see cref="IAchievementService"/> game service, so any
/// part of the game can report progress through <c>Game.Services</c>. Progress is saved with the
/// player's settings, so it carries over between plays, and <see cref="Unlocked"/> is raised the
/// moment an achievement is earned (the game shows a toast).
/// </summary>
public sealed class AchievementService : IAchievementService
{
    private const string FileName = "achievements.json";

    /// <summary>
    /// Every achievement in the game
    /// </summary>
    public static IReadOnlyList<Achievement> All { get; } = new[]
    {
        new Achievement(Ids.FirstBlood, "First Blood", "Destroy your first robot", 1),
        new Achievement(Ids.CitySaved, "The City Holds", "Survive all 10 waves of Mission I", 10),
        new Achievement(Ids.Untouchable, "Untouchable", "Clear a wave without getting hit", 1),
        new Achievement(Ids.Scrapper, "Scrapper", "Destroy 250 robots", 250),
    };

    /// <summary>
    /// The achievements' ids
    /// </summary>
    public static class Ids
    {
        public const string FirstBlood = "first_blood";
        public const string CitySaved = "city_saved";
        public const string Untouchable = "untouchable";
        public const string Scrapper = "scrapper";
    }

    private readonly SettingsStore _store;
    private readonly Dictionary<string, uint> _progress;
    private bool _dirty;

    /// <param name="store">Where the progress is saved</param>
    public AchievementService(SettingsStore store)
    {
        _store = store;
        _progress = store?.Load(FileName, () => new Dictionary<string, uint>()) ?? new Dictionary<string, uint>();
    }

    /// <summary>
    /// Raised when an achievement is unlocked
    /// </summary>
    public event Action<Achievement> Unlocked;

    /// <summary>
    /// How far the player has got toward an achievement
    /// </summary>
    public uint ProgressOf(string id) => _progress.TryGetValue(id, out uint value) ? value : 0;

    /// <summary>
    /// Whether the player has earned an achievement
    /// </summary>
    public bool IsUnlocked(string id)
    {
        var achievement = Find(id);
        return achievement != null && ProgressOf(id) >= achievement.Target;
    }

    /// <inheritdoc/>
    public void UpdateAchievment(string achievement, uint progress)
    {
        var found = Find(achievement);
        if (found == null || progress <= ProgressOf(achievement))
            return;

        bool wasUnlocked = IsUnlocked(achievement);
        _progress[achievement] = Math.Min(progress, found.Target);
        _dirty = true;

        if (!wasUnlocked && IsUnlocked(achievement))
        {
            Save();
            Unlocked?.Invoke(found);
        }
    }

    /// <summary>
    /// Adds to the progress toward an achievement (e.g. one more robot destroyed)
    /// </summary>
    public void AddProgress(string achievement, uint amount = 1)
        => UpdateAchievment(achievement, ProgressOf(achievement) + amount);

    /// <summary>
    /// Saves the progress, if it has changed (e.g. at the end of a mission)
    /// </summary>
    public void Save()
    {
        if (!_dirty)
            return;
        _store?.Save(FileName, _progress);
        _dirty = false;
    }

    private static Achievement Find(string id) => All.FirstOrDefault(a => a.Id == id);
}
