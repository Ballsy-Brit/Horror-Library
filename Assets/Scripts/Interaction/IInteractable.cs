using System;
using MyGame.Player;

namespace MyGame.Interaction
{
    public interface IInteractable
    {
        /// <summary>
        /// Returns the text prompt that should show up on the UI when aiming at this interactable.
        /// </summary>
        string GetInteractPrompt();

        /// <summary>
        /// Called when the player executes the interaction.
        /// Returns true if interaction was successful.
        /// </summary>
        bool OnInteract(PlayerInventory inventory);
    }

    public interface IInteractablePromptChangeNotifier
    {
        event Action PromptChanged;
    }
}
