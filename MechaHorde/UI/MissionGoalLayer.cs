using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CIS580.UI;
using MechaHorde.Campaign;
using MechaHorde.Gameplay;

namespace MechaHorde.UI;

/// <summary>
/// The mission's briefing card, shown on the right of the pause menu: which mission this is,
/// its goal, and how far along it Sara is. It never takes input (the pause menu does).
/// </summary>
public class MissionGoalLayer : Layer
{
    private static readonly Color Gold = new(255, 190, 70), Cyan = new(110, 225, 255);

    private readonly Mission _mission;
    private readonly Battlefield _battlefield;

    public MissionGoalLayer(Mission mission, Battlefield battlefield)
    {
        _mission = mission;
        _battlefield = battlefield;
        IsPopup = true;
        InputMode = InputMode.None;
    }

    public override void Draw(GameTime gameTime)
    {
        float alpha = Transition.Alpha;
        var font = Theme.TextFont;
        var blank = Stack.BlankTexture;
        const float width = 640, height = 360, margin = 64;
        float slide = Transition.Offset * 200;
        var panel = new Rectangle((int)(UiSize.X - margin - width + slide), 250, (int)width, (int)height);

        SpriteBatch.Begin(transformMatrix: UiTransform);
        SpriteBatch.Draw(blank, panel, Color.Black * (0.7f * alpha));
        DrawOutline(panel, Cyan * (0.5f * alpha));

        int x = panel.X + 36;
        float y = panel.Y + 28;
        Text($"MISSION {_mission.Numeral}", x, ref y, 0.55f, Gold * alpha);
        Text(_mission.Name, x, ref y, 1.0f, Color.White * alpha);
        y += 10;
        SpriteBatch.Draw(blank, new Rectangle(x, (int)y, panel.Width - 72, 2), Cyan * (0.6f * alpha));
        y += 20;

        Text("GOAL", x, ref y, 0.55f, Gold * alpha);
        Text(_mission.Goal.ToUpperInvariant(), x, ref y, 0.75f, Cyan * alpha);
        y += 12;

        // How far along the goal Sara is: the waves cleared, and her health
        var spawner = _battlefield.Spawner;
        int cleared = spawner.IsBetweenWaves || spawner.IsComplete ? spawner.Wave : Math.Max(0, spawner.Wave - 1);
        Text("PROGRESS", x, ref y, 0.55f, Gold * alpha);
        string progress = _mission.WavesToSurvive > 0
            ? $"{cleared} of {_mission.WavesToSurvive} waves cleared"
            : $"{cleared} waves cleared";
        Text(progress, x, ref y, 0.6f, Color.White * alpha);
        Text($"Health {_battlefield.Player.Health} / {Player.MaxHealth}", x, ref y, 0.6f, Color.White * (0.8f * alpha));
        SpriteBatch.End();

        void Text(string text, int left, ref float top, float scale, Color color)
        {
            SpriteBatch.DrawString(font, text, new Vector2(left, top), color, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
            top += font.LineSpacing * scale + 4;
        }
    }

    private void DrawOutline(Rectangle r, Color color)
    {
        var blank = Stack.BlankTexture;
        SpriteBatch.Draw(blank, new Rectangle(r.X, r.Y, r.Width, 2), color);
        SpriteBatch.Draw(blank, new Rectangle(r.X, r.Bottom - 2, r.Width, 2), color);
        SpriteBatch.Draw(blank, new Rectangle(r.X, r.Y, 2, r.Height), color);
        SpriteBatch.Draw(blank, new Rectangle(r.Right - 2, r.Y, 2, r.Height), color);
    }
}
