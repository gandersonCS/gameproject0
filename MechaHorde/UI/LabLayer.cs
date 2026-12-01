using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CIS580.Input;
using CIS580.UI;
using MechaHorde.Audio;
using MechaHorde.Campaign;
using MechaHorde.Views;

namespace MechaHorde.UI;

/// <summary>
/// Whether the lab is the campaign's home base or the multiplayer lobby
/// </summary>
public enum LabMode
{
    /// <summary>One player, with the upgrade stations (weapons, suits, mods)</summary>
    Campaign,
    /// <summary>Up to four players, who join by stepping out of the pods</summary>
    Multiplayer,
}

/// <summary>
/// The lab, Sara's home base: a short room the players walk (and jump) around, with the deploy
/// console at its right end. In the campaign it has the upgrade stations; in multiplayer it's
/// the lobby, with four pods that players join from. At the console, confirm opens (or, in the
/// campaign, launches) the mission, and launching plays the suit-up (<see cref="SuitUpLayer"/>).
/// </summary>
/// <remarks>
/// <para>
/// The room is pixel art 240 px tall (the Scifi Lab pack by ansimuz, plus a floor and console
/// made for MechaHorde), scaled to fill the screen's height, with a camera that follows the
/// players. The back wall scrolls a little slower than the room and the pillars in front a
/// little faster, for depth.
/// </para>
/// <para>
/// Controls: move left and right, jump with up, use stations and the console with confirm. In
/// the campaign, E (or a gamepad's Y) at the console changes mission. In multiplayer, anyone
/// not yet playing joins with confirm, and a player leaves (back into their pod) with cancel;
/// the mission needs at least two players.
/// </para>
/// </remarks>
public class LabLayer : Layer
{
    // The room, in lab pixels (the art is 240 px tall; at 16:9 about 427 px of it is in view)
    private const float RoomHeight = 240, RoomWidth = 560;
    private const float FloorTop = 208, FeetY = 212, TankBaseY = 220;
    private const float WallParallax = 0.85f, PillarParallax = 1.3f;
    private const float WalkSpeed = 110;
    private const float WalkUnitsPerFrame = WalkSpeed / 12.5f;   // the run cycle plays at 12.5 fps at full speed
    private const float JumpSpeed = 210, Gravity = 640;
    private const float MinX = 24, MaxX = RoomWidth - 40;
    private const float ConsoleX = RoomWidth - 80, Reach = 22;
    private const int MinPlayers = 2;

    private sealed record Station(string Name, float X, int Tank, string Description);

    /// <summary>The campaign's upgrade stations, each in a tank for now</summary>
    private static readonly Station[] Stations =
    {
        new("WEAPONS", 150, 2, "WEAPONS\n\nNew guns and attachments, bought with sparks.\nComing soon."),
        new("SUITS", 235, 3, "SUITS\n\nNew suits for Sara, each with its own strengths.\nComing soon."),
        new("MODS", 320, 1, "MODS\n\nPower-ups and abilities to take into battle.\nComing soon."),
    };
    /// <summary>The multiplayer pods players join from</summary>
    private static readonly float[] Pods = { 90, 165, 240, 315 };
    /// <summary>Where the pillars in front stand (in pillar-layer pixels)</summary>
    private static readonly float[] Pillars = { 20, 400, 680 };

    /// <summary>A player walking around the lab</summary>
    private sealed class Walker
    {
        public InputSource Input;
        public int Seat;                  // which pod (multiplayer), from 0
        public float X, Height, VelocityY, Move, Distance;
        public bool FacingLeft, Running;
        public double StopTime = double.MaxValue, AirTime, Joined;
        public bool OnGround => Height <= 0 && VelocityY >= 0;
    }

    private readonly LabMode _mode;
    private readonly IReadOnlyList<InputSource> _candidates;
    private readonly Action<Mission, IReadOnlyList<InputSource>> _onDeploy;
    private readonly Action _onBackToMenu;
    private readonly List<Walker> _walkers = new();
    private Mission _mission;
    private MissionSelectLayer _missionSelect;
    private bool _launching;

