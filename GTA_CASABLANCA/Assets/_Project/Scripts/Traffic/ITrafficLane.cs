using UnityEngine;

namespace GTA.Traffic
{
    /// <summary>Lane graph contract. Will be generated from the OSM road features (features.json) of each sector.</summary>
    public interface ITrafficLane
    {
        int Id { get; }
        float SpeedLimitKmh { get; }
        Vector3 Evaluate(float t);
        ITrafficLane[] Next { get; }
    }
}
