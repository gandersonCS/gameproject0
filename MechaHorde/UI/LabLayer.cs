using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using CIS580.Input;
using CIS580.UI;
using MechaHorde.Audio;
using MechaHorde.Campaign;

namespace MechaHorde.UI;

/// <summary>
/// The lab, Sara's home base between missions. She walks left and right past the upgrade
/// stations (weapons, suits and mods) to the deploy console at the right end, where she can
/// launch the chosen mission or change it. Launching plays the suit-up: her helmet drops on and
/// locks with a heavy hammer hit, then the screen fades out to the mission.
/// </summary>
/// <remarks>
/// <para>
/// The room is pixel art 240 px tall (the Scifi Lab pack by ansimuz, plus a floor and console
/// made for MechaHorde), scaled to fill the screen's height, with a camera that follows Sara.
/// The back wall scrolls a little slower than the room and the pillars in front a little
/// faster, for depth.
/// </para>
/// <para>
/// The stations are placeholders (specimen tanks; the suits station shows Sara's suit standing
/// in one) until they get their own art, and for now just say what they'll be for.
/// </para>
/// </remarks>
public class LabLayer : Layer
{
    // The room, in lab pixels (the art is 240 px tall)
    private const float RoomHeight = 240, RoomWidth = 1280;
    private const float FloorTop = 208, FeetY = 212, TankBaseY = 220;
    private const float WallParallax = 0.85f, PillarParallax = 1.3f;
    private const float WalkSpeed = 120;
    private const float WalkUnitsPerFrame = WalkSpeed / 12.5f;   // the run cycle plays at 12.5 fps at full speed
    private const float MinX = 28, MaxX = RoomWidth - 64, StartX = 140;
    private const float ConsoleX = RoomWidth - 110, Reach = 34;

    private sealed record Station(string Name, float X, int Tank, string Description);

    /// <summary>The upgrade stations, each in a tank for now</summary>
    private static readonly Station[] Stations =
    {
        new("WEAPONS", 330, 2, "WEAPONS\n\nNew guns and attachments, bought with sparks.\nComing soon."),
        new("SUITS", 560, 3, "SUITS\n\nNew suits for Sara, each with its own strengths.\nComing soon."),
        new("MODS", 790, 1, "MODS\n\nPower-ups and abilities to take into battle.\nComing soon."),
    };
    /// <summary>Tanks just for decoration</summary>
    private static readonly (float X, int Kind)[] Decorations = { (200, 1), (1010, 2) };
    /// <summary>Where the pillars in front stand (in pillar-layer pixels)</summary>
    private static readonly float[] Pillars = { 120, 560, 1000, 1440 };

    // The suit-up, in seconds from launching
    private const double HelmetDrop = 0.45, Clang = 0.8, FadeOut = 2.6, SuitUpLength = 3.4;
    private const float DropHeight = 40;

    private readonly InputSource _player;
    private readonly Action<Mission> _onDeploy;
    private readonly Action _onBackToMenu;
    private Mission _mission;

    private Texture2D _wall, _floor, _support, _console, _glow, _sara, _saraSuited, _helmetPiece;
    private readonly Texture2D[] _tanks = new Texture2D[3];
    private GameAudio _audio;
    private readonly Random _random = new();

    private float _x = StartX;
    private bool _facingLeft, _running;
    private float _move, _distance;
    private double _stopTime = double.MaxValue, _time;
    private double? _suitUp;          // seconds since launching, or null before
    private bool _clanged, _deployed;
    private MissionSelectLayer _missionSelect;

    /// <param name="player">Who walks Sara around</param>
    /// <param name="mission">The mission chosen in mission select</param>
    /// <param name="onDeploy">Called with the mission once Sara has suited up for it</param>
    /// <param name="onBackToMenu">Called when the player confirms going back to the main menu</param>
    public LabLayer(InputSource player, Mission mission, Action<Mission> onDeploy, Action onBackToMenu)
    {
        _player = player;
        _mission = mission;
        _onDeploy = onDeploy;
        _onBackToMenu = onBackToMenu;
        Transition.OnDuration = TimeSpan.FromSeconds(0.8);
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
        _helmetPiece = content.Load<Texture2D>(SaraPoses.HelmetPiece);
        _audio = Game.Services.GetService<GameAudio>();
    }

