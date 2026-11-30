using Microsoft.Xna.Framework;
using CIS580.Flow;
using CIS580.Input;
using MechaHorde.Audio;
using MechaHorde.Input;
using MechaHorde.UI;

namespace MechaHorde.States;

/// <summary>
/// The main menu, where the game starts. Any player, on any device, may use it.
/// </summary>
/// <remarks>
/// When the game first starts, the menu opens with the title sequence: the credits, then the
/// title screen (Sara watching her planet under attack), and, once someone presses a button,
/// Sara walking into the lab, where the menu slides in. It's timed so that if the player is as
/// quick as possible, the menu arrives right on the string entrance in the menu music (see
/// <see cref="TitleTimeline"/>). Coming back to the menu later (e.g. after a game) skips
/// straight to the lab.
/// </remarks>
public sealed class MainMenuState : AppState
{
    private readonly bool _playIntro;
    private TitleSequence _title;
    private TitleSequenceLayer _titleLayer;
    private ShipLabLayer _lab;
    private MainMenuLayer _menu;
    private bool _menuShown;
    private InputSource _campaignPlayer;   // who chose Campaign, while Sara suits up

    /// <param name="playIntro">Whether to open with the credits and title screen</param>
    public MainMenuState(bool playIntro = false)
    {
        _playIntro = playIntro;
    }

    protected override void Enter()
    {
        ListenTo(Controls.AllDevices());

        // The red sky and drifting planet, seen through the lab's window
        Show(new BackgroundLayer());

        if (_playIntro)
        {
            _title = new TitleSequence();
            _lab = Show(new ShipLabLayer(_title));
            _titleLayer = Show(new TitleSequenceLayer(_title));

            // The layers have loaded their (large) textures by now, so the music and the
            // sequence's clock start together, without a loading hitch between them
            MenuAudio.PlayMenuMusic();
            _title.Start();
        }
        else
        {
            MenuAudio.PlayMenuMusic();
            _lab = Show(new ShipLabLayer());
            ShowMenu();
        }
    }

    public override void Update(GameTime gameTime)
    {
        // Once Sara has suited up (and the screen is black), into the game
        if (_campaignPlayer != null)
        {
            if (_lab.SuitUpFinished)
            {
                var game = new InGameState(new[] { Controls.SinglePlayerFor(_campaignPlayer) });
                _campaignPlayer = null;
                Flow.Change(new LoadingState(game));
            }
            return;
        }

        if (_title == null || _menuShown)
            return;

        double sincePress = _title.SincePress;
        if (sincePress < 0)
            return;

        // Once the lab has faded up, the title screen is done
        if (_titleLayer != null && sincePress >= TitleTimeline.LabFullyIn)
        {
            _titleLayer.Close();
            _titleLayer = null;
        }

        // Start the menu sliding in so it's fully on screen at the end of the walk-out
        double menuTransition = Layers.Theme.MenuTransition.TotalSeconds;
        if (sincePress >= TitleTimeline.WalkOutLength - menuTransition)
            ShowMenu();
    }

    private void ShowMenu()
    {
        _menuShown = true;
        // For a single player game, pass null for onLocalMultiplayer to remove that choice
        _menu = Show(new MainMenuLayer(
            onPlay: StartGame,
            onLocalMultiplayer: _ => Flow.Change(new LobbyState()),
            onExit: () => Game.Exit()));
    }

    /// <summary>
    /// Starts a single player game for whoever chose "Campaign", using the device they chose it
    /// with: the menu slides away and Sara suits up, then the game loads
    /// </summary>
    private void StartGame(InputSource chosenWith)
    {
        if (_campaignPlayer != null)
            return;
        _campaignPlayer = chosenWith;
        _menu.Close();
        _lab.SuitUp();
    }

    private GameControls Controls => Game.Services.GetService<GameControls>();
    private GameAudio MenuAudio => Game.Services.GetService<GameAudio>();
}
