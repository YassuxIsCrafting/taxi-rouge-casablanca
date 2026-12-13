using UnityEngine;

namespace GTA.World
{
    /// <summary>Root object of a sector scene. Holds metadata; future home of sector-local LOD/props/spawn data.</summary>
    public sealed class SectorRoot : MonoBehaviour
    {
        public int col;
        public int row;
        public string sourceFile;
        public string Id => $"X{col}_Y{row}";
    }
}
