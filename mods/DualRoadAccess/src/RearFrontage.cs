using UnityEngine;

namespace DualRoadAccess
{
    internal static class RearFrontage
    {
        private const float ContactTolerance = 8f;
        private const float MaxGradeDifference = 4f;

        private struct Frontage
        {
            internal ushort Segment;
            internal Vector3 Curb;
        }

        private static bool Street(ushort id, bool ignoreClosed)
        {
            if (id == 0) return false;
            var roads = NetManager.instance.m_segments.m_buffer;
            if (id >= roads.Length) return false;
            NetSegment road = roads[id];
            if ((road.m_flags & NetSegment.Flags.Created) == 0 ||
                (road.m_flags & (NetSegment.Flags.Deleted | NetSegment.Flags.Collapsed | NetSegment.Flags.Flooded)) != 0 ||
                (!ignoreClosed && (road.m_flags2 & NetSegment.Flags2.EventClosed) != 0)) return false;
            NetInfo info = road.Info;
            return info != null && info.m_class.m_service == ItemClass.Service.Road &&
                info.m_netAI is RoadBaseAI && !info.m_netAI.IsUnderground() && !info.m_netAI.IsOverground() &&
                info.m_hasPedestrianLanes;
        }

        internal static bool TryAlternate(ushort buildingId, Vector3 request, PathUnit.Position existing,
            NetInfo.LaneType lanes, VehicleInfo.VehicleType vehicleTypes, VehicleInfo.VehicleCategory categories,
            bool ignoreClosed, out PathUnit.Position alternative)
        {
            alternative = default(PathUnit.Position);
            if (!DualRoadAccessSettings.DualAccessEnabled) return false;
            if (buildingId == 0 || existing.m_segment == 0) return false;
            var buildings = BuildingManager.instance.m_buildings.m_buffer;
            if (buildingId >= buildings.Length) return false;
            Building building = buildings[buildingId];
            if ((building.m_flags & Building.Flags.Created) == 0 ||
                (building.m_flags & (Building.Flags.Deleted | Building.Flags.Collapsed)) != 0 ||
                (building.m_flags2 & Building.Flags2.EventRouteClosed) != 0 ||
                building.Info == null || building.Info.m_class.m_service == ItemClass.Service.PublicTransport)
                return false;
            Frontage front, rear;
            if (!TryPair(building, ignoreClosed, out front, out rear)) return false;

            Frontage other;
            Vector3 endpoint;
            if (existing.m_segment == front.Segment) { other = rear; endpoint = front.Curb; }
            else if (existing.m_segment == rear.Segment) { other = front; endpoint = rear.Curb; }
            else return false;
            // A repath from elsewhere on either street is not a departure from this lot.
            Vector3 toRequest = request - endpoint;
            if (toRequest.sqrMagnitude > 28f * 28f &&
                (request - building.m_position).sqrMagnitude > 36f * 36f) return false;

            NetSegment segment = NetManager.instance.m_segments.m_buffer[existing.m_segment];
            if (existing.m_lane >= segment.Info.m_lanes.Length) return false;
            NetInfo.LaneType originalLane = segment.Info.m_lanes[existing.m_lane].m_laneType;
            NetInfo.LaneType mode = (originalLane & NetInfo.LaneType.Pedestrian) != 0 ?
                NetInfo.LaneType.Pedestrian : lanes & (NetInfo.LaneType.Vehicle | NetInfo.LaneType.TransportVehicle);
            if ((mode & lanes) == 0 || !TryLane(other, mode, vehicleTypes, categories, out alternative))
                return false;
            return alternative.m_segment != existing.m_segment;
        }