    private Texture2D _wall, _floor, _support, _console, _glow, _sara, _saraSuited;
    private readonly Texture2D[] _tanks = new Texture2D[3];
    private GameAudio _audio;
    private double _time;

    /// <param name="mode">Campaign or multiplayer</param>
    /// <param name="players">
    /// In the campaign, the one player; in multiplayer, everyone who may join (each device, or
    /// half of a shared keyboard)
    /// </param>
    /// <param name="mission">The mission chosen (campaign), or null (multiplayer chooses at the console)</param>
    /// <param name="onDeploy">Called with the mission and the players once the suit-up has finished</param>
    /// <param name="onBackToMenu">Called when the players go back to the main menu</param>
    public LabLayer(LabMode mode, IReadOnlyList<InputSource> players, Mission mission,
        Action<Mission, IReadOnlyList<InputSource>> onDeploy, Action onBackToMenu)
    {
        _mode = mode;
        _candidates = players;
        _mission = mission;
        _onDeploy = onDeploy;
        _onBackToMenu = onBackToMenu;
        Transition.OnDuration = TimeSpan.FromSeconds(0.8);

        if (mode == LabMode.Campaign)
            _walkers.Add(new Walker { Input = players[0], X = 70, Joined = -10 });
    }

    protected override void Load()
    {
        var content = Game.Content;
        _wall = content.Load<Texture2D>("Textures/Lab/lab_back");
        _floor = content.Load<Texture2D>("Textures/Lab/lab_floor");
        _support = content.Load<Texture2D>("Textures/Lab/lab_support");
        _console = content.Load<Texture2D>("Textures/Lab/lab_console");
        for (int i = 0; i < 3; i++)
            _tanks[i] = content.Load<Texture2D>($"Textures/Lab/lab_tank_{i + 1}");
        _glow = content.Load<Texture2D>("Textures/Title/glow");
        _sara = content.Load<Texture2D>(SaraPoses.Sheet);
        _saraSuited = content.Load<Texture2D>(SaraPoses.HelmetSheet);
        _audio = Game.Services.GetService<GameAudio>();
    }

    private bool AtConsole(Walker w) => Math.Abs(w.X - ConsoleX) < Reach + 10;

    private Station StationNear(Walker w)
    {
        if (_mode != LabMode.Campaign)
            return null;
        foreach (var station in Stations)
            if (Math.Abs(w.X - station.X) < Reach)
                return station;
        return null;
    }

    // ------------------------------------------------------------------ input

    public override void HandleInput(GameTime gameTime)
    {
        if (_launching)
            return;

        bool someoneLeft = false;
        foreach (var walker in _walkers.ToList())
        {
            var input = walker.Input;
            walker.Move = input.Value(StandardControls.MoveRight, Input) - input.Value(StandardControls.MoveLeft, Input);
            if (input.WasPressed(StandardControls.MoveUp, Input) && walker.OnGround)
                walker.VelocityY = -JumpSpeed;

            bool confirm = input.WasPressed(StandardControls.UiConfirm, Input);
            if (confirm && AtConsole(walker))
            {
                UseConsole();
                return;
            }
            if (confirm && StationNear(walker) is Station station)
            {
                Theme.Sounds.Play(UiSound.Confirm);
                Open(new NoticeLayer(station.Description));
                return;
            }
            if (_mode == LabMode.Campaign && AtConsole(walker) && ChangePressed())
            {
                Theme.Sounds.Play(UiSound.Confirm);
                OpenMissionSelect();
                return;
            }
            if (_mode == LabMode.Multiplayer && input.WasPressed(StandardControls.UiCancel, Input))
            {
                // Back into the pod
                _walkers.Remove(walker);
                _audio?.PlayPlayerLeft();
                someoneLeft = true;
            }
        }

        // Multiplayer: anyone not playing yet joins with confirm, stepping out of the first free pod
        if (_mode == LabMode.Multiplayer)
        {
            foreach (var candidate in _candidates)
            {
                if (_walkers.Count >= Pods.Length || _walkers.Any(w => w.Input == candidate))
                    continue;
                if (candidate.WasPressed(StandardControls.UiConfirm, Input))
                    Join(candidate);
            }
        }

        if (!someoneLeft && Ui.WasPressed(UiControl.Cancel))
        {
            Theme.Sounds.Play(UiSound.Cancel);
            if (_mode == LabMode.Multiplayer && _walkers.Count == 0)
            {
                _onBackToMenu();
                return;
            }
            var prompt = new PromptLayer("Return to the main menu?");
            prompt.Accepted += _ => _onBackToMenu();
            Open(prompt);
        }
    }

