using System;
using UnityEngine;

namespace WotsOcean
{
    internal static class SeaEnvironment
    {
        private static readonly string[] CloudNames = { "Clear", "Scattered", "Broken", "Overcast" };

        private static bool Finite(float x)
        {
            return !float.IsNaN(x) && !float.IsInfinity(x);
        }

        private static Texture2D biomeTexture;
        private static int biomeX = -1, biomeY = -1;
        private static string biomeHint;

        // Mirror the game's read-only lookup at the encounter's coordinates. Don't
        // call GetBiomePath: it uses mutable TerrainTiles centre state and battle dates.
        private static string ReadBiome(TerrainTiles terrain, Vector2 coords)
        {
            Texture2D tex = terrain != null ? terrain.biomeLookup : null;
            if (tex == null || tex.width < 1 || tex.height < 1) return null;
            int x = Mathf.Min(tex.width - 1, Mathf.FloorToInt(Mathf.Repeat(coords.y, 360f) / 360f * tex.width));
            int y = Mathf.Min(tex.height - 1, Mathf.FloorToInt(Mathf.Clamp01((coords.x + 90f) / 180f) * tex.height));
            if (tex == biomeTexture && x == biomeX && y == biomeY) return biomeHint;
            biomeTexture = tex;
            biomeX = x;
            biomeY = y;
            biomeHint = null;
            Color pixel;
            try { pixel = tex.GetPixel(x, y); }
            catch (UnityException) { return null; } // platform/import may not permit CPU sampling
            if (pixel == Color.green) biomeHint = "Tropical";
            else if (pixel == Color.cyan) biomeHint = "Tundra";
            else if (pixel == Color.blue) biomeHint = "Taiga";
            else if (pixel == Color.white) biomeHint = "Polar";
            return biomeHint;
        }

        private static Vector2 BattleCoordinates(EngagementData battle, TerrainTiles terrain)
        {
            if (battle == null) return Vector2.zero;
            var campaign = CampaignManager.instance;
            if (battle.isCampaignEngagement && terrain != null && campaign != null &&
                campaign.campaignData != null && terrain.demWidth > 0 && terrain.demHalfWidth > 0)
            {
                var px = campaign.campaignData.lastEncounterPixelCoords;
                if (px != null && px.Length >= 2 && px[0] >= 0 && px[0] < terrain.demWidth &&
                    px[1] >= 0 && px[1] < terrain.demHalfWidth)
                {
                    float lon = (float)px[0] / terrain.demWidth * 360f;
                    return new Vector2((float)px[1] / terrain.demHalfWidth * 180f - 90f,
                        lon > 180f ? lon - 360f : lon);
                }
            }
            return battle.locationDecimalDegrees;
        }

        internal static void Read(Ceto.Ocean ocean, out bool cold, out int cloud, out float foam,
            out string diagnostics)
        {
            var manager = EngagementManager.instance;
            var battle = manager != null && manager.gameObject.activeInHierarchy ? manager.engagementData : null;
            var terrain = TerrainTiles.instance;
            Vector2 coords = BattleCoordinates(battle, terrain);
            bool located = Finite(coords.x) && Finite(coords.y) && Mathf.Abs(coords.x) <= 90f &&
                Mathf.Abs(coords.y) <= 180f && (coords.x != 0f || coords.y != 0f);
            // A visual heuristic rather than a geographic coastline mask. Equatorial
            // Atlantic and any missing/custom battle location use the warm default.
            cold = located && (Mathf.Abs(coords.x) >= 45f ||
                (coords.x >= 20f && coords.y >= -80f && coords.y <= 0f));
            string biome = located ? ReadBiome(terrain, coords) : null;
            if (biome == "Tundra" || biome == "Taiga" || biome == "Polar") cold = true;
            else if (biome == "Tropical" && Mathf.Abs(coords.x) < 45f) cold = false;
            string region = located ? string.Format("{0:F2} lat, {1:F2} lon", coords.x, coords.y) : "no coordinates";
            if (biome != null) region += ", " + biome;
            cloud = -1;
            if (battle != null)
                for (int i = 0; i < CloudNames.Length; i++)
                    if (string.Equals(battle.environmentWeather, CloudNames[i], StringComparison.OrdinalIgnoreCase))
                    {
                        cloud = i;
                        break;
                    }

            var spectrum = ocean != null ? ocean.Spectrum : null;
            foam = spectrum != null && Finite(spectrum.foamAmount) ? spectrum.foamAmount : 0f;
            float speed = spectrum != null ? spectrum.windSpeed : float.NaN;
            float degrees = ocean != null ? ocean.windDir : float.NaN;
            bool dirKnown = Finite(degrees);
            degrees = dirKnown ? Mathf.Repeat(degrees + 90f, 360f) : 0f; // EngagementManager compass bearing

            var cam = ThirdPersonCamera.instance != null ? ThirdPersonCamera.instance.thisCamera : null;
            string cameraInfo = "camera unavailable";
            if (cam != null && cam.isActiveAndEnabled && ocean != null)
            {
                float height = (cam.transform.position.y - ocean.level) / .1f;
                var view = EnvironmentSwitch.instance;
                cameraInfo = string.Format("{0:F0} m, {1}", height,
                    (view != null && view.isUnderwater) || height < 0f ? "underwater" : "surface");
            }

            diagnostics = string.Format("Sea {0} | Wind {1} @ {2} | {3} | {4}\nAuto: {5} ({6}) | Native foam {7:F2}",
                battle != null ? battle.currentSeaState.ToString() : "?",
                Finite(speed) ? (speed * 2f).ToString("0.0") + " kn" : "?", dirKnown ? degrees.ToString("0") + " deg" : "?",
                cloud >= 0 ? CloudNames[cloud] : "cloud unknown", cameraInfo,
                cold ? "NorthAtlantic_Cold" : "Pacific_TFA", region, foam);
        }
    }
}
