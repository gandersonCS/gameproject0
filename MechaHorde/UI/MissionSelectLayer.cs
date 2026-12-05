using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using CIS580.Input;
using CIS580.UI;
using MechaHorde.Campaign;

namespace MechaHorde.UI;

/// <summary>
/// Mission select, laid out like Fall of Cybertron's chapter select: a briefing panel for the
/// chosen mission (its number, name, objective and location) over a strip of mission numerals
/// (I to VIII) to pick from. Left and right (or clicking a numeral) change mission; confirm picks
/// it (if it's unlocked); cancel backs out.
/// </summary>
/// <remarks>
/// The panels are the wide metal-framed screen (Textures/UI/panel_wide.png), stretched with
/// 9-slicing so its frame stays the same thickness at any size.
/// </remarks>
public class MissionSelectLayer : Layer
{
    private static readonly Color Cyan = new(110, 225, 255), Gold = new(255, 190, 70);

    private const float PanelWidth = 1240, PanelHeight = 470, PanelTop = 170;
    private const float StripTop = 700, StripHeight = 100, NumeralSpacing = 120;

    private readonly Action<Mission> _onChosen;
    private int _index;
    private float _time;
    private Texture2D _panel;

    /// <summary>The panel art's frame, in its pixels, and how big it's drawn, in UI units</summary>
    private const int PanelEdge = 24, PanelEdgeDrawn = 30;

    /// <param name="onChosen">Called with the mission the player picks</param>
    /// <param name="current">The mission to start on (e.g. the one already chosen), or null for the first</param>
    /// <param name="overLab">True when opened in the lab (so it dims the lab behind it)</param>
    public MissionSelectLayer(Action<Mission> onChosen, Mission current = null, bool overLab = false)
    {
        _onChosen = onChosen;
        IsPopup = overLab;
        _index = current != null ? Math.Max(0, current.Number - 1) : 0;
        Transition.OnDuration = TimeSpan.FromSeconds(0.3);
        Transition.OffDuration = TimeSpan.FromSeconds(0.25);
    }

    private Mission Selected => Missions.All[_index];

    protected override void Load()
    {
        _panel = Game.Content.Load<Texture2D>("Textures/UI/panel_wide");
    }

    public override void Update(GameTime gameTime) => _time += (float)gameTime.ElapsedGameTime.TotalSeconds;

    public override void HandleInput(GameTime gameTime)
    {
        if (Ui.WasPressed(UiControl.Left))
            Move(-1);
        else if (Ui.WasPressed(UiControl.Right))
            Move(1);
        else if (Ui.WasPressed(UiControl.Confirm))
            Choose();
        else if (Ui.WasPressed(UiControl.Cancel))
        {
            Theme.Sounds.Play(UiSound.Cancel);
            Close();
        }

        // The mouse: click a numeral to look at it, or the briefing to pick it
        var mouse = Input.Current.Mouse;
        if (mouse.LeftButton == ButtonState.Pressed && Input.Previous.Mouse.LeftButton == ButtonState.Released)
        {
            var point = Stack.ScreenToUi(mouse.Position);
            for (int i = 0; i < Missions.All.Count; i++)
            {
                if (NumeralBounds(i).Contains(point))
                {
                    if (i != _index)
                        Move(i - _index);
                    return;
                }
            }
            if (PanelBounds().Contains(point))
                Choose();
        }
    }

    private void Move(int by)
    {
        int next = Math.Clamp(_index + by, 0, Missions.All.Count - 1);
        if (next == _index)
            return;
        _index = next;
        _time = 0;
        Theme.Sounds.Play(UiSound.Move);
    }

    private void Choose()
    {
        if (!Selected.IsUnlocked)
        {
            Theme.Sounds.Play(UiSound.Cancel);
            return;
        }
        Theme.Sounds.Play(UiSound.Confirm);
        _onChosen(Selected);
    }

    private Rectangle PanelBounds()
        => new((int)((UiSize.X - PanelWidth) / 2), (int)PanelTop, (int)PanelWidth, (int)PanelHeight);

    private Rectangle NumeralBounds(int i)
    {
        float firstX = UiSize.X / 2 - NumeralSpacing * (Missions.All.Count - 1) / 2f;
        return new Rectangle((int)(firstX + i * NumeralSpacing - NumeralSpacing / 2), (int)StripTop,
            (int)NumeralSpacing, (int)StripHeight);
    }

