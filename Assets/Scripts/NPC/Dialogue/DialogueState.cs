namespace MyGame.NPC
{
    /// <summary>
    /// Defines dialogue runtime states.
    /// Used by DialogueManager to control state transitions and behavior.
    /// </summary>
    public enum DialogueState
    {
        /// <summary>
        /// No dialogue is active. Can start a new dialogue.
        /// </summary>
        Inactive = 0,

        /// <summary>
        /// A dialogue sequence is being initialized. First line is loading.
        /// </summary>
        Starting = 1,

        /// <summary>
        /// A dialogue line is actively being displayed to the player.
        /// </summary>
        ShowingLine = 2,

        /// <summary>
        /// Text is currently typing out via typewriter effect.
        /// </summary>
        Typing = 3,

        /// <summary>
        /// Text is fully displayed. Waiting for player input to advance.
        /// </summary>
        WaitingForInput = 4,

        /// <summary>
        /// Dialogue sequence is ending and cleaning up.
        /// </summary>
        Ending = 5
    }
}
