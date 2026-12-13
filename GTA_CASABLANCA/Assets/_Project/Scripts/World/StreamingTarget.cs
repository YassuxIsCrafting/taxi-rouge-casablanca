using UnityEngine;

namespace GTA.World
{
    /// <summary>Marks the transform the world streams around (the player, or the camera while no player exists).</summary>
    public sealed class StreamingTarget : MonoBehaviour
    {
        public static StreamingTarget Active { get; private set; }
        [SerializeField] int priority;

        void OnEnable()
        {
            if (Active == null || priority >= Active.priority) Active = this;
        }

        void OnDisable()
        {
            if (Active == this) Active = null;
        }
    }
}
