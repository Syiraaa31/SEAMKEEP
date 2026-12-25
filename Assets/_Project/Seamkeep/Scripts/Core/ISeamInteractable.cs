using UnityEngine;

namespace Seamkeep.Core
{
    /// <summary>
    /// Unified zero-GC interaction contract for SEAMKEEP (Phase 4R-1.5B -> Phase 10).
    /// Implemented by SeamWorldSocketBase derivatives (SeamStitchSocket, SeamQuietPerchSocket, etc.)
    /// and future Workshop/Base/Companion interactables.
    /// </summary>
    public interface ISeamInteractable
    {
        string InteractableId { get; }
        string PromptLabel { get; }
        string PromptKey { get; }
        Transform PromptAnchor { get; }
        int Priority { get; }
        bool RequiresHold { get; }
        float HoldDuration { get; }

        bool CanInteract(GameObject interactor);
        void OnInteractStart(GameObject interactor);
        void OnInteractHold(GameObject interactor, float normalizedProgress);
        void OnInteractEnd(GameObject interactor, bool completed);
    }
}
