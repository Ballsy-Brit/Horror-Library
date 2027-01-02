namespace MyGame.Player
{
    /// <summary>Something the player can carry and use, such as the flashlight or a future weapon.</summary>
    public interface IEquippable
    {
        bool IsActive { get; }
        void Use();
    }
}
