using CIS580.Input;
using CIS580.UI;
using Microsoft.Xna.Framework;

namespace MechaHorde.UI;

/// <summary>
/// A message in a panel over the screen (e.g. "Coming soon"), closed by confirm or cancel
/// </summary>
public class NoticeLayer : Layer
{
    private readonly string _message;

    public NoticeLayer(string message)
    {
        _message = message;
        IsPopup = true;
    }

    public override void HandleInput(GameTime gameTime)
    {
        if (Ui.WasPressed(UiControl.Confirm) || Ui.WasPressed(UiControl.Cancel))
        {
            Theme.Sounds.Play(UiSound.Cancel);
            Close();
        }
    }

    public override void Draw(GameTime gameTime) => DrawMessagePanel(_message);
}
