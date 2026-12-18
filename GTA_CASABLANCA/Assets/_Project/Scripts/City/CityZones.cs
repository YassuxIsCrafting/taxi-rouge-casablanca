namespace GTA.City
{
    /// <summary>Player-facing names of the fictional city's districts.</summary>
    public static class CityZones
    {
        public static string Name(Zone z) => z switch
        {
            Zone.Centre => "Centre-ville",
            Zone.Medina => "Ancienne médina",
            Zone.Business => "Quartier des affaires",
            Zone.Villas => "Les Villas",
            Zone.Maarif => "Maârif",
            Zone.Populaire => "Quartiers populaires",
            Zone.Industrial => "Zone industrielle",
            Zone.Port => "Le port",
            Zone.Park => "Le parc",
            Zone.Place => "La grande place",
            Zone.Waterfront => "La corniche",
            _ => "Casablanca",
        };

        /// <summary>Zone of the block containing (x, z), or of the nearest block within 40 m (streets take the name of the area).</summary>
        public static bool TryZoneAt(CityLayout l, float x, float z, out Zone zone)
        {
            float best = 40f * 40f; zone = Zone.Centre; bool found = false;
            foreach (var b in l.blocks)
            {
                var r = b.rect;
                float dx = x < r.x0 ? r.x0 - x : x > r.x1 ? x - r.x1 : 0f;
                float dz = z < r.z0 ? r.z0 - z : z > r.z1 ? z - r.z1 : 0f;
                float d = dx * dx + dz * dz;
                if (d < best || (d == 0f && !found)) { best = d; zone = b.zone; found = true; if (d == 0f) return true; }
            }
            return found;
        }
    }
}
