using NamelessRogue.Engine.Abstraction;

namespace NamelessRogue.Engine.Systems.Ingame
{
    /// <summary>
    /// Tells the ability-targeting context which quickbar ability is being aimed.
    /// Enqueued by <see cref="IngameIntentSystem"/> right before the context switch.
    /// </summary>
    public class AbilityTargetingCommand : ICommand
    {
        public AbilityTargetingCommand(int abilityIndex)
        {
            AbilityIndex = abilityIndex;
        }

        public int AbilityIndex { get; }
    }
}