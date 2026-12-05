using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CIS580.UI;
using MechaHorde.Audio;
using MechaHorde.Campaign;
using MechaHorde.Gameplay;

namespace MechaHorde.Views;

/// <summary>
/// The end of a completed mission, played over the level, to the suit-up's music ("Black Rock"):
/// black bars close in like a film, and on the music's drop "MISSION COMPLETE" slams in with a
/// flash. Sara turns and walks off the screen while the goal and the mission's stats come up;
/// as the music ends, the helmet's forge hit rings out, then it fades to black and calls
/// <c>onFinished</c> (to go back to the lab). It never takes input.
/// </summary>
public class VictoryLayer : Layer
{
    // The timeline, in seconds (the music's drop is at 1.65 s and it ends at 5.5 s)
    private const float BarsIn = 0.6f, Slam = 1.65f, WalkOff = 2.0f, Details = 2.4f,
        MusicEnds = 5.5f, FadeOut = 6.4f, Finished = 7.3f;

    private static readonly Color Gold = new(255, 190, 70), Cyan = new(110, 225, 255);

    private readonly Mission _mission;
    private readonly Battlefield _battlefield;
    private readonly Action _onWalkOff;
    private readonly Action _onFinished;
    private GameAudio _audio;
    private float _time;
    private bool _started, _walked, _hit, _finished;

    /// <param name="mission">The mission that was completed</param>
    /// <param name="battlefield">Its level (for the stats)</param>
    /// <param name="onWalkOff">Called when Sara should walk off the screen</param>
    /// <param name="onFinished">Called once the screen has faded to black</param>
    public VictoryLayer(Mission mission, Battlefield battlefield, Action onWalkOff, Action onFinished)
    {
        _mission = mission;
        _battlefield = battlefield;
        _onWalkOff = onWalkOff;
        _onFinished = onFinished;
        IsPopup = true;
        InputMode = InputMode.None;
    }

    protected override void Load()
    {
        _audio = Game.Services.GetService<GameAudio>();
    }

    public override void Update(GameTime gameTime)
    {
        if (!_started)
        {
            _started = true;
            _audio?.PlaySuitUpMusic();
            return;
        }

        _time += (float)gameTime.ElapsedGameTime.TotalSeconds;

        if (!_walked && _time >= WalkOff)
        {
            _walked = true;
            _onWalkOff?.Invoke();
        }
        if (!_hit && _time >= MusicEnds)
        {
            _hit = true;
            _audio?.PlayHelmetForge();
        }
        if (!_finished && _time >= Finished)
        {
            _finished = true;
            _onFinished?.Invoke();
        }
    }

    public override void Draw(GameTime gameTime)
    {
        var screen = UiSize;
        var blank = Stack.BlankTexture;

        SpriteBatch.Begin(transformMatrix: UiTransform);

        // Film bars close in from the top and bottom
        float bars = EaseOut(Math.Clamp(_time / BarsIn, 0, 1));
        int barHeight = (int)(screen.Y * 0.12f * bars);
        SpriteBatch.Draw(blank, new Rectangle(0, 0, (int)screen.X, barHeight), Color.Black);
        SpriteBatch.Draw(blank, new Rectangle(0, (int)screen.Y - barHeight, (int)screen.X, barHeight), Color.Black);

        // "MISSION COMPLETE" slams in on the drop: big, then down to size, with a cyan rule
        // drawn out from the middle beneath it
        float sinceSlam = _time - Slam;
        if (sinceSlam >= 0)
        {
            var titleFont = Theme.TitleFont;
            const string title = "MISSION COMPLETE";
            float settle = EaseOut(Math.Clamp(sinceSlam / 0.18f, 0, 1));
            float pulse = _time >= MusicEnds ? 0.08f * MathF.Max(0, 1 - (_time - MusicEnds) / 0.4f) : 0;
            var size = titleFont.MeasureString(title);
            // Settles at a size that fits the screen whatever the font's size
            float fit = MathF.Min(1.25f, screen.X * 0.8f / size.X);
            float scale = MathHelper.Lerp(fit * 1.6f, fit, settle) + pulse * fit;
            var center = new Vector2(screen.X / 2, screen.Y * 0.36f);

            // A dark band behind it, so it reads over the city
            float band = EaseOut(Math.Clamp(sinceSlam / 0.3f, 0, 1));
            SpriteBatch.Draw(blank, new Rectangle(0, (int)(center.Y - 110), (int)screen.X, 220), Color.Black * (0.55f * band));

            SpriteBatch.DrawString(titleFont, title, center + new Vector2(4, 4), Color.Black * (0.6f * settle),
                0, size / 2, scale, SpriteEffects.None, 0);
            SpriteBatch.DrawString(titleFont, title, center, Gold * settle, 0, size / 2, scale, SpriteEffects.None, 0);

            float rule = EaseOut(Math.Clamp((sinceSlam - 0.1f) / 0.5f, 0, 1)) * screen.X * 0.5f;
            SpriteBatch.Draw(blank, new Rectangle((int)(center.X - rule / 2), (int)(center.Y + size.Y * fit / 2 + 6), (int)rule, 3), Cyan);
        }

        // The goal that was met, and how the mission went
        float details = Math.Clamp((_time - Details) / 0.5f, 0, 1);
        if (details > 0)
        {
            var font = Theme.TextFont;
            string goal = $"{_mission.Location} IS SAFE  -  {_mission.WavesToSurvive} WAVES SURVIVED";
            var time = TimeSpan.FromSeconds(_battlefield.GameTimer);
            string stats = $"TIME {(int)time.TotalMinutes}:{time.Seconds:00}     ROBOTS DESTROYED {_battlefield.Spawner.Kills}     SCRAP {_battlefield.Scraplight.Scrap}";
            float rise = (1 - EaseOut(details)) * 20;
            DrawCentered(font, goal, new Vector2(screen.X / 2, screen.Y * 0.36f + 105 + rise), 0.7f, Color.White * details);
            DrawCentered(font, stats, new Vector2(screen.X / 2, screen.Y * 0.36f + 155 + rise), 0.5f, Cyan * (0.85f * details));
        }

        SpriteBatch.End();

        // A white flash on the drop, and another on the final hit
        if (sinceSlam >= 0 && sinceSlam < 0.35f)
            Stack.FillScreen(Color.White * (0.55f * (1 - sinceSlam / 0.35f)));
        float sinceHit = _time - MusicEnds;
        if (sinceHit >= 0 && sinceHit < 0.4f)
            Stack.FillScreen(Color.White * (0.35f * (1 - sinceHit / 0.4f)));

        // Then to black
        float fade = Math.Clamp((_time - FadeOut) / (Finished - FadeOut - 0.1f), 0, 1);
        if (fade > 0)
            Stack.FillScreen(Color.Black * fade);
    }

    private void DrawCentered(SpriteFont font, string text, Vector2 center, float scale, Color color)
    {
        var size = font.MeasureString(text);
        SpriteBatch.DrawString(font, text, center, color, 0, size / 2, scale, SpriteEffects.None, 0);
    }

    private static float EaseOut(float t) => 1 - (1 - t) * (1 - t) * (1 - t);
}
