namespace GTA.World
{
    public readonly struct SectorLoadedEvent { public readonly string SectorId; public SectorLoadedEvent(string id) => SectorId = id; }
    public readonly struct SectorUnloadedEvent { public readonly string SectorId; public SectorUnloadedEvent(string id) => SectorId = id; }
}
