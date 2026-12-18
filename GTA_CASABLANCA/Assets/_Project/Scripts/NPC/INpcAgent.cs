using UnityEngine;

namespace GTA.NPC
{
    public enum NpcMood { Calm, Alert, Fleeing, Aggressive, Down }

    /// <summary>Contract for pedestrians (PedestrianAgent walks the sidewalk loops of SidewalkNetwork).</summary>
    public interface INpcAgent
    {
        NpcMood Mood { get; }
        void ReactTo(Vector3 eventPosition, float intensity);
    }
}
