namespace MechaHorde.Simulation;

/// <summary>
/// Tracks the player's progress toward achievements (the game service from the
/// GameServicesAndComponents exercise). The game reports progress as it happens; the service
/// decides when an achievement is unlocked.
/// </summary>
public interface IAchievementService
{
    /// <summary>
    /// Reports progress toward an achievement
    /// </summary>
    /// <param name="achievement">The achievement's id, e.g. "city_saved"</param>
    /// <param name="progress">How far the player has got (e.g. waves survived); progress never goes back down</param>
    public void UpdateAchievment(string achievement, uint progress);
}