    private bool AtConsole => Math.Abs(_x - ConsoleX) < Reach + 16;

    private Station NearStation()
    {
        foreach (var station in Stations)
            if (Math.Abs(_x - station.X) < Reach)
                return station;
        return null;
    }

    public override void HandleInput(GameTime gameTime)
    {
        if (_suitUp != null)
            return;     // suiting up: no more input

        _move = _player.Value(StandardControls.MoveRight, Input) - _player.Value(StandardControls.MoveLeft, Input);
        bool use = Ui.WasPressed(UiControl.Confirm) || _player.WasPressed(StandardControls.MoveUp, Input);

        if (AtConsole)
        {
            if (Ui.WasPressed(UiControl.Confirm))
            {
                Launch();
                return;
            }
            if (ChangePressed())
            {
                Theme.Sounds.Play(UiSound.Confirm);
                _missionSelect = Open(new MissionSelectLayer(ChangeMission, _mission, overLab: true));
                return;
            }
        }
        else if (use && NearStation() is Station station)
        {
            Theme.Sounds.Play(UiSound.Confirm);
            Open(new NoticeLayer(station.Description));
            return;
        }

        if (Ui.WasPressed(UiControl.Cancel))
        {
            Theme.Sounds.Play(UiSound.Cancel);
            var prompt = new PromptLayer("Return to the main menu?");
            prompt.Accepted += _ => _onBackToMenu();
            Open(prompt);
        }
    }

    /// <summary>
    /// E on the keyboard, or Y on a gamepad
    /// </summary>
    private bool ChangePressed()
    {
        if (Input.Current.Keyboard.IsKeyDown(Keys.E) && Input.Previous.Keyboard.IsKeyUp(Keys.E))
            return true;
        for (int i = 0; i < InputState.MaxGamePads; i++)
            if (Input.Current.GamePad(i).IsButtonDown(Buttons.Y) && Input.Previous.GamePad(i).IsButtonUp(Buttons.Y))
                return true;
        return false;
    }

    private void ChangeMission(Mission mission)
    {
        _mission = mission;
        _missionSelect?.Close();
        _missionSelect = null;
    }

    /// <summary>
    /// Starts the suit-up: a gunshot, the music fades, and the helmet drops on
    /// </summary>
    private void Launch()
    {
        _suitUp = 0;
        _running = false;
        _move = 0;
        _audio?.PlaySuitUpShot();
        _audio?.FadeOutMusic(Clang - 0.1);
    }

    public override void Update(GameTime gameTime)
    {
        double dt = gameTime.ElapsedGameTime.TotalSeconds;
        _time += dt;

        if (_suitUp is double suit)
        {
            _suitUp = suit + dt;
            if (!_clanged && _suitUp >= Clang)
            {
                _clanged = true;
                _audio?.PlayHelmetClang();
            }
            if (!_deployed && _suitUp >= SuitUpLength)
            {
                _deployed = true;
                _onDeploy(_mission);
            }
            return;
        }

        // Movement comes from HandleInput, which only runs while the lab has focus, so it's
        // used once and then cleared
        float move = Math.Abs(_move) > 0.2f ? Math.Sign(_move) * Math.Min(1f, Math.Abs(_move)) : 0f;
        _move = 0;
        if (move != 0)
        {
            float before = _x;
            _x = Math.Clamp(_x + move * WalkSpeed * (float)dt, MinX, MaxX);
            _facingLeft = move < 0;
            _distance += Math.Abs(_x - before);
            _running = _x != before;
            if (_running)
                _stopTime = 0;
        }
        else
        {
            if (_running)
                _stopTime = 0;
            _running = false;
        }
        if (!_running)
            _stopTime += dt;
    }