        private static bool TryPair(Building building, bool ignoreClosed, out Frontage front, out Frontage rear)
        {
            front = default(Frontage);
            rear = default(Frontage);
            ushort primary = building.m_accessSegment;
            if (!Street(primary, ignoreClosed)) return false;
            float halfLength = building.Length * 4f;
            if (halfLength <= 0f) return false;
            Vector3 axis = new Vector3(Mathf.Sin(building.m_angle),0f,-Mathf.Cos(building.m_angle));
            Vector3 frontFace = building.m_position - axis * halfLength;
            Vector3 backFace = building.m_position + axis * halfLength;

            var net = NetManager.instance;
            var roads = net.m_segments.m_buffer;
            Vector3 street, tangent;
            roads[primary].GetClosestPositionAndDirection(frontFace,out street,out tangent);
            Vector3 frontDelta = street - frontFace;
            // Include genuine primary frontages on extended lots. The opposite road still must touch the lot.
            if (Vector3.Dot(frontDelta,axis) > 3f || Mathf.Abs(frontDelta.y) > MaxGradeDifference) return false;
            if (Mathf.Abs(Vector3.Dot(tangent,axis)) > .6f) return false;
            front.Segment = primary;
            front.Curb = CurbAt(street,frontFace,roads[primary].Info.m_halfWidth);

            float range = 78f + Mathf.Min(building.Width * 4f,32f);
            int left = Grid(backFace.x-range), right = Grid(backFace.x+range);
            int bottom = Grid(backFace.z-range), top = Grid(backFace.z+range);
            float best = ContactTolerance * ContactTolerance;
            for (int z = bottom; z <= top; z++)
                for (int x = left; x <= right; x++)
                {
                    ushort id = net.m_segmentGrid[z * 270 + x];
                    for (int traversed = 0; id != 0 && id < roads.Length && traversed < roads.Length; traversed++)
                    {
                        ushort next = roads[id].m_nextGridSegment;
                        if (id != primary && Street(id,ignoreClosed))
                        {
                            roads[id].GetClosestPositionAndDirection(backFace,out street,out tangent);
                            Vector3 difference = street - backFace;
                            if (Vector3.Dot(difference,axis) > 0f && Mathf.Abs(difference.y) <= MaxGradeDifference &&
                                Mathf.Abs(Vector3.Dot(tangent,axis)) <= .45f)
                            {
                                Vector3 curb = CurbAt(street,backFace,roads[id].Info.m_halfWidth);
                                Vector3 gap = curb - backFace;
                                float score = gap.sqrMagnitude;
                                if (Vector3.Dot(gap,axis) >= -2f && score < best)
                                {
                                    rear.Segment = id;
                                    rear.Curb = curb;
                                    best = score;
                                }
                            }
                        }
                        id = next;
                    }
                }
            return rear.Segment != 0;
        }

        private static Vector3 CurbAt(Vector3 center, Vector3 lot, float halfWidth)
        {
            Vector3 direction = lot - center;
            direction.y = 0f;
            return center + direction.normalized * halfWidth;
        }

        private static int Grid(float coordinate)
        {
            return Mathf.Clamp(Mathf.FloorToInt(coordinate / 64f + 135f),0,269);
        }

        private static bool TryLane(Frontage frontage, NetInfo.LaneType laneTypes, VehicleInfo.VehicleType vehicleTypes,
            VehicleInfo.VehicleCategory categories, out PathUnit.Position position)
        {
            position = default(PathUnit.Position);
            if (laneTypes == NetInfo.LaneType.None) return false;
            var roads = NetManager.instance.m_segments.m_buffer;
            Vector3 point;
            uint laneId;
            int lane;
            float offset;
            if (!roads[frontage.Segment].GetClosestLanePosition(frontage.Curb,laneTypes,vehicleTypes,categories,
                    out point,out laneId,out lane,out offset) || lane <= -1 || lane > byte.MaxValue ||
                (point - frontage.Curb).sqrMagnitude > 24f * 24f)
                return false;
            position = new PathUnit.Position
            {
                m_segment = frontage.Segment,
                m_lane = (byte)lane,
                m_offset = (byte)Mathf.Clamp(Mathf.RoundToInt(offset * 255f),0,255)
            };
            return true;
        }
    }
}
