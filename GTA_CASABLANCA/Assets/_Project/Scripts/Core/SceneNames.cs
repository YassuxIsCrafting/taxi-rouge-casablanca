namespace GTA.Core
{
    /// <summary>Central list of scene names used by the game flow. Must match the Build Profile scene list.</summary>
    public static class SceneNames
    {
        public const string Bootstrap = "Bootstrap";
        public const string MainMenu = "MainMenu";
        public const string CasablancaMap = "Casablanca_Map"; // legacy OSM import (kept for reference)
        public const string CityMain = "City_Main";        // the fictional Casablanca (main playable world)
        public const string PlayerTest = "Player_Test";
        public const string VehicleTest = "Vehicle_Test";
    }
}
