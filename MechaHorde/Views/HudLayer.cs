using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using CIS580.Input;
using CIS580.UI;
using Microsoft.Xna.Framework.Graphics;
using MechaHorde.Gameplay;
using MechaHorde.Simulation;

namespace MechaHorde.Views;

/// <summary>
/// The heads-up display drawn over the world during play.
/// </summary>
/// <remarks>
/// The HUD is a popup (the world stays visible beneath it) that never takes input. It shows
/// the wave, the mission's goal and the Scraplight counter in the top left, Sara's armor gauge
/// (her health) in the bottom left, red screen edges when she's hurt or low, how to pause (using the player's
/// current bindings), and, only when several people are playing, who is who and when players
/// join or leave. (Single player games shouldn't show multiplayer details.)
/// </remarks>
public class HudLayer : Layer
{
    private static readonly TimeSpan MessageDuration = TimeSpan.FromSeconds(2.5);

    private readonly IReadOnlyList<LocalPlayer> _players;
    private readonly Battlefield _battlefield;
    private readonly List<(string Text, TimeSpan Shown)> _messages = new();
    private TimeSpan _now;
    private float _scrapFlash;
    private float _sparkFlash;
    private float _hurtFlash;
    private float _repairFlash;
    private float _alarmPulse;
    private float _coreTime;

    // Sara's armor gauge (from "Core Machines" by Reactorcore): her power core, and a battery
    // cell for each point of health
    private Texture2D _core, _coreOff, _cell, _cellOff, _dangerEdges;
    private const int CoreFrames = 11, CoreSize = 36;
    private const float GaugeScale = 3f;
    private static readonly Color EnergyHigh = new(40, 255, 150), EnergyMid = new(255, 190, 60), EnergyLow = new(255, 60, 60);

    /// <param name="players">The players on this machine</param>
    /// <param name="battlefield">The level being played</param>
    public HudLayer(IReadOnlyList<LocalPlayer> players, Battlefield battlefield)
    {
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _battlefield = battlefield ?? throw new ArgumentNullException(nameof(battlefield));
        _battlefield.Scraplight.Changed += (scrap, sparks) =>
        {
            if (scrap > 0) _scrapFlash = 1f;
            if (sparks > 0) _sparkFlash = 1f;
        };
        _battlefield.PlayerHurt += _ => _hurtFlash = 1f;
        _battlefield.RepairCollected += () => _repairFlash = 1f;
        _battlefield.LowHealthPulse += () => _alarmPulse = 1f;
        IsPopup = true;
        InputMode = InputMode.None;
    }

    private bool IsMultiplayer => _players.Count > 1;

    /// <summary>
    /// Reacts to something that happened in the simulation
    /// </summary>
    public void OnGameEvent(GameEvent gameEvent)
    {
        if (!IsMultiplayer)
            return;

        switch (gameEvent)
        {
            case PlayerJoined joined:
                _messages.Add(($"Player {joined.Player.Value} joined", _now));
                break;
            case PlayerLeft left:
                _messages.Add(($"Player {left.Player.Value} left", _now));
                break;
        }
    }

    public override void Update(GameTime gameTime)
    {
        _now = gameTime.TotalGameTime;
        _messages.RemoveAll(m => _now - m.Shown > MessageDuration);

        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _scrapFlash = Math.Max(0f, _scrapFlash - dt * 4f);
        _sparkFlash = Math.Max(0f, _sparkFlash - dt * 4f);
        _hurtFlash = Math.Max(0f, _hurtFlash - dt * 3f);
        _repairFlash = Math.Max(0f, _repairFlash - dt * 2f);
        _alarmPulse = Math.Max(0f, _alarmPulse - dt * 1.6f);
        // The core spins faster as Sara's health drops
        var sara = _battlefield.Player;
        float strain = 1f - (float)sara.Health / Player.MaxHealth;
        _coreTime += dt * (1f + 2.5f * strain);
    }

    protected override void Load()
    {
        var content = Game.Content;
        _core = content.Load<Texture2D>("Textures/HUD/hud_core");
        _coreOff = content.Load<Texture2D>("Textures/HUD/hud_core_off");
        _cell = content.Load<Texture2D>("Textures/HUD/hud_cell");
        _cellOff = content.Load<Texture2D>("Textures/HUD/hud_cell_off");
        _dangerEdges = content.Load<Texture2D>("Textures/HUD/low_health_edges");
    }

