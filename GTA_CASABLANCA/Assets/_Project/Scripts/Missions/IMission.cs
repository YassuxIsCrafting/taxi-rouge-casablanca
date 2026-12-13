namespace GTA.Missions
{
    public enum MissionState { Locked, Available, Active, Completed, Failed }

    /// <summary>Contract for missions. A data-driven mission system (ScriptableObject steps) will implement it.</summary>
    public interface IMission
    {
        string Id { get; }
        string Title { get; }
        MissionState State { get; }
        void Begin();
        void Abort();
    }
}
