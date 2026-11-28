using ColossalFramework.Math;
using UnityEngine;

namespace ZoneAsphalt
{
    internal static partial class AsphaltTerrain
    {
        private enum Boundary : byte { None, Paving, ZonedPaving, ElevatedRoad }

        private const int MaximumSteps = 7;
        private static readonly int[] directionsX = { 1, 0, 1, 1 };
        private static readonly int[] directionsZ = { 0, 1, 1, -1 };

        private static void JoinAsphaltGaps(TerrainManager terrain, TerrainArea surfaceArea, TerrainArea zoneArea,
            int left, int bottom, int right, int top, int surfaceWidth, int zoneWidth)
        {
            int width = right - left + 1;
            int height = top - bottom + 1;
            if (width < 3 || height < 3) return;

            var mask = new Boundary[width * height];
            int surfaceOffset = (bottom - (surfaceArea.m_minZ << 2)) * surfaceWidth + left - (surfaceArea.m_minX << 2);
            int zoneOffset = (bottom - (zoneArea.m_minZ << 2)) * zoneWidth + left - (zoneArea.m_minX << 2);
            var zones = terrain.m_tempZones;
            var surface = terrain.m_tempSurface;
            bool foundZone = false;
            for (int z = 0; z < height; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    var ground = surface[surfaceOffset + z * surfaceWidth + x];
                    if (ground.m_pavementA < 160 && ground.m_pavementB < 160) continue;
                    bool zoned = IsZoned(zones[zoneOffset + z * zoneWidth + x].m_zone);
                    mask[z * width + x] = zoned ? Boundary.ZonedPaving : Boundary.Paving;
                    foundZone |= zoned;
                }
            }

