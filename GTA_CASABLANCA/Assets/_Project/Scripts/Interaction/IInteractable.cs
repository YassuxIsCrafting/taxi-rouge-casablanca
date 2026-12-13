using UnityEngine;

namespace GTA.Interaction
{
    /// <summary>Contract for anything the player can use: doors, shops, vehicles, pickups, mission markers.</summary>
    public interface IInteractable
    {
        string Prompt { get; }
        bool CanInteract(GameObject interactor);
        void Interact(GameObject interactor);
    }
}