    public override void Draw(GameTime gameTime)
    {
        float alpha = Transition.Alpha;
        float scale = UiSize.Y / RoomHeight;
        float viewWidth = UiSize.X / scale;
        float camera = viewWidth >= RoomWidth
            ? -(viewWidth - RoomWidth) / 2
            : Math.Clamp(_x - viewWidth / 2, 0, RoomWidth - viewWidth);
        var tint = Color.White * alpha;

        // The hammer hit jolts the camera
        var shake = Vector2.Zero;
        double sinceClang = (_suitUp ?? 0) - Clang;
        if (_clanged && sinceClang < 0.45)
        {
            float amount = 4 * (float)(1 - sinceClang / 0.45);
            shake = new Vector2(NextShake() * amount, NextShake() * amount * 0.6f);
        }

        // The back wall
        float wallOffset = MathF.Round(camera * WallParallax);
        Begin(wallOffset, scale, shake);
        for (float x = MathF.Floor(wallOffset / _wall.Width) * _wall.Width; x < wallOffset + viewWidth; x += _wall.Width)
            SpriteBatch.Draw(_wall, new Vector2(x, 0), tint);
        SpriteBatch.End();

        // The room: floor, tanks and stations, the console, and Sara
        float roomOffset = MathF.Round(camera);
        Begin(roomOffset, scale, shake);
        for (float x = MathF.Floor(roomOffset / _floor.Width) * _floor.Width; x < roomOffset + viewWidth; x += _floor.Width)
            SpriteBatch.Draw(_floor, new Vector2(x, FloorTop), tint);
        foreach (var (x, kind) in Decorations)
            DrawTank(x, kind, tint);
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
        SpriteBatch.Draw(_console, new Vector2(MathF.Round(ConsoleX - _console.Width / 2f), FeetY + 4 - _console.Height), tint);
        DrawSara(tint);
        SpriteBatch.End();

        // Glows: the console's screen, and the stations when Sara's at one
        SpriteBatch.Begin(blendState: BlendState.Additive, samplerState: SamplerState.LinearClamp,
            transformMatrix: RoomTransform(roomOffset, scale, shake));
        float pulse = 0.08f * MathF.Sin((float)_time * 3);
        DrawGlow(new Vector2(ConsoleX, FeetY + 4 - _console.Height + 18), 90, (AtConsole ? 0.55f : 0.3f) + pulse, alpha);
        var near = NearStation();
        if (near != null && _suitUp == null)
            DrawGlow(new Vector2(near.X, 150), 110, 0.35f + pulse, alpha);
        SpriteBatch.End();

        // The pillars in front
        float pillarOffset = MathF.Round(camera * PillarParallax);
        Begin(pillarOffset, scale, shake);
        foreach (float x in Pillars)
            SpriteBatch.Draw(_support, new Vector2(x, 0), new Color(120, 130, 150) * alpha);
        SpriteBatch.End();

        if (_suitUp == null)
            DrawText(roomOffset, scale, alpha);
        else
            DrawSuitUpEffects(sinceClang);
    }

    private void DrawTank(float x, int kind, Color tint)
    {
        var tank = _tanks[kind - 1];
        SpriteBatch.Draw(tank, new Vector2(MathF.Round(x - tank.Width / 2f), TankBaseY - tank.Height), tint);
    }

    private void DrawGlow(Vector2 at, float size, float strength, float alpha)
    {
        SpriteBatch.Draw(_glow, at, null, new Color(90, 220, 255) * (strength * alpha), 0,
            new Vector2(_glow.Width / 2f, _glow.Height / 2f), size / _glow.Width, SpriteEffects.None, 0);
    }

    /// <summary>
    /// Sara walking, stopping or idle; while suiting up, her helmet drops onto her and then
    /// she's in the full suit
    /// </summary>
    private void DrawSara(Color tint)
    {
        var feet = new Vector2(MathF.Round(_x), FeetY);
        var effects = _facingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        var frame = SaraFrame();

        if (_clanged)
        {
            SpriteBatch.Draw(_saraSuited, feet, frame, tint, 0, SaraPoses.Origin, 1f, effects, 0);
            return;
        }
        SpriteBatch.Draw(_sara, feet, frame, tint, 0, SaraPoses.Origin, 1f, effects, 0);
        if (_suitUp is double suit && suit >= HelmetDrop)
        {
            // The helmet, speeding up as it falls (one helmet per idle frame on the piece sheet)
            float p = (float)Math.Clamp((suit - HelmetDrop) / (Clang - HelmetDrop), 0, 1);
            float height = DropHeight * (1 - p * p);
            var piece = new Rectangle(frame.X, 0, SaraPoses.Cell, SaraPoses.Cell);
            SpriteBatch.Draw(_helmetPiece, feet, piece, tint, 0, SaraPoses.Origin + new Vector2(0, height), 1f, effects, 0);
        }
    }