    private void Join(InputSource input)
    {
        int seat = Enumerable.Range(0, Pods.Length).First(s => _walkers.All(w => w.Seat != s));
        _walkers.Add(new Walker { Input = input, Seat = seat, X = Pods[seat], Joined = _time });
        _walkers.Sort((a, b) => a.Seat.CompareTo(b.Seat));
        _audio?.PlayPlayerJoined();
    }

    /// <summary>
    /// E on the keyboard, or Y on a gamepad
    /// </summary>
    private bool ChangePressed()
    {
        if (Input.Current.Keyboard.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.E)
            && Input.Previous.Keyboard.IsKeyUp(Microsoft.Xna.Framework.Input.Keys.E))
            return true;
        for (int i = 0; i < InputState.MaxGamePads; i++)
        {
            if (Input.Current.GamePad(i).IsButtonDown(Microsoft.Xna.Framework.Input.Buttons.Y)
                && Input.Previous.GamePad(i).IsButtonUp(Microsoft.Xna.Framework.Input.Buttons.Y))
                return true;
        }
        return false;
    }

    /// <summary>
    /// The deploy console: in the campaign it launches the chosen mission; in multiplayer it opens
    /// mission select (once enough players have joined)
    /// </summary>
    private void UseConsole()
    {
        if (_mode == LabMode.Campaign)
        {
            Launch();
            return;
        }
        if (_walkers.Count < MinPlayers)
        {
            Theme.Sounds.Play(UiSound.Cancel);
            Open(new NoticeLayer($"At least {MinPlayers} players are needed.\n\nPress join on another device or keyboard half."));
            return;
        }
        Theme.Sounds.Play(UiSound.Confirm);
        OpenMissionSelect();
    }

    private void OpenMissionSelect()
        => _missionSelect = Open(new MissionSelectLayer(OnMissionChosen, _mission, overLab: true));

    private void OnMissionChosen(Mission mission)
    {
        _mission = mission;
        _missionSelect?.Close();
        _missionSelect = null;
        // In the campaign this just changes the mission; in multiplayer picking it launches
        if (_mode == LabMode.Multiplayer)
            Launch();
    }

    /// <summary>
    /// Plays the suit-up over the lab, then deploys
    /// </summary>
    private void Launch()
    {
        _launching = true;
        foreach (var walker in _walkers)
            walker.Move = 0;
        var players = _walkers.Select(w => w.Input).ToArray();
        var mission = _mission;
        Open(new SuitUpLayer(() => _onDeploy(mission, players)));
    }

    // ------------------------------------------------------------------ update

    public override void Update(GameTime gameTime)
    {
        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _time += dt;

        foreach (var walker in _walkers)
        {
            // Movement comes from HandleInput, which only runs while the lab has focus, so it's
            // used once and then cleared
            float move = Math.Abs(walker.Move) > 0.2f ? Math.Sign(walker.Move) * Math.Min(1f, Math.Abs(walker.Move)) : 0f;
            walker.Move = 0;
            if (move != 0)
            {
                float before = walker.X;
                walker.X = Math.Clamp(walker.X + move * WalkSpeed * dt, MinX, MaxX);
                walker.FacingLeft = move < 0;
                walker.Distance += Math.Abs(walker.X - before);
                walker.Running = walker.X != before;
                if (walker.Running)
                    walker.StopTime = 0;
            }
            else
            {
                if (walker.Running)
                    walker.StopTime = 0;
                walker.Running = false;
            }
            if (!walker.Running)
                walker.StopTime += dt;

            // Jumping and falling (Height is how far above the floor she is)
            if (walker.VelocityY != 0 || walker.Height > 0)
            {
                walker.VelocityY += Gravity * dt;
                walker.Height -= walker.VelocityY * dt;
                walker.AirTime += dt;
                if (walker.Height <= 0)
                {
                    walker.Height = 0;
                    walker.VelocityY = 0;
                    walker.AirTime = 0;
                }
            }
        }
    }

    // ------------------------------------------------------------------ drawing

    public override void Draw(GameTime gameTime)
    {
        float alpha = Transition.Alpha;
        float scale = UiSize.Y / RoomHeight;
        float viewWidth = UiSize.X / scale;
        float focus = _walkers.Count > 0 ? _walkers.Average(w => w.X) : RoomWidth / 2;
        float camera = viewWidth >= RoomWidth
            ? -(viewWidth - RoomWidth) / 2
            : Math.Clamp(focus - viewWidth / 2, 0, RoomWidth - viewWidth);
        var tint = Color.White * alpha;

        // The back wall
        float wallOffset = MathF.Round(camera * WallParallax);
        Begin(wallOffset, scale);
        for (float x = MathF.Floor(wallOffset / _wall.Width) * _wall.Width; x < wallOffset + viewWidth; x += _wall.Width)
            SpriteBatch.Draw(_wall, new Vector2(x, 0), tint);
        SpriteBatch.End();

        // Glows behind the room: lit pods, the console's screen, a station Sara's at
        float roomOffset = MathF.Round(camera);
        SpriteBatch.Begin(blendState: BlendState.Additive, samplerState: SamplerState.LinearClamp,
            transformMatrix: RoomTransform(roomOffset, scale));
        float pulse = 0.08f * MathF.Sin((float)_time * 3);
        DrawGlow(new Vector2(ConsoleX, FeetY + 4 - _console.Height + 18), 90, new Color(90, 220, 255),
            (_walkers.Any(AtConsole) ? 0.55f : 0.3f) + pulse, alpha);
        if (_mode == LabMode.Multiplayer)
        {
            foreach (var walker in _walkers)
            {
                float flash = (float)Math.Clamp(1 - (_time - walker.Joined) / 0.6, 0, 1);
                DrawGlow(new Vector2(Pods[walker.Seat], 150), 120 + flash * 80, PlayerColors.ForSeat(walker.Seat),
                    0.5f + flash * 0.8f + pulse, alpha);
            }
        }
        foreach (var walker in _walkers)
            if (StationNear(walker) is Station near)
                DrawGlow(new Vector2(near.X, 150), 110, new Color(90, 220, 255), 0.35f + pulse, alpha);
        SpriteBatch.End();

        // The room: floor, tanks (stations or pods), the console, and the players
        Begin(roomOffset, scale);
        for (float x = MathF.Floor(roomOffset / _floor.Width) * _floor.Width; x < roomOffset + viewWidth; x += _floor.Width)
            SpriteBatch.Draw(_floor, new Vector2(x, FloorTop), tint);
        if (_mode == LabMode.Campaign)
        {
            foreach (var station in Stations)
            {
                DrawTank(station.X, station.Tank, tint);
                if (station.Name == "SUITS")
                {
                    // Sara's suit, standing still in the tank
                    SpriteBatch.Draw(_saraSuited, new Vector2(station.X, 178), SaraPoses.Frame(0, SaraPoses.RowIdle),
                        new Color(150, 235, 255) * (0.9f * alpha), 0, SaraPoses.Origin, 1f, SpriteEffects.None, 0);
                }
            }
        }
        else
        {
            for (int i = 0; i < Pods.Length; i++)
            {
                bool lit = _walkers.Any(w => w.Seat == i);
                DrawTank(Pods[i], 3, lit ? Color.Lerp(Color.White, PlayerColors.ForSeat(i), 0.35f) * alpha : tint * 0.8f);
            }
        }
        SpriteBatch.Draw(_console, new Vector2(MathF.Round(ConsoleX - _console.Width / 2f), FeetY + 4 - _console.Height), tint);
        foreach (var walker in _walkers)
            DrawWalker(walker, alpha);
        SpriteBatch.End();

        // The pillars in front
        float pillarOffset = MathF.Round(camera * PillarParallax);
        Begin(pillarOffset, scale);
        foreach (float x in Pillars)
            SpriteBatch.Draw(_support, new Vector2(x, 0), new Color(120, 130, 150) * alpha);
        SpriteBatch.End();

        if (!_launching)
            DrawText(roomOffset, scale, alpha);
    }

    private void DrawTank(float x, int kind, Color tint)
    {
        var tank = _tanks[kind - 1];
        SpriteBatch.Draw(tank, new Vector2(MathF.Round(x - tank.Width / 2f), TankBaseY - tank.Height), tint);
    }

    private void DrawGlow(Vector2 at, float size, Color color, float strength, float alpha)
    {
        SpriteBatch.Draw(_glow, at, null, color * (strength * alpha), 0,
            new Vector2(_glow.Width / 2f, _glow.Height / 2f), size / _glow.Width, SpriteEffects.None, 0);
    }

    private void DrawWalker(Walker walker, float alpha)
    {
        // A player who just joined steps out of their pod, fading in
        float appear = (float)Math.Clamp((_time - walker.Joined) / 0.5, 0, 1);
        var feet = new Vector2(MathF.Round(walker.X), MathF.Round(FeetY - walker.Height));
        SpriteBatch.Draw(_sara, feet, Frame(walker), Color.White * (alpha * appear), 0, SaraPoses.Origin, 1f,
            walker.FacingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
    }

    /// <summary>
    /// Running, stopping or idle on the ground; rising, then looping in the air
    /// </summary>
    private Rectangle Frame(Walker w)
    {
        if (!w.OnGround)
        {
            return w.AirTime < 4 / 12.5
                ? SaraPoses.Frame((int)(w.AirTime * 12.5), SaraPoses.RowJumpBegin)
                : SaraPoses.Frame((int)(w.AirTime * 12.5) % 4, SaraPoses.RowJumpLoop);
        }
        if (w.Running)
            return SaraPoses.Walk(w.Distance, WalkUnitsPerFrame);
        if (w.StopTime < SaraPoses.RunStopFrames / SaraPoses.RunStopFps && w.Distance > 0)
            return SaraPoses.Stop(w.StopTime);
        return SaraPoses.Idle(_time + w.Seat * 0.3);
    }

    private Matrix RoomTransform(float offset, float scale)
        => Matrix.CreateTranslation(-offset, 0, 0) * Matrix.CreateScale(scale, scale, 1) * UiTransform;

    /// <summary>
    /// Starts drawing crisp pixel art, scrolled by an offset (in lab pixels) and scaled to the screen
    /// </summary>
    private void Begin(float offset, float scale)
        => SpriteBatch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: RoomTransform(offset, scale));

    /// <summary>
    /// The room's name, the controls, and prompts over the stations, pods, players and console
    /// </summary>
    private void DrawText(float roomOffset, float scale, float alpha)
    {
        var font = Theme.TextFont;
        SpriteBatch.Begin(transformMatrix: UiTransform);

        string title = _mode == LabMode.Campaign ? "THE LAB" : "MULTIPLAYER";
        SpriteBatch.DrawString(Theme.TitleFont, title, new Vector2(64, 40), Color.Gold * alpha, 0, Vector2.Zero,
            0.8f, SpriteEffects.None, 0);
        string subtitle = _mode == LabMode.Campaign
            ? $"MISSION {_mission.Numeral}:  {_mission.Name}"
            : $"{_walkers.Count} / {Pods.Length} PLAYERS  ({MinPlayers} NEEDED)";
        SpriteBatch.DrawString(font, subtitle, new Vector2(68, 120), Theme.TextColor * (0.85f * alpha), 0, Vector2.Zero,
            0.6f, SpriteEffects.None, 0);

        string hint = _mode == LabMode.Campaign
            ? $"MOVE  {Describe(StandardControls.MoveLeft)} / {Describe(StandardControls.MoveRight)}      JUMP  {Describe(StandardControls.MoveUp)}"
              + $"      USE  {Describe(StandardControls.UiConfirm)}      MAIN MENU  {Ui.DescribeBindings(UiControl.Cancel)}"
            : $"JOIN  {JoinKeys()}      LEAVE  CANCEL      JUMP  UP      MAIN MENU  {Ui.DescribeBindings(UiControl.Cancel)}";
        SpriteBatch.DrawString(font, hint, new Vector2(64, UiSize.Y - 64), Theme.TextColor * (0.7f * alpha), 0,
            new Vector2(0, font.LineSpacing / 2f), 0.5f, SpriteEffects.None, 0);

        float bob = MathF.Sin((float)_time * 2.5f) * 4;
        if (_mode == LabMode.Campaign)
        {
            foreach (var station in Stations)
            {
                var above = ToUi(station.X, TankBaseY - _tanks[station.Tank - 1].Height - 10, roomOffset, scale);
                bool here = _walkers.Any(w => StationNear(w) == station);
                DrawCentered(station.Name, above + new Vector2(0, bob - 40), 0.7f,
                    (here ? Theme.SelectedColor : Theme.TextColor) * alpha);
                if (here)
                    DrawCentered($"{Describe(StandardControls.UiConfirm)}  OPEN", above + new Vector2(0, bob), 0.5f,
                        Theme.TextColor * alpha);
            }
        }
        else
        {
            for (int i = 0; i < Pods.Length; i++)
            {
                var above = ToUi(Pods[i], TankBaseY - _tanks[2].Height - 10, roomOffset, scale);
                bool taken = _walkers.Any(w => w.Seat == i);
                DrawCentered(taken ? $"P{i + 1}" : "OPEN", above + new Vector2(0, bob - 40), 0.7f,
                    (taken ? PlayerColors.ForSeat(i) : Theme.DisabledColor) * alpha);
            }
            // Who's who, over each player's head
            foreach (var walker in _walkers)
            {
                var head = ToUi(walker.X, FeetY - walker.Height - 44, roomOffset, scale);
                DrawCentered($"P{walker.Seat + 1}", head, 0.5f, PlayerColors.ForSeat(walker.Seat) * alpha);
            }
        }

        var console = ToUi(ConsoleX, FeetY - _console.Height - 8, roomOffset, scale);
        bool atConsole = _walkers.Any(AtConsole);
        DrawCentered("DEPLOY", console + new Vector2(0, bob - 46), 0.75f, (atConsole ? Theme.SelectedColor : Theme.TextColor) * alpha);
        if (atConsole)
        {
            string use = _mode == LabMode.Campaign ? "CONFIRM  LAUNCH      E  CHANGE MISSION" : "CONFIRM  MISSION SELECT";
            DrawCentered(use, console + new Vector2(-120, bob), 0.5f, Theme.TextColor * alpha);
        }
        SpriteBatch.End();
    }

    /// <summary>
    /// How the campaign player does something (e.g. "A / Left")
    /// </summary>
    private string Describe(string control) => _walkers.Count > 0 ? _walkers[0].Input.DescribeBindings(control) : "";

    /// <summary>
    /// The join buttons of everyone who hasn't joined yet (e.g. "Space, Enter, A")
    /// </summary>
    private string JoinKeys() => string.Join(", ", _candidates
        .Where(c => _walkers.All(w => w.Input != c))
        .Select(c => c.DescribeBindings(StandardControls.UiConfirm))
        .Distinct());

    private static Vector2 ToUi(float x, float y, float roomOffset, float scale) => new((x - roomOffset) * scale, y * scale);

    private void DrawCentered(string text, Vector2 center, float scale, Color color)
    {
        var font = Theme.TextFont;
        var size = font.MeasureString(text) * scale;
        SpriteBatch.DrawString(font, text, center - size / 2, color, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
    }
}
