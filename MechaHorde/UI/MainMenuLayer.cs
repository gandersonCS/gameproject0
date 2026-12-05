using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using CIS580.Input;
using CIS580.UI;
using CIS580.UI.Widgets;

namespace MechaHorde.UI;

/// <summary>
/// The title screen and main menu, laid out like Transformers: Fall of Cybertron's: the logo on
/// the right over the planet, "PRESS SPACE" beneath it, then (once pressed) the menu as a
/// right-aligned column of words, the selected one in cyan between brackets, with a line
/// describing it below.
/// </summary>
/// <remarks>
/// It only presents choices: what happens when one is made is up to the state that showed it.
/// Mouse, keyboard and gamepad all work; the title screen accepts Space, Enter, a gamepad's A
/// or Start, or a click.
/// </remarks>
public class MainMenuLayer : MenuLayer
{
    private static readonly Color ItemColor = new(255, 168, 60), SelectedColor = new(110, 225, 255);

    // Layout, as fractions of the screen (the menu column's right edge, the logo's centre, ...)
    private const float RightEdge = 0.845f, LogoX = 0.62f, LogoY = 0.15f, LogoScale = 0.62f;
    private const float FirstItemY = 0.33f, ItemSpacing = 68, ItemScale = 1.05f;
    private const float DescriptionY = 0.80f, PromptY = 0.56f;

    /// <summary>Seconds from the menu opening: the logo fades in, then the prompt</summary>
    private const float LogoIn = 0.4f, LogoFullyIn = 2.6f, PromptIn = 2.2f;
    /// <summary>How long the menu takes to come in after the press</summary>
    private const float ItemsFadeIn = 0.45f;

    private readonly string[] _descriptions;
    private readonly Action _onExit;
    private Texture2D _logo;
    private float _time;
    private float? _pressedAt;

    /// <param name="showTitle">Whether to start at "PRESS SPACE" (false when coming back to the menu)</param>
    /// <param name="onCampaign">Called when a player chooses the campaign, with who chose it</param>
    /// <param name="onMultiplayer">Called when a player chooses multiplayer</param>
    /// <param name="onExtras">Called when a player chooses extras</param>
    /// <param name="onExit">Called when the player confirms they want to exit</param>
    public MainMenuLayer(bool showTitle, Action<InputSource> onCampaign, Action<InputSource> onMultiplayer,
        Action<InputSource> onExtras, Action onExit)
        : base("MECHAHORDE")
    {
        _onExit = onExit;
        if (!showTitle)
        {
            _time = LogoFullyIn;
            _pressedAt = 0;
        }

        Menu.Add(new ButtonItem("CAMPAIGN", onCampaign))
            .Add(new ButtonItem("MULTIPLAYER", onMultiplayer))
            .Add(new ButtonItem("OPTIONS", _ => Open(new OptionsLayer())))
            .Add(new ButtonItem("EXTRAS", onExtras))
            .Add(new ButtonItem("EXIT GAME", OnCancel));
        _descriptions = new[]
        {
            "Fight through the missions to take back Sara's world.",
            "Suit up with friends in the lab, then drop in together.",
            "Controls, audio and display.",
            "Credits and more.",
            "Leave the fight.",
        };
    }

    protected override void Load()
    {
        base.Load();
        _logo = Game.Content.Load<Texture2D>("Textures/Title/logo");
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        _time += (float)gameTime.ElapsedGameTime.TotalSeconds;
    }

    private bool OnTitle => _pressedAt == null;

    public override void HandleInput(GameTime gameTime)
    {
        if (OnTitle)
        {
            var mouse = Input.Current.Mouse;
            bool clicked = mouse.LeftButton == ButtonState.Pressed && Input.Previous.Mouse.LeftButton == ButtonState.Released;
            bool pressed = Ui.WasPressed(UiControl.Confirm) || clicked || StartPressed();
            if (pressed && _time < PromptIn)
            {
                _time = PromptIn;      // the first press just skips the fade-in
            }
            else if (pressed)
            {
                _pressedAt = _time;
                Theme.Sounds.Play(UiSound.Confirm);
            }
            return;
        }
        // Let the menu come in before it takes input
        if (_time - _pressedAt < ItemsFadeIn * 0.6f)
            return;

        HandleMouse();
        base.HandleInput(gameTime);
    }