    private Rectangle SaraFrame()
    {
        if (_suitUp != null)
            return SaraPoses.Idle(_time);
        if (_running)
            return SaraPoses.Walk(_distance, WalkUnitsPerFrame);
        if (_stopTime < SaraPoses.RunStopFrames / SaraPoses.RunStopFps && _distance > 0)
            return SaraPoses.Stop(_stopTime);
        return SaraPoses.Idle(_time);
    }

    /// <summary>
    /// The white flash as the helmet locks, then the fade to black into the mission
    /// </summary>
    private void DrawSuitUpEffects(double sinceClang)
    {
        if (_clanged && sinceClang < 0.6)
        {
            float f = (float)(1 - sinceClang / 0.6);
            Stack.FillScreen(Color.White * (0.45f * f * f));
        }
        float black = (float)Math.Clamp(((_suitUp ?? 0) - FadeOut) / (SuitUpLength - 0.1 - FadeOut), 0, 1);
        if (black > 0)
            Stack.FillScreen(Color.Black * black);
    }

    private float NextShake() => (float)_random.NextDouble() * 2 - 1;

    private Matrix RoomTransform(float offset, float scale, Vector2 shake)
        => Matrix.CreateTranslation(-offset + shake.X, shake.Y, 0) * Matrix.CreateScale(scale, scale, 1) * UiTransform;

    /// <summary>
    /// Starts drawing crisp pixel art, scrolled by an offset (in lab pixels) and scaled to the screen
    /// </summary>
    private void Begin(float offset, float scale, Vector2 shake)
        => SpriteBatch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: RoomTransform(offset, scale, shake));

    /// <summary>
    /// The room's name and the chosen mission, the controls, and prompts over the stations and console
    /// </summary>
    private void DrawText(float roomOffset, float scale, float alpha)
    {
        var font = Theme.TextFont;
        SpriteBatch.Begin(transformMatrix: UiTransform);

        SpriteBatch.DrawString(Theme.TitleFont, "THE LAB", new Vector2(64, 40), Color.Gold * alpha, 0, Vector2.Zero,
            0.8f, SpriteEffects.None, 0);
        SpriteBatch.DrawString(font, $"MISSION {_mission.Numeral}:  {_mission.Name}", new Vector2(68, 120),
            Theme.TextColor * (0.85f * alpha), 0, Vector2.Zero, 0.6f, SpriteEffects.None, 0);
        string hint = $"MOVE   {_player.DescribeBindings(StandardControls.MoveLeft)} / {_player.DescribeBindings(StandardControls.MoveRight)}"
            + $"        MAIN MENU   {Ui.DescribeBindings(UiControl.Cancel)}";
        SpriteBatch.DrawString(font, hint, new Vector2(64, UiSize.Y - 64), Theme.TextColor * (0.7f * alpha), 0,
            new Vector2(0, font.LineSpacing / 2f), 0.6f, SpriteEffects.None, 0);

        float bob = MathF.Sin((float)_time * 2.5f) * 4;
        foreach (var station in Stations)
        {
            var above = ToUi(station.X, TankBaseY - _tanks[station.Tank - 1].Height - 10, roomOffset, scale);
            bool here = NearStation() == station;
            DrawCentered(station.Name, above + new Vector2(0, bob - 40), 0.7f, (here ? Theme.SelectedColor : Theme.TextColor) * alpha);
            if (here)
                DrawCentered("UP / SPACE  OPEN", above + new Vector2(0, bob), 0.5f, Theme.TextColor * alpha);
        }

        var console = ToUi(ConsoleX, FeetY - _console.Height - 8, roomOffset, scale);
        DrawCentered("DEPLOY", console + new Vector2(0, bob - 46), 0.75f, (AtConsole ? Theme.SelectedColor : Theme.TextColor) * alpha);
        if (AtConsole)
            DrawCentered("SPACE  LAUNCH      E  CHANGE MISSION", console + new Vector2(-140, bob), 0.5f, Theme.TextColor * alpha);
        SpriteBatch.End();
    }

    private static Vector2 ToUi(float x, float y, float roomOffset, float scale) => new((x - roomOffset) * scale, y * scale);

    private void DrawCentered(string text, Vector2 center, float scale, Color color)
    {
        var font = Theme.TextFont;
        var size = font.MeasureString(text) * scale;
        SpriteBatch.DrawString(font, text, center - size / 2, color, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
    }
}
