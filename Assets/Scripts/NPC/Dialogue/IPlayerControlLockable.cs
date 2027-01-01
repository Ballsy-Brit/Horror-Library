namespace MyGame.NPC
{
    /// <summary>
    /// Interface for locking/unlocking player control.
    /// Allows DialogueManager to request input disabling without tight coupling.
    /// </summary>
    public interface IPlayerControlLockable
    {
        /// <summary>
        /// Disables player input (movement, sprint, crouch).
        /// Camera input may or may not be locked - depends on implementation.
        /// </summary>
        void LockPlayerControl();

        /// <summary>
        /// Re-enables player input.
        /// </summary>
        void UnlockPlayerControl();

        /// <summary>
        /// Returns whether player control is currently locked.
        /// </summary>
        bool IsPlayerControlLocked();
    }
}
