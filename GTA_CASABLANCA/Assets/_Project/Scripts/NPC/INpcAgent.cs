using UnityEngine;

namespace GTA.NPC
{
    public enum NpcMood { Calm, Alert, Fleeing, Aggressive }

    /// <summary>Contract for pedestrians. Driven by NavMesh (AI Navigation) on sidewalks, pooled by the population manager.</summary>
    public interface INpcAgent
    {
        NpcMood Mood { get; }
        void ReactTo(Vector3 eventPosition, float intensity);
    }
}
