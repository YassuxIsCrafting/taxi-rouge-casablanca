using System;

namespace GTA.Police
{
    /// <summary>Wanted level model (0-5 stars). Police AI and HUD will observe it; crimes raise it via the EventBus.</summary>
    [Serializable]
    public sealed class WantedLevel
    {
        public const int MaxStars = 5;
        public int Stars { get; private set; }
        public event Action<int> Changed;

        public void Set(int stars)
        {
            stars = Math.Clamp(stars, 0, MaxStars);
            if (stars == Stars) return;
            Stars = stars;
            Changed?.Invoke(stars);
        }
    }
}
