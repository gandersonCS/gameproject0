using System.Collections.Generic;

namespace MechaHorde.Campaign;

/// <summary>
/// One of the campaign's missions
/// </summary>
/// <param name="Number">Its place in the campaign, from 1</param>
/// <param name="Name">Its name</param>
/// <param name="Objective">What Sara has to do, shown in the mission briefing</param>
/// <param name="Location">Where it takes place</param>
/// <param name="IsUnlocked">Whether it can be played yet</param>
/// <param name="WavesToSurvive">The goal: how many waves Sara has to survive to complete it</param>
public sealed record Mission(int Number, string Name, string Objective, string Location, bool IsUnlocked,
    int WavesToSurvive = 0)
{
    /// <summary>
    /// The goal that completes the mission, e.g. "Survive 10 waves", shown in the briefing, on
    /// the HUD and in the pause menu
    /// </summary>
    public string Goal => WavesToSurvive > 0 ? $"Survive {WavesToSurvive} waves" : "Classified";

    private static readonly string[] Numerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

    /// <summary>
    /// Its number in Roman numerals, e.g. "IV"
    /// </summary>
    public string Numeral => Number >= 1 && Number <= Numerals.Length ? Numerals[Number - 1] : Number.ToString();
}

/// <summary>
/// The campaign's eight missions. Each is a set of waves to survive. For now only the first,
/// the city (the game as it already plays), is unlocked; the rest are placeholders until
/// they're built.
/// </summary>
public static class Missions
{
    public static IReadOnlyList<Mission> All { get; } = new[]
    {
        new Mission(1, "CITY",
            "The robot hordes have broken through into the city. Hold the streets and drive them back.",
            "THE CITY", true, WavesToSurvive: 10),
        new Mission(2, "MISSION II", "Classified.", "UNKNOWN", false),
        new Mission(3, "MISSION III", "Classified.", "UNKNOWN", false),
        new Mission(4, "MISSION IV", "Classified.", "UNKNOWN", false),
        new Mission(5, "MISSION V", "Classified.", "UNKNOWN", false),
        new Mission(6, "MISSION VI", "Classified.", "UNKNOWN", false),
        new Mission(7, "MISSION VII", "Classified.", "UNKNOWN", false),
        new Mission(8, "MISSION VIII", "Classified.", "UNKNOWN", false),
    };
}
