using CIS580.Flow;
using CIS580.Input;
using MechaHorde.Audio;
using MechaHorde.Campaign;
using MechaHorde.Input;
using MechaHorde.UI;

namespace MechaHorde.States;

/// <summary>
/// The title screen and main menu, where the game starts. Any player, on any device, may use it.
/// </summary>
/// <remarks>
/// <para>
/// Laid out like Transformers: Fall of Cybertron's: the menu music starts, the planet fades up
/// on the left under attack from the robot hordes (<see cref="MenuBattleLayer"/>), the logo
/// fades in, then "PRESS SPACE"; pressing it brings in the menu (<see cref="MainMenuLayer"/>).
/// </para>
/// <para>
/// Campaign opens mission select; picking a mission goes to the lab (<see cref="LabState"/>)
/// with it. Multiplayer goes to the local multiplayer lobby for now (it'll become the
/// multiplayer lab). Extras is a placeholder.
/// </para>
/// </remarks>
public sealed class MainMenuState : AppState
{
    private readonly bool _showTitle;

    /// <param name="showTitle">
    /// Whether to start at the title screen ("PRESS SPACE"); false when coming back to the menu
    /// </param>
    public MainMenuState(bool showTitle = true)
    {
        _showTitle = showTitle;
    }

    protected override void Enter()
    {
        ListenTo(Controls.AllDevices());

        Show(new MenuBattleLayer());
        Game.Services.GetService<GameAudio>().PlayMenuMusic();

        Show(new MainMenuLayer(
            showTitle: _showTitle,
            onCampaign: OpenMissionSelect,
            onMultiplayer: _ => Flow.Change(new LobbyState()),
            onExtras: _ => Show(new NoticeLayer("EXTRAS\n\nComing soon.")),
            onExit: () => Game.Exit()));
    }

    /// <summary>
    /// Opens mission select for whoever chose "Campaign"; picking a mission takes them into the lab
    /// </summary>
    private void OpenMissionSelect(InputSource chosenWith)
    {
        var player = Controls.SinglePlayerFor(chosenWith);
        Show(new MissionSelectLayer(mission => Flow.Change(new LabState(player, mission))));
    }

    private GameControls Controls => Game.Services.GetService<GameControls>();
}
