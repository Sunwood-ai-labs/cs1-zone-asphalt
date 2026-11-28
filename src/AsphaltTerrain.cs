using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ZoneAsphalt
{
    internal static partial class AsphaltTerrain
    {
        private const string PatchId = "com.sunwood.zone-asphalt";
        private const float SampleSpacing = 4f;
        private const float FirstSamplePosition = -8638f;
        private static Harmony harmony;

        internal static void Install()
        {
            if (harmony != null) return;

            var patch = new Harmony(PatchId);
            const BindingFlags callbacks = BindingFlags.Static | BindingFlags.NonPublic;
            var updateSignature = new[]
            {
                typeof(int), typeof(int), typeof(int), typeof(int),
                typeof(bool), typeof(bool), typeof(bool)
            };
            try
            {
                patch.Patch(typeof(TerrainModify).GetMethod("UpdateArea", updateSignature),
                    new HarmonyMethod(typeof(AsphaltTerrain).GetMethod("CombineTerrainLayers", callbacks)),
                    null, null, null);
                patch.Patch(typeof(TerrainManager).GetMethod("Managers_TerrainUpdated"), null,
                    new HarmonyMethod(typeof(AsphaltTerrain).GetMethod("DrawZonedAsphalt", callbacks)),
                    null, null);
            }
            catch
            {
                patch.UnpatchAll(PatchId);
                throw;
            }
            harmony = patch;
        }

        internal static void Uninstall()
        {
            if (harmony == null) return;
            harmony.UnpatchAll(PatchId);
            harmony = null;
        }

        internal static void RefreshDetailedTiles()
        {
            const int tilesAcross = 9;
            const int terrainTileSize = 120;
            const int border = 4;
            var tiles = TerrainManager.instance.m_patches;
            for (int index = 0; index < tiles.Length; index++)
            {
                if (tiles[index].m_simDetailIndex == 0) continue;
                int x = index % tilesAcross * terrainTileSize;
                int z = index / tilesAcross * terrainTileSize;
                TerrainModify.UpdateArea(x - border, z - border, x + terrainTileSize + border,
                    z + terrainTileSize + border, false, true, true);
            }
        }

        private static void CombineTerrainLayers(ref bool __5, ref bool __6)
        {
            // Surface and zoning scratch buffers must represent the same dirty area.
            if (__5 || __6) __5 = __6 = true;
        }

        private static bool IsZoned(byte raster)
        {
            switch ((ItemClass.Zone)(raster & 15))
            {
                case ItemClass.Zone.ResidentialLow:
                case ItemClass.Zone.ResidentialHigh:
                case ItemClass.Zone.CommercialLow:
                case ItemClass.Zone.CommercialHigh:
                case ItemClass.Zone.Industrial:
                case ItemClass.Zone.Office:
                    return true;
                default:
                    return false;
            }
        }

        private static void DrawZonedAsphalt(TerrainArea surfaceArea, TerrainArea zoneArea)
        {
            var terrain = TerrainManager.instance;
            if (!terrain.m_modifyingZones || !terrain.m_modifyingSurface) return;

            int surfaceWidth = ((surfaceArea.m_maxX - surfaceArea.m_minX) << 2) + 1;
            int zoneWidth = ((zoneArea.m_maxX - zoneArea.m_minX) << 2) + 1;
            if (surfaceWidth < 1 || zoneWidth < 1) return;
            int left = Math.Max(zoneArea.m_minX, surfaceArea.m_minX) << 2;
            int right = Math.Min(zoneArea.m_maxX, surfaceArea.m_maxX) << 2;
            int bottom = Math.Max(zoneArea.m_minZ, surfaceArea.m_minZ) << 2;
            int top = Math.Min(zoneArea.m_maxZ, surfaceArea.m_maxZ) << 2;
            var zones = terrain.m_tempZones;
            var surface = terrain.m_tempSurface;

            for (int z = bottom; z <= top; z++)
            {
                int zoneRow = (z - (zoneArea.m_minZ << 2)) * zoneWidth - (zoneArea.m_minX << 2);
                int surfaceRow = (z - (surfaceArea.m_minZ << 2)) * surfaceWidth - (surfaceArea.m_minX << 2);
                for (int x = left; x <= right; x++)
                {
                    var cell = zones[zoneRow + x];
                    if (!IsZoned(cell.m_zone)) continue;
                    float opacity = 1f - Mathf.Sqrt(Mathf.Max(cell.m_minD2, 0)) * .25f;
                    int amount = Mathf.Clamp(Mathf.RoundToInt(opacity * 255f), 0, 255);
                    int index = surfaceRow + x;
                    var ground = surface[index];
                    if (ground.m_clipped > 0 || ground.m_pavementA >= amount || IsUnderWater(terrain, x, z))
                        continue;
                    ground.m_pavementA = (byte)amount;
                    surface[index] = ground;
                }
            }

            JoinAsphaltGaps(terrain, surfaceArea, zoneArea, left, bottom, right, top, surfaceWidth, zoneWidth);
        }

        private static float SamplePosition(int index)
        {
            return FirstSamplePosition + SampleSpacing * index;
        }

        private static bool IsUnderWater(TerrainManager terrain, int x, int z)
        {
            var point = new Vector3(SamplePosition(x), 0, SamplePosition(z));
            float water = terrain.WaterLevel(new Vector2(point.x, point.z));
            return water > 0 && water > terrain.SampleDetailHeightSmooth(point) + .4f;
        }
    }
}
