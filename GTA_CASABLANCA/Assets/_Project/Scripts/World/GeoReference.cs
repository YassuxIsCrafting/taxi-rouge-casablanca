using System;
using UnityEngine;

namespace GTA.World
{
    /// <summary>
    /// Converts between WGS84 latitude/longitude and the game's local metric frame.
    /// The map export uses "+proj=tmerc +lat_0=33.5624 +lon_0=-7.59114 +k=1 +ellps=WGS84" (Transverse Mercator,
    /// origin = central Casablanca). Unity convention in this project: X = east, Y = altitude, Z = north (metres).
    /// Forward projection uses Snyder's series (USGS PP1395, eq. 8-9/8-10): millimetre accuracy within the 16 km map.
    /// </summary>
    [Serializable]
    public struct GeoReference
    {
        public double originLatitude;
        public double originLongitude;

        const double A = 6378137.0;              // WGS84 semi-major axis
        const double F = 1.0 / 298.257223563;    // WGS84 flattening
        static readonly double E2 = F * (2 - F);
        static readonly double Ep2 = E2 / (1 - E2);

        public static readonly GeoReference Casablanca = new GeoReference { originLatitude = 33.5624, originLongitude = -7.59114 };

        /// <summary>Latitude/longitude (degrees) to local position (x = east, z = north). Altitude is passed through.</summary>
        public Vector3 GeoToLocal(double latitude, double longitude, float altitude = 0f)
        {
            Project(latitude, longitude, out var e, out var n);
            Project(originLatitude, originLongitude, out _, out var n0);
            return new Vector3((float)e, altitude, (float)(n - n0));
        }

        /// <summary>Local position back to latitude/longitude (degrees), by Newton iteration on the forward projection.</summary>
        public void LocalToGeo(Vector3 local, out double latitude, out double longitude)
        {
            latitude = originLatitude + local.z / 110940.0;
            longitude = originLongitude + local.x / (111320.0 * Math.Cos(originLatitude * Math.PI / 180.0));
            for (int i = 0; i < 8; i++)
            {
                var p = GeoToLocal(latitude, longitude);
                double dx = local.x - p.x, dz = local.z - p.z;
                if (Math.Abs(dx) < 1e-4 && Math.Abs(dz) < 1e-4) break;
                const double h = 1e-6;
                var pLat = GeoToLocal(latitude + h, longitude);
                var pLon = GeoToLocal(latitude, longitude + h);
                double a11 = (pLon.x - p.x) / h, a12 = (pLat.x - p.x) / h;
                double a21 = (pLon.z - p.z) / h, a22 = (pLat.z - p.z) / h;
                double det = a11 * a22 - a12 * a21;
                longitude += (a22 * dx - a12 * dz) / det;
                latitude += (a11 * dz - a21 * dx) / det;
            }
        }

        void Project(double latDeg, double lonDeg, out double easting, out double northing)
        {
            double phi = latDeg * Math.PI / 180.0;
            double lam = (lonDeg - originLongitude) * Math.PI / 180.0;
            double sin = Math.Sin(phi), cos = Math.Cos(phi), tan = Math.Tan(phi);
            double N = A / Math.Sqrt(1 - E2 * sin * sin);
            double T = tan * tan;
            double C = Ep2 * cos * cos;
            double Ad = lam * cos;
            double M = MeridianArc(phi);
            easting = N * (Ad + (1 - T + C) * Math.Pow(Ad, 3) / 6 + (5 - 18 * T + T * T + 72 * C - 58 * Ep2) * Math.Pow(Ad, 5) / 120);
            northing = M + N * tan * (Ad * Ad / 2 + (5 - T + 9 * C + 4 * C * C) * Math.Pow(Ad, 4) / 24
                       + (61 - 58 * T + T * T + 600 * C - 330 * Ep2) * Math.Pow(Ad, 6) / 720);
        }

        static double MeridianArc(double phi)
        {
            double e4 = E2 * E2, e6 = e4 * E2;
            return A * ((1 - E2 / 4 - 3 * e4 / 64 - 5 * e6 / 256) * phi
                        - (3 * E2 / 8 + 3 * e4 / 32 + 45 * e6 / 1024) * Math.Sin(2 * phi)
                        + (15 * e4 / 256 + 45 * e6 / 1024) * Math.Sin(4 * phi)
                        - (35 * e6 / 3072) * Math.Sin(6 * phi));
        }
    }
}
