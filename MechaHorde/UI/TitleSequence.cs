using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;

namespace MechaHorde.UI;

/// <summary>
/// When everything in the title sequence happens, in seconds. Times before the press are from
/// the moment the menu music starts; times after it are from the press.
/// </summary>
/// <remarks>
/// <para>
/// Like Fall of Cybertron's menu, the sequence is timed to the music: if the player presses a
/// button the moment the prompt appears, the main menu slides in exactly as the strings hit in
/// "Uprising" (<see cref="ViolinCue"/>). The fastest path is
/// <see cref="PromptAt"/> + <see cref="WalkOutLength"/> = <see cref="ViolinCue"/>. Waiting longer
/// on the title screen just means the music is further along when the menu arrives.
/// </para>
/// <para>
/// To retime it, change the times here: everything else follows. The music's own landmarks
/// are 9.46 s (the drum hit where the intro hands over to the loop), about 12.5 s (the strings
/// creep in) and 24.5 s (the big string entrance).
/// </para>
/// </remarks>
public static class TitleTimeline
{
    // ---- Before the press: seconds since the music started

    /// <summary>The big string entrance in "Uprising" (a hard hit at 24.50 s)</summary>
    public const double ViolinCue = 24.5;

    /// <summary>"A game by Gheran" fades in, holds through the drums, and fades out</summary>
    public const double CreditsIn = 1.0, CreditsFullyIn = 2.5, CreditsOut = 7.5, CreditsGone = 9.0;

    /// <summary>The ship scene fades up from black just after the intro's last drum hit,
    /// and is fully up as the strings come in</summary>
    public const double SceneIn = 9.6, SceneFullyIn = 13.0;

    /// <summary>The MECHAHORDE logo</summary>
    public const double LogoIn = 14.5, LogoFullyIn = 16.5;

    /// <summary>"PRESS ANY BUTTON" appears, and presses count from here</summary>
    public const double PromptAt = 18.5;

    /// <summary>How long the camera keeps slowly pushing in on the scene</summary>
    public const double CameraPushEnds = 30.0;

    // ---- After the press: seconds since the press

    /// <summary>From the press to the menu being fully on screen (6 s)</summary>
    public const double WalkOutLength = ViolinCue - PromptAt;

    /// <summary>The logo and prompt fade away</summary>
    public const double TextGone = 0.6;

    /// <summary>Sara turns around, then walks back into the dark of the ship</summary>
    public const double TurnAround = 0.25, WalkAwayStart = 0.45;

    /// <summary>The ship scene fades to black behind her</summary>
    public const double SceneOut = 1.3, SceneGone = 2.5;

    /// <summary>The lab fades up as she walks out of its dark doorway</summary>
    public const double LabIn = 2.8, LabFullyIn = 3.8;

    /// <summary>Sara walks from the doorway to her spot, then stops</summary>
    public const double LabWalkStart = 2.8, LabWalkEnd = 4.4;
}

/// <summary>
/// The title sequence's clock and whether the player has pressed a button yet. The title
/// screen and the lab both read it, and the main menu state uses it to know when to bring on
/// the menu.
/// </summary>
/// <remarks>
/// It runs on a real-time clock (as the music player does), so it stays in step with the music
/// even if a frame stalls while content loads.
/// </remarks>
public sealed class TitleSequence
{
    private readonly Stopwatch _clock = new();

    /// <summary>
    /// When the player pressed a button (seconds since the music started), or null if they haven't
    /// </summary>
    public double? PressedAt { get; private set; }

    /// <summary>
    /// Starts the clock: call this as the menu music starts
    /// </summary>
    public void Start() => _clock.Restart();

    /// <summary>
    /// Seconds since the music started
    /// </summary>
    public double Time => _clock.Elapsed.TotalSeconds;

    /// <summary>
    /// True while the title screen is waiting for a button
    /// </summary>
    public bool IsWaiting => PressedAt == null && Time >= TitleTimeline.PromptAt;

    /// <summary>
    /// Seconds since the player pressed a button, or -1 if they haven't
    /// </summary>
    public double SincePress => PressedAt is double pressed ? Time - pressed : -1;

    /// <summary>
    /// The player pressed a button: starts the walk-out if the title screen was waiting for one
    /// </summary>
    /// <returns>True if this started the walk-out</returns>
    public bool Press()
    {
        if (!IsWaiting)
            return false;
        PressedAt = Time;
        return true;
    }

    /// <summary>
    /// How far <paramref name="time"/> is from <paramref name="start"/> to <paramref name="end"/>,
    /// from 0 to 1
    /// </summary>
    public static float Ramp(double time, double start, double end)
        => (float)Math.Clamp((time - start) / (end - start), 0, 1);

    /// <summary>
    /// Eases a 0-1 value in and out (smoothstep)
    /// </summary>
    public static float Smooth(float t) => t * t * (3 - 2 * t);
}

// (Sara's frames, SaraPoses, are in SaraPoses.cs)
