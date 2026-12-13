namespace GTA.Core
{
    /// <summary>Layer and tag names configured by GTA/Setup (see ProjectSetup.cs). Keep in sync.</summary>
    public static class GameLayers
    {
        public const string Terrain = "Terrain";
        public const string Road = "Road";
        public const string Building = "Building";
        public const string Player = "Player";
        public const string Vehicle = "Vehicle";
        public const string NPC = "NPC";
        public const string Interactable = "Interactable";
        public const string Prop = "Prop";
        public const string Trigger = "Trigger";

        public static readonly string[] All = { Terrain, Road, Building, Player, Vehicle, NPC, Interactable, Prop, Trigger };
    }

    public static class GameTags
    {
        public const string Vehicle = "Vehicle";
        public const string NPC = "NPC";
        public const string Police = "Police";
        public const string Interactable = "Interactable";
        public const string SpawnPoint = "SpawnPoint";
        public const string Sector = "Sector";

        public static readonly string[] All = { Vehicle, NPC, Police, Interactable, SpawnPoint, Sector };
    }
}