    public override void Draw(GameTime gameTime)
    {
        // Under everything else: the edges of the screen flash red when Sara is hurt, and
        // pulse red with the alarm while her health is low
        DrawDangerEdges();

        var font = Theme.TextFont;
        var screen = UiSize;
        float alpha = Transition.Alpha;
        const float margin = 32;
        const float smallText = 0.7f;

        // Drawn in UI units (1080 tall), so the HUD is the same size relative to the screen at any resolution
        SpriteBatch.Begin(transformMatrix: UiTransform);

        const float statusScale = 0.45f;

        // The mission's goal and how far along it is
        var spawner = _battlefield.Spawner;
        int goal = _battlefield.WavesToSurvive;
        string waveOf = goal > 0 ? $"Wave {spawner.Wave} of {goal}" : $"Wave {spawner.Wave}";
        string waveText = _battlefield.IsMissionComplete
            ? "All waves cleared!"
            : spawner.Wave == 0
                ? $"First wave in {spawner.TimeUntilNextWave:F0}"
                : spawner.IsBetweenWaves
                    ? $"{waveOf} cleared! Next wave in {spawner.TimeUntilNextWave:F0}"
                    : $"{waveOf} - Enemies left: {spawner.EnemiesRemaining}";
        string goalText = goal > 0 ? $"GOAL: SURVIVE {goal} WAVES" : "";
        string statusText = waveText + (goalText.Length > 0 ? "\n" + goalText : "");
        var statusPosition = new Vector2(margin, margin);
        SpriteBatch.DrawString(Theme.TitleFont, waveText, statusPosition,
            new Color(255, 96, 86) * alpha, 0f, Vector2.Zero, statusScale, SpriteEffects.None, 0f);
        if (goalText.Length > 0)
            SpriteBatch.DrawString(Theme.TitleFont, goalText,
                statusPosition + new Vector2(0, Theme.TitleFont.LineSpacing * statusScale),
                new Color(255, 190, 70) * (0.85f * alpha), 0f, Vector2.Zero, statusScale * 0.8f, SpriteEffects.None, 0f);

        // The Scraplight counter, under the status text: scrap in steel grey, sparks in green.
        // Each count flashes white for a moment when it goes up.
        var scraplight = _battlefield.Scraplight;
        var counterPosition = new Vector2(margin,
            statusPosition.Y + Theme.TitleFont.MeasureString(statusText).Y * statusScale + 12f);
        string scrapText = $"Scrap: {scraplight.Scrap}";
        var scrapColor = Color.Lerp(new Color(190, 196, 206), Color.White, _scrapFlash);
        SpriteBatch.DrawString(Theme.TitleFont, scrapText, counterPosition, scrapColor * alpha,
            0f, Vector2.Zero, statusScale, SpriteEffects.None, 0f);
        counterPosition.X += Theme.TitleFont.MeasureString(scrapText + "    ").X * statusScale;
        var sparkColor = Color.Lerp(new Color(90, 255, 110), Color.White, _sparkFlash);
        SpriteBatch.DrawString(Theme.TitleFont, $"Sparks: {scraplight.Sparks}", counterPosition, sparkColor * alpha,
            0f, Vector2.Zero, statusScale, SpriteEffects.None, 0f);

        // How to pause, in the top right, built from each player's current bindings
        var position = new Vector2(screen.X - margin, margin);
        foreach (var player in _players)
        {
            string prefix = IsMultiplayer ? $"Player {player.Id.Value}: " : "";
            string text = $"{prefix}{player.Input.DescribeBindings(StandardControls.Pause)} to pause";
            var size = font.MeasureString(text) * smallText;
            var color = IsMultiplayer ? PlayerColors.For(player.Id) : Theme.TextColor;
            SpriteBatch.DrawString(font, text, position - new Vector2(size.X, 0), color * (0.6f * alpha),
                0f, Vector2.Zero, smallText, SpriteEffects.None, 0f);
            position.Y += font.LineSpacing * smallText;
        }

        SpriteBatch.End();

        // Sara's armor gauge, in the bottom left
        DrawArmorGauge(new Vector2(margin, screen.Y - margin - CoreSize * GaugeScale), alpha);

        SpriteBatch.Begin(transformMatrix: UiTransform);

        // Join and leave messages, fading out, in the bottom left (above the armor gauge)
        position = new Vector2(margin, screen.Y - margin - CoreSize * GaugeScale - 16 - font.LineSpacing * smallText);
        foreach (var (text, shown) in Enumerable.Reverse(_messages))
        {
            float fade = 1f - (float)((_now - shown) / MessageDuration);
            SpriteBatch.DrawString(font, text, position, Theme.TextColor * (fade * alpha),
                0f, Vector2.Zero, smallText, SpriteEffects.None, 0f);
            position.Y -= font.LineSpacing * smallText;
        }

        SpriteBatch.End();
    }