    public override void Draw(GameTime gameTime)
    {
        float alpha = Transition.Alpha;
        if (IsPopup)
            Stack.FillScreen(Color.Black * (0.55f * alpha));

        var mission = Selected;
        var font = Theme.TextFont;
        var blank = Stack.BlankTexture;
        // The briefing slides in a little each time the mission changes
        float change = Math.Clamp(_time / 0.25f, 0, 1);
        float slide = (1 - change) * 30 + Transition.Offset * 80;
        float content = alpha * change;

        SpriteBatch.Begin(transformMatrix: UiTransform);

        // The briefing panel
        var panel = PanelBounds();
        panel.X += (int)slide;
        DrawPanel(panel, alpha);

        int x = panel.X + 48;
        DrawText($"MISSION {mission.Numeral}", new Vector2(x, panel.Y + 36), 0.6f, Gold * content);
        DrawText(mission.IsUnlocked ? mission.Name : "LOCKED", new Vector2(x, panel.Y + 66), 1.15f,
            (mission.IsUnlocked ? Color.White : Theme.DisabledColor) * content);
        SpriteBatch.Draw(blank, new Rectangle(x, panel.Y + 140, panel.Width - 96, 2), Cyan * (0.6f * content));

        // The objective, and where it happens
        int textWidth = (int)(panel.Width * 0.58f);
        DrawText("OBJECTIVE", new Vector2(x, panel.Y + 168), 0.55f, Gold * content);
        float y = panel.Y + 206;
        foreach (string line in Wrap(mission.Objective, textWidth, 0.62f))
        {
            DrawText(line, new Vector2(x, y), 0.62f, Color.White * content);
            y += font.LineSpacing * 0.62f + 6;
        }

        // The goal that completes the mission
        y += 18;
        DrawText("GOAL", new Vector2(x, y), 0.55f, Gold * content);
        y += font.LineSpacing * 0.55f + 4;
        DrawText(mission.IsUnlocked ? mission.Goal.ToUpperInvariant() : "CLASSIFIED", new Vector2(x, y), 0.7f, Cyan * content);

        var location = new Rectangle(panel.X + textWidth + 96, panel.Y + 168, panel.Right - (panel.X + textWidth + 96) - 48, 230);
        SpriteBatch.Draw(blank, location, Color.Black * (0.5f * content));
        DrawOutline(location, Cyan * (0.5f * content), 2);
        DrawText("LOCATION", new Vector2(location.X + 20, location.Y + 18), 0.55f, Gold * content);
        DrawText(mission.Location, new Vector2(location.X + 20, location.Y + 52), 0.75f, Cyan * content);

        // The strip of mission numerals
        var strip = new Rectangle((int)(UiSize.X / 2 - NumeralSpacing * Missions.All.Count / 2f - 40), (int)StripTop,
            (int)(NumeralSpacing * Missions.All.Count + 80), (int)StripHeight);
        DrawPanel(strip, alpha);
        for (int i = 0; i < Missions.All.Count; i++)
        {
            var m = Missions.All[i];
            bool selected = i == _index;
            var bounds = NumeralBounds(i);
            float scale = selected ? 1.1f : 0.75f;
            var color = selected ? Cyan : m.IsUnlocked ? Color.White : Theme.DisabledColor;
            var size = font.MeasureString(m.Numeral) * scale;
            SpriteBatch.DrawString(font, m.Numeral, bounds.Center.ToVector2() - size / 2, color * alpha, 0, Vector2.Zero,
                scale, SpriteEffects.None, 0);
            if (selected)
                SpriteBatch.Draw(blank, new Rectangle(bounds.Center.X - 30, bounds.Bottom - 14, 60, 4), Cyan * alpha);
        }

        // The controls
        string hint = mission.IsUnlocked ? "SPACE  SELECT        ESC  BACK        LEFT / RIGHT  CHANGE" : "LOCKED        ESC  BACK        LEFT / RIGHT  CHANGE";
        var hintSize = font.MeasureString(hint) * 0.5f;
        DrawText(hint, new Vector2(UiSize.X / 2 - hintSize.X / 2, StripTop + StripHeight + 40), 0.5f,
            Color.White * (0.8f * alpha));

        SpriteBatch.End();
    }

    /// <summary>
    /// The metal-framed screen panel, 9-sliced to fit: the corners keep their size, the edges
    /// stretch along their length, and the middle fills the rest
    /// </summary>
    private void DrawPanel(Rectangle panel, float alpha)
    {
        int w = _panel.Width, h = _panel.Height, c = PanelEdge, d = PanelEdgeDrawn;
        int[] sx = { 0, c, w - c, w }, sy = { 0, c, h - c, h };
        int[] dx = { panel.Left, panel.Left + d, panel.Right - d, panel.Right };
        int[] dy = { panel.Top, panel.Top + d, panel.Bottom - d, panel.Bottom };
        for (int row = 0; row < 3; row++)
        {
            for (int col = 0; col < 3; col++)
            {
                var source = new Rectangle(sx[col], sy[row], sx[col + 1] - sx[col], sy[row + 1] - sy[row]);
                var dest = new Rectangle(dx[col], dy[row], dx[col + 1] - dx[col], dy[row + 1] - dy[row]);
                SpriteBatch.Draw(_panel, dest, source, Color.White * (0.95f * alpha));
            }
        }
    }

    private void DrawOutline(Rectangle r, Color color, int thick)
    {
        var blank = Stack.BlankTexture;
        SpriteBatch.Draw(blank, new Rectangle(r.X, r.Y, r.Width, thick), color);
        SpriteBatch.Draw(blank, new Rectangle(r.X, r.Bottom - thick, r.Width, thick), color);
        SpriteBatch.Draw(blank, new Rectangle(r.X, r.Y, thick, r.Height), color);
        SpriteBatch.Draw(blank, new Rectangle(r.Right - thick, r.Y, thick, r.Height), color);
    }

    private void DrawText(string text, Vector2 position, float scale, Color color)
        => SpriteBatch.DrawString(Theme.TextFont, text, position, color, 0, Vector2.Zero, scale, SpriteEffects.None, 0);

    /// <summary>
    /// Splits text into lines that fit a width at a scale
    /// </summary>
    private IEnumerable<string> Wrap(string text, float width, float scale)
    {
        var font = Theme.TextFont;
        var line = new StringBuilder();
        foreach (string word in text.Split(' '))
        {
            string attempt = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && font.MeasureString(attempt).X * scale > width)
            {
                yield return line.ToString();
                line.Clear().Append(word);
            }
            else
            {
                line.Clear().Append(attempt);
            }
        }
        if (line.Length > 0)
            yield return line.ToString();
    }
}