    /// <summary>
    /// Start on any gamepad the menu listens to
    /// </summary>
    private bool StartPressed()
    {
        for (int i = 0; i < InputState.MaxGamePads; i++)
        {
            if (Input.Current.GamePad(i).IsButtonDown(Buttons.Start) && Input.Previous.GamePad(i).IsButtonUp(Buttons.Start))
                return true;
        }
        return false;
    }

    private void HandleMouse()
    {
        var mouse = Input.Current.Mouse;
        var previous = Input.Previous.Mouse;
        var point = Stack.ScreenToUi(mouse.Position);
        int hovered = -1;
        for (int i = 0; i < Menu.Items.Count; i++)
            if (ItemBounds(i).Contains(point))
                hovered = i;
        if (hovered < 0)
            return;

        if (mouse.Position != previous.Position && hovered != Menu.SelectedIndex)
        {
            Menu.SelectedIndex = hovered;
            Theme.Sounds.Play(UiSound.Move);
        }
        if (mouse.LeftButton == ButtonState.Pressed && previous.LeftButton == ButtonState.Released)
        {
            InputSource source = null;
            foreach (var s in Ui.Sources)
                if (s.UsesDevice(InputDevice.KeyboardMouse))
                    source = s;
            if (source == null)
                return;
            Menu.SelectedIndex = hovered;
            Theme.Sounds.Play(UiSound.Confirm);
            Menu.Items[hovered].Activate(source);
        }
    }

    /// <summary>
    /// Where a menu item is on screen (in UI units), right-aligned on the menu column
    /// </summary>
    private Rectangle ItemBounds(int index)
    {
        var font = Theme.TextFont;
        var size = font.MeasureString(Menu.Items[index].Text) * ItemScale;
        float right = UiSize.X * RightEdge;
        float y = UiSize.Y * FirstItemY + index * ItemSpacing;
        return new Rectangle((int)(right - size.X - 20), (int)(y - 6), (int)size.X + 40, (int)ItemSpacing - 4);
    }

    public override void Draw(GameTime gameTime)
    {
        float alpha = Transition.Alpha;
        var font = Theme.TextFont;
        SpriteBatch.Begin(transformMatrix: UiTransform);

        // The logo
        float logo = Math.Clamp((_time - LogoIn) / (LogoFullyIn - LogoIn), 0, 1);
        logo = logo * logo * (3 - 2 * logo) * alpha;
        var logoCenter = new Vector2(UiSize.X * LogoX, UiSize.Y * LogoY);
        if (logo > 0)
            SpriteBatch.Draw(_logo, logoCenter, null, Color.White * logo, 0, new Vector2(_logo.Width / 2f, _logo.Height / 2f),
                LogoScale, SpriteEffects.None, 0);

        if (OnTitle)
        {
            // "PRESS SPACE" on a dark band, pulsing
            float prompt = Math.Clamp((_time - PromptIn) / 0.6f, 0, 1) * alpha;
            if (prompt > 0)
            {
                float pulse = 0.6f + 0.4f * MathF.Sin((_time - PromptIn) * 3f);
                var bandCenter = new Vector2(logoCenter.X, UiSize.Y * PromptY);
                DrawBand(bandCenter, 760, 54, prompt);
                DrawRight("PRESS SPACE", bandCenter + new Vector2(font.MeasureString("PRESS SPACE").X * 0.4f, 0), 0.8f,
                    Color.White * (prompt * pulse));
            }
        }
        else
        {
            float items = Math.Clamp((_time - _pressedAt.Value) / ItemsFadeIn, 0, 1) * alpha;
            float right = UiSize.X * RightEdge;
            for (int i = 0; i < Menu.Items.Count; i++)
            {
                var item = Menu.Items[i];
                bool selected = HasFocus && i == Menu.SelectedIndex;
                float slide = (1 - items) * 40 * (i + 1);
                float y = UiSize.Y * FirstItemY + i * ItemSpacing + font.LineSpacing * ItemScale / 2;
                var color = !item.IsEnabled ? Theme.DisabledColor : selected ? SelectedColor : ItemColor;
                DrawRight(item.Text, new Vector2(right + slide, y), ItemScale, color * items);
                if (selected)
                    DrawBrackets(ItemBounds(i), items);
            }

            // What the selected choice does
            if (Menu.SelectedIndex >= 0 && Menu.SelectedIndex < _descriptions.Length)
                DrawRight(_descriptions[Menu.SelectedIndex], new Vector2(right, UiSize.Y * DescriptionY), 0.62f,
                    Color.White * (items * 0.9f));
        }

        DrawStripes(alpha);
        SpriteBatch.End();
    }

