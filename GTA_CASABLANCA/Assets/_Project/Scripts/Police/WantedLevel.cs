using System;
using GTA.Core;

namespace GTA.Police
{
    /// <summary>
    /// Wanted level (0-5 stars), pure rules: crimes add heat, each full point is a star; small offences are forgotten with
    /// time. Once wanted, stars only go away all together, by staying out of the police's sight long enough (or by arrest).
    /// </summary>
    [Serializable]
    public sealed class WantedLevel
    {
        public const int MaxStars = 5;
        const float Forget = 0.03f;                    // heat per second, while not wanted

        public int Stars { get; private set; }
        public float Heat { get; private set; }
        /// <summary>Seconds since the police last saw the player.</summary>
        public float Unseen { get; private set; }
        public float TimeToLose => 12f + 4f * Stars;
        /// <summary>0 (seen) to 1 (about to be lost).</summary>
        public float Escape => Stars == 0 ? 0f : Math.Clamp(Unseen / TimeToLose, 0f, 1f);
        public event Action<int> Changed;

        public static float HeatOf(CrimeKind kind) => kind == CrimeKind.CarRammed ? 0.4f : 1f;
        public static long Fine(int stars) => 60L * stars;

        public void Report(CrimeKind kind)
        {
            Heat = Math.Min(MaxStars, Heat + HeatOf(kind));
            Unseen = 0f;
            Apply(Math.Max(Stars, (int)(Heat + 0.001f)));
        }

        /// <summary>Returns true when the player has just shaken the police off.</summary>
        public bool Tick(float dt, bool seen)
        {
            if (Stars == 0) { Heat = Math.Max(0f, Heat - Forget * dt); return false; }
            Unseen = seen ? 0f : Unseen + dt;
            if (Unseen < TimeToLose) return false;
            Clear();
            return true;
        }

        public void Clear() { Heat = 0f; Unseen = 0f; Apply(0); }

        public void Set(int stars) { stars = Math.Clamp(stars, 0, MaxStars); Heat = stars; Unseen = 0f; Apply(stars); }

        void Apply(int stars)
        {
            if (stars == Stars) return;
            Stars = stars;
            Changed?.Invoke(stars);
        }
    }
}
