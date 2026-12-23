using UnityEngine;

namespace BedroomDoll.Interactions
{
    /// <summary>
    /// Contract for world objects that the player cloth doll can interact with.
    /// </summary>
    public interface IInteractable
    {
        bool CanInteract { get; }
        string GetPrompt();
        void Interact(GameObject interactor);
    }
}
