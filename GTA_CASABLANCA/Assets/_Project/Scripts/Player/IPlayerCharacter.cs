using UnityEngine;

namespace GTA.Player
{
    /// <summary>Contract for the third-person character (on foot). Implementation planned in roadmap phase 1.</summary>
    public interface IPlayerCharacter
    {
        Transform Transform { get; }
        bool IsInVehicle { get; }
        void Teleport(Vector3 position, Quaternion rotation);
    }
}
