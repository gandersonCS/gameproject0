using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CIS580.UI;
using CIS580.UI.Widgets;
using MechaHorde.Progress;

namespace MechaHorde.Views;

/// <summary>
/// "Achievement unlocked" toasts: each slides in at the bottom right when an achievement is
/// earned, stays for a few seconds, and slides out (several queue up, one after another).
/// It never takes input.
/// </summary>
public class AchievementToastLayer : Layer
{
    private const float SlideTime = 0.3f, ShowTime = 3.2f;
    private static readonly Color Gold = new(255, 190, 70), Cyan = new(110, 225, 255);

    private readonly Queue<Achievement> _queue = new();
    private AchievementService _achievements;
    private Achievement _current;
    private float _time;

    public AchievementToastLayer()
    {
        IsPopup = true;
        InputMode = InputMode.None;
    }

    protected override void Load()
    {
        // The service lives as long as the game, so stop listening when the toasts go
        _achievements = Game.Services.GetService<AchievementService>();
        if (_achievements != null)
        {
            _achievements.Unlocked += Enqueue;
            Removed += () => _achievements.Unlocked -= Enqueue;
        }
    }

    private void Enqueue(Achievement achievement) => _queue.Enqueue(achievement);

    public override void Update(GameTime gameTime)
    {
        if (_current == null)
        {
            if (_queue.Count == 0)
                return;
            _current = _queue.Dequeue();
            _time = 0;
            Theme.Sounds.Play(UiSound.Confirm);
        }

        _time += (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_time > ShowTime + SlideTime * 2)
            _current = null;
    }

    public override void Draw(GameTime gameTime)
    {
        if (_current == null)
            return;

        // Slides in from the right, then back out
        float slideIn = Math.Clamp(_time / SlideTime, 0, 1);
        float slideOut = Math.Clamp((_time - SlideTime - ShowTime) / SlideTime, 0, 1);
        float offset = (1 - EaseOut(slideIn)) + slideOut * slideOut;

        var font = Theme.TextFont;
        const float width = 560, height = 118, margin = 32;
        var panel = new Rectangle((int)(UiSize.X - margin - width + offset * (width + margin)),
            (int)(UiSize.Y - margin - height - 60), (int)width, (int)height);
        var blank = Stack.BlankTexture;
        float alpha = Transition.Alpha;

        SpriteBatch.Begin(transformMatrix: UiTransform);
        SpriteBatch.Draw(blank, panel, Color.Black * (0.8f * alpha));
        SpriteBatch.Draw(blank, new Rectangle(panel.X, panel.Y, 8, panel.Height), Gold * alpha);
        SpriteBatch.Draw(blank, new Rectangle(panel.X, panel.Y, panel.Width, 2), Cyan * (0.6f * alpha));
        SpriteBatch.Draw(blank, new Rectangle(panel.X, panel.Bottom - 2, panel.Width, 2), Cyan * (0.6f * alpha));
        SpriteBatch.DrawString(font, "ACHIEVEMENT UNLOCKED", new Vector2(panel.X + 28, panel.Y + 14), Gold * alpha,
            0, Vector2.Zero, 0.5f, SpriteEffects.None, 0);
        SpriteBatch.DrawString(font, _current.Name.ToUpperInvariant(), new Vector2(panel.X + 28, panel.Y + 42), Color.White * alpha,
            0, Vector2.Zero, 0.72f, SpriteEffects.None, 0);
        SpriteBatch.DrawString(font, _current.Description, new Vector2(panel.X + 28, panel.Y + 82), Cyan * (0.85f * alpha),
            0, Vector2.Zero, 0.45f, SpriteEffects.None, 0);
        SpriteBatch.End();
    }

    private static float EaseOut(float t) => 1 - (1 - t) * (1 - t) * (1 - t);
}
