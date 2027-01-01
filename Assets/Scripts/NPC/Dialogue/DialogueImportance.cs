namespace MyGame.NPC
{
    /// <summary>
    /// Defines the importance level of a dialogue sequence or line.
    /// Controls player interaction options (can exit, can skip, etc.).
    /// </summary>
    public enum DialogueImportance
    {
        /// <summary>
        /// Optional conversation. Player can exit anytime.
        /// </summary>
        Optional = 0,

        /// <summary>
        /// Standard conversation. Player can exit, but conversationally appropriate.
        /// </summary>
        Normal = 1,

        /// <summary>
        /// Important conversation. May have story implications.
        /// Player can still exit but it's conversationally unusual.
        /// </summary>
        Important = 2,

        /// <summary>
        /// Critical conversation. Player should not be able to exit.
        /// Story-altering information.
        /// </summary>
        Critical = 3
    }
}
