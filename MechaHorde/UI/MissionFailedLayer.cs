using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CIS580.Input;
using CIS580.UI.Widgets;
using MechaHorde.Campaign;

namespace MechaHorde.UI;

/// <summary>
/// Shown over the level when Sara goes down: how far she got toward the goal, and a choice
/// to retry the mission, go back to the lab, or go back to the title screen. There's no
/// backing out of it.
/// </summary>
public class MissionFailedLayer : MechaMenuLayer
{
    private readonly string _summary;

    /// <param name="mission">The mission that was failed</param>
    /// <param name="wavesSurvived">How many waves Sara cleared before going down</param>
    /// <param name="onRetry">Called to play the mission again</param>
    /// <param name="onReturnToLab">Called to go back to the lab</param>
    /// <param name="onReturnToTitle">Called to go back to the title screen</param>
    public MissionFailedLayer(Mission mission, int wavesSurvived, Action onRetry, Action onReturnToLab,
        Action onReturnToTitle)
        : base("Mission Failed")
    {
        IsPopup = true;
        DimBackground = true;
        TitleColor = new Color(255, 70, 60);
        _summary = mission.WavesToSurvive > 0
            ? $"GOAL: {mission.Goal.ToUpperInvariant()}   -   SURVIVED {wavesSurvived} OF {mission.WavesToSurvive}"
            : $"SURVIVED {wavesSurvived} WAVES";

        Menu.Add(new ButtonItem("Retry Mission", _ => onRetry()))
            .Add(new ButtonItem("Return to Lab", _ => onReturnToLab()))
            .Add(new ButtonItem("Return to Title Screen", _ => onReturnToTitle()));
    }

    /// <summary>
    /// There's nothing to go back to: one of the choices has to be made
    /// </summary>
    protected override void OnCancel(InputSource source)
    {
    }

    public override void Draw(GameTime gameTime)
    {
        base.Draw(gameTime);
        SpriteBatch.Begin(transformMatrix: UiTransform);
        SpriteBatch.DrawString(Theme.TextFont, _summary, new Vector2(64, 175), new Color(255, 190, 70) * Transition.Alpha,
            0, Vector2.Zero, 0.6f, SpriteEffects.None, 0);
        SpriteBatch.End();
    }
}