    /// <summary>
    /// Sara's armor gauge, like the power level of her suit: her power core, spinning (faster as
    /// she gets hurt, flickering out when she's low, dark once she's down), then a battery cell
    /// for each point of health. Charged cells glow green, amber below half, red when low; they
    /// flash white when she's hit, and blue when she's repaired.
    /// </summary>
    /// <param name="topLeft">The top left of the gauge, in UI units</param>
    private void DrawArmorGauge(Vector2 topLeft, float alpha)
    {
        var sara = _battlefield.Player;
        int health = sara.Health;
        float time = (float)_now.TotalSeconds;
        bool low = health <= Battlefield.LowHealth;

        SpriteBatch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: UiTransform);

        // The core: off once she's down, and flickering off now and then when she's low
        bool flickerOff = sara.IsDead || (low && MathF.Sin(time * 23f) * MathF.Sin(time * 7f) > 0.6f);
        if (flickerOff)
            SpriteBatch.Draw(_coreOff, topLeft, null, Color.White * alpha, 0, Vector2.Zero, GaugeScale, SpriteEffects.None, 0);
        else
        {
            int frame = (int)(_coreTime * 12f) % CoreFrames;
            var source = new Rectangle(frame * CoreSize, 0, CoreSize, CoreSize);
            var tint = Color.Lerp(Color.White, new Color(255, 150, 150), low ? 0.5f + 0.5f * _alarmPulse : 0f);
            SpriteBatch.Draw(_core, topLeft, source, tint * alpha, 0, Vector2.Zero, GaugeScale, SpriteEffects.None, 0);
        }

        // The cells, in a row out from the core, centred on it
        float cellWidth = _cell.Width * GaugeScale, cellHeight = _cell.Height * GaugeScale;
        float x = topLeft.X + CoreSize * GaugeScale + 10;
        float y = topLeft.Y + (CoreSize * GaugeScale - cellHeight) / 2f;
        var energy = health <= Battlefield.LowHealth ? EnergyLow
            : health <= Player.MaxHealth / 2 ? EnergyMid
            : EnergyHigh;
        energy = Color.Lerp(energy, new Color(110, 200, 255), _repairFlash);
        energy = Color.Lerp(energy, Color.White, _hurtFlash);
        var blank = Stack.BlankTexture;

        for (int i = 0; i < Player.MaxHealth; i++)
        {
            var position = new Vector2(x + i * (cellWidth + 6), y);
            bool charged = i < health;
            SpriteBatch.Draw(charged ? _cell : _cellOff, position, null, Color.White * alpha, 0, Vector2.Zero,
                GaugeScale, SpriteEffects.None, 0);
            if (!charged)
                continue;

            // The charge inside the cell (the last one blinks when she's low)
            float strength = low && i == health - 1 ? 0.45f + 0.55f * MathF.Abs(MathF.Sin(time * 6f)) : 1f;
            var inside = new Rectangle((int)(position.X + 3 * GaugeScale), (int)(position.Y + 6 * GaugeScale),
                (int)(8 * GaugeScale), (int)(12 * GaugeScale));
            SpriteBatch.Draw(blank, inside, energy * (0.9f * strength * alpha));
            SpriteBatch.Draw(blank, new Rectangle(inside.X, inside.Y, inside.Width, (int)GaugeScale),
                Color.White * (0.5f * strength * alpha));
        }
        SpriteBatch.End();
    }

    /// <summary>
    /// The red edges of the screen: a flash when Sara is hurt, and a pulse with each beat of the
    /// low-health alarm (stronger the lower she is)
    /// </summary>
    private void DrawDangerEdges()
    {
        var sara = _battlefield.Player;
        float danger = 0f;
        if (_battlefield.IsLowHealth)
        {
            float severity = 1f - (float)(sara.Health - 1) / Battlefield.LowHealth;   // 1 HP is worst
            danger = (0.25f + 0.2f * severity) + 0.35f * _alarmPulse;
        }
        danger = MathF.Max(danger, 0.6f * _hurtFlash);
        if (danger <= 0.01f)
            return;

        SpriteBatch.Begin(samplerState: SamplerState.LinearClamp);
        SpriteBatch.Draw(_dangerEdges, Game.GraphicsDevice.Viewport.Bounds, new Color(255, 20, 20) * MathF.Min(1f, danger));
        SpriteBatch.End();
    }
}
