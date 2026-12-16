using Game.Core.Collection;
using Game.Core.Events;
using Game.Core.Towers;

namespace Game.Presentation.Battle
{
    /// <summary>The player clicked a tower: UI shows its details.</summary>
    public struct TowerSelected : IGameEvent
    {
        public Tower Tower;
    }

    public struct TowerSelectionCleared : IGameEvent
    {
    }

    public struct GameSpeedChanged : IGameEvent
    {
        public float Speed;
        public bool Paused;
    }

    /// <summary>The battle is over and its rewards were added to the profile (and saved).</summary>
    public struct BattleRewardsGranted : IGameEvent
    {
        public BattleRewards Rewards;
    }
}