            if (!foundZone) return;
            ProjectRoadDecks(terrain, mask, left, bottom, width, height);
            for (int z = 0; z < height; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    Boundary boundary = mask[z * width + x];
                    if (boundary == Boundary.Paving || boundary == Boundary.ZonedPaving) continue;
                    int index = surfaceOffset + z * surfaceWidth + x;
                    var ground = surface[index];
                    if (ground.m_clipped > 0 || ground.m_field > 100 || ground.m_pavementA == 255) continue;
                    var zone = zones[zoneOffset + z * zoneWidth + x];
                    if (boundary != Boundary.ElevatedRoad && !IsZoned(zone.m_zone) && zone.m_minD2 <= .01f) continue;
                    if (!BoundedByPaving(mask, x, z, width, height) || IsUnderWater(terrain, x + left, z + bottom))
                        continue;
                    ground.m_pavementA = 255;
                    surface[index] = ground;
                }
            }
        }

        private static bool BoundedByPaving(Boundary[] mask, int x, int z, int width, int height)
        {
            bool underRoad = mask[z * width + x] == Boundary.ElevatedRoad;
            for (int direction = 0; direction < directionsX.Length; direction++)
            {
                int dx = directionsX[direction];
                int dz = directionsZ[direction];
                int limit = direction < 2 ? MaximumSteps : 5;
                if (underRoad &&
                    (HasZonedPaving(mask, x, z, dx, dz, width, height, limit) ||
                     HasZonedPaving(mask, x, z, -dx, -dz, width, height, limit))) return true;

                int firstDistance, secondDistance;
                Boundary first = Seek(mask, x, z, dx, dz, width, height, limit, out firstDistance);
                Boundary second = Seek(mask, x, z, -dx, -dz, width, height, limit, out secondDistance);
                if (first != Boundary.None && second != Boundary.None && firstDistance + secondDistance <= limit &&
                    (first == Boundary.ZonedPaving || second == Boundary.ZonedPaving)) return true;
            }
            return false;
        }

        private static bool HasZonedPaving(Boundary[] mask, int x, int z, int dx, int dz, int width, int height, int limit)
        {
            for (int step = 0; step < limit; step++)
            {
                x += dx;
                z += dz;
                if (x < 0 || x >= width || z < 0 || z >= height) return false;
                if (mask[z * width + x] == Boundary.ZonedPaving) return true;
            }
            return false;
        }

        private static Boundary Seek(Boundary[] mask, int x, int z, int dx, int dz, int width, int height, int limit,
            out int distance)
        {
            for (distance = 1; distance < limit; distance++)
            {
                x += dx;
                z += dz;
                if (x < 0 || x >= width || z < 0 || z >= height) return Boundary.None;
                Boundary value = mask[z * width + x];
                if (value != Boundary.None) return value;
            }
            return Boundary.None;
        }

        private static void ProjectRoadDecks(TerrainManager terrain, Boundary[] mask, int left, int bottom,
            int width, int height)
        {
            var net = NetManager.instance;
            float startX = SamplePosition(left);
            float startZ = SamplePosition(bottom);
            int minX = GridIndex(startX - 110);
            int minZ = GridIndex(startZ - 110);
            int maxX = GridIndex(startX + SampleSpacing * (width - 1) + 110);
            int maxZ = GridIndex(startZ + SampleSpacing * (height - 1) + 110);
            var segments = net.m_segments.m_buffer;
            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    ushort id = net.m_segmentGrid[z * 270 + x];
                    for (int visited = 0; id != 0 && visited < segments.Length; visited++)
                    {
                        var road = segments[id];
                        id = road.m_nextGridSegment;
                        if ((road.m_flags & NetSegment.Flags.Created) == 0 || road.Info == null ||
                            road.Info.m_class.m_service != ItemClass.Service.Road) continue;

                        float elevation = road.m_middlePosition.y - terrain.SampleDetailHeightSmooth(road.m_middlePosition);
                        if (elevation < 3 || elevation > 30) continue;

                        var curve = new Bezier3();
                        curve.a = net.m_nodes.m_buffer[road.m_startNode].m_position;
                        curve.d = net.m_nodes.m_buffer[road.m_endNode].m_position;
                        NetSegment.CalculateMiddlePoints(curve.a, road.m_startDirection, curve.d, road.m_endDirection,
                            true, true, out curve.b, out curve.c);
                        float length = Vector3.Distance(curve.a, curve.b) + Vector3.Distance(curve.b, curve.c) +
                            Vector3.Distance(curve.c, curve.d);
                        int steps = Mathf.Clamp(Mathf.CeilToInt(length / 3f), 1, 180);
                        float halfWidth = road.Info.m_halfWidth + 2f;
                        for (int i = 0; i <= steps; i++)
                            MarkDeckSample(mask, width, height, startX, startZ, curve.Position(i / (float)steps), halfWidth);
                    }
                }
            }
        }

        private static void MarkDeckSample(Boundary[] mask, int width, int height, float startX, float startZ,
            Vector3 point, float halfWidth)
        {
            int firstX = Mathf.Max(0, Mathf.CeilToInt((point.x - halfWidth - startX) / SampleSpacing));
            int lastX = Mathf.Min(width - 1, Mathf.FloorToInt((point.x + halfWidth - startX) / SampleSpacing));
            int firstZ = Mathf.Max(0, Mathf.CeilToInt((point.z - halfWidth - startZ) / SampleSpacing));
            int lastZ = Mathf.Min(height - 1, Mathf.FloorToInt((point.z + halfWidth - startZ) / SampleSpacing));
            for (int row = firstZ; row <= lastZ; row++)
            {
                for (int column = firstX; column <= lastX; column++)
                {
                    float dx = startX + column * SampleSpacing - point.x;
                    float dz = startZ + row * SampleSpacing - point.z;
                    int key = row * width + column;
                    if (mask[key] == Boundary.None && dx * dx + dz * dz <= halfWidth * halfWidth)
                        mask[key] = Boundary.ElevatedRoad;
                }
            }
        }

        private static int GridIndex(float value)
        {
            return Mathf.Clamp(Mathf.FloorToInt(value / 64f + 135), 0, 269);
        }
    }
}