    /// <summary>
    /// Draws text right-aligned on a point (vertically centred on it)
    /// </summary>
    private void DrawRight(string text, Vector2 rightMiddle, float scale, Color color)
    {
        var font = Theme.TextFont;
        var size = font.MeasureString(text) * scale;
        SpriteBatch.DrawString(font, text, new Vector2(rightMiddle.X - size.X, rightMiddle.Y - size.Y / 2), color,
            0, Vector2.Zero, scale, SpriteEffects.None, 0);
    }

    /// <summary>
    /// Cyan corner brackets around the selected item, as in Fall of Cybertron
    /// </summary>
    private void DrawBrackets(Rectangle box, float alpha)
    {
        var blank = Stack.BlankTexture;
        var color = SelectedColor * alpha;
        const int arm = 16, thick = 3;
        foreach (int x in new[] { box.Left, box.Right - thick })
        {
            SpriteBatch.Draw(blank, new Rectangle(x, box.Top, thick, box.Height), color);
            int armX = x == box.Left ? x : x - arm + thick;
            SpriteBatch.Draw(blank, new Rectangle(armX, box.Top, arm, thick), color);
            SpriteBatch.Draw(blank, new Rectangle(armX, box.Bottom - thick, arm, thick), color);
        }
    }

    /// <summary>
    /// A dark band, fading out at both ends, behind the title screen's prompt
    /// </summary>
    private void DrawBand(Vector2 center, float width, float height, float alpha)
    {
        const int strips = 40;
        float strip = width / strips;
        for (int i = 0; i < strips; i++)
        {
            float f = 1 - Math.Abs((i + 0.5f) / strips * 2 - 1);
            SpriteBatch.Draw(Stack.BlankTexture,
                new Rectangle((int)(center.X - width / 2 + i * strip), (int)(center.Y - height / 2), (int)strip + 1, (int)height),
                Color.Black * (0.6f * MathF.Min(1, f * 3) * alpha));
        }
    }

    /// <summary>
    /// Fall of Cybertron's red stripes slashing across the bottom right corner
    /// </summary>
    private void DrawStripes(float alpha)
    {
        var blank = Stack.BlankTexture;
        float angle = -1.15f;     // steep, leaning right
        var corner = new Vector2(UiSize.X, UiSize.Y);
        SpriteBatch.Draw(blank, corner + new Vector2(-150, 30), null, new Color(200, 20, 30) * alpha, angle,
            new Vector2(0, 0.5f), new Vector2(560, 70), SpriteEffects.None, 0);
        SpriteBatch.Draw(blank, corner + new Vector2(-205, 30), null, Color.Black * alpha, angle,
            new Vector2(0, 0.5f), new Vector2(560, 10), SpriteEffects.None, 0);
        SpriteBatch.Draw(blank, corner + new Vector2(-228, 30), null, new Color(200, 20, 30) * alpha, angle,
            new Vector2(0, 0.5f), new Vector2(560, 14), SpriteEffects.None, 0);
    }

    /// <summary>
    /// Cancelling the main menu asks the player to confirm they want to exit
    /// </summary>
    protected override void OnCancel(InputSource source)
    {
        var prompt = new PromptLayer("Are you sure you want to exit?");
        prompt.Accepted += _ => _onExit();
        Open(prompt);
    }
}
