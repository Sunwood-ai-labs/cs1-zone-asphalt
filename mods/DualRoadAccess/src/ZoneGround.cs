using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ColossalFramework.Math;
using UnityEngine;

namespace DualRoadAccess
{
    public static class ZoneGround
    {
        internal sealed class Junction
        {
            internal ushort Id;
            internal Vector3 Point;
            internal Vector2 Along;
            internal float RoadWidth;
        }

        internal sealed class Passage
        {
            internal Junction A, B;
            internal float Length;
            internal Vector3 AnchorA, AnchorB;
            internal PathUnit.Position LaneA, LaneB;
            internal int Painted, Samples;

        }

        private const float MaxSpan = 142f;
        private const float MinSpan = 36f;
        private const float BinSize = 64f;
        private const uint EightColumns = 0x20000000u;

        private const float EdgeClearance=1.3f;
        private static List<Passage> indexed;
        private static int indexedGridWidth;
        private static uint scanAfter;

        public static string Survey()
        {
            int total;
            indexed=Scan(512,EdgeClearance,out total);
            indexedGridWidth=ZoneManager.instance.m_zoneGrid.Length;
            scanAfter=0;
            var result=new StringBuilder("{\"ok\":true,\"candidates\":").Append(total).Append(",\"passages\":[");
            for (int i=0;i<indexed.Count;i++)
            {
                if (i!=0) result.Append(',');
                Append(result,indexed[i]);
            }
            return result.Append("]}").ToString();
        }

        internal static void Clear()
        {
            indexed=null;
            scanAfter=0;
        }

        internal static void PaintChanged(bool __result)
        {
            if (__result) scanAfter=SimulationManager.instance.m_currentFrameIndex+256;
        }

        internal static Passage Find(Vector3 origin,Vector3 destination,out bool reverse)
        {
            uint frame=SimulationManager.instance.m_currentFrameIndex;
            if (indexed==null || indexedGridWidth!=ZoneManager.instance.m_zoneGrid.Length ||
                (scanAfter!=0 && frame>=scanAfter)) Survey();
            Passage best=null;
            reverse=false;
            float distance=190f;
            foreach (Passage item in indexed)
                for (int side=0;side<2;side++)
                {
                    Vector3 entry=side==0?item.AnchorA:item.AnchorB, exit=side==0?item.AnchorB:item.AnchorA;
                    float here=Vector3.Distance(origin,entry),there=Vector3.Distance(destination,exit);
                    if (here>80f || there>80f || here+there+item.Length>=distance) continue;
                    if (!StillSafe(item)) continue;
                    distance=here+there+item.Length;
                    best=item;
                    reverse=side!=0;
                }
            return best;
        }

        internal static Passage ByNodes(ushort a,ushort b)
        {
            if (indexed==null) Survey();
            return indexed.Find(delegate(Passage p) {return p.A.Id==a && p.B.Id==b;});
        }

        internal static bool StillSafe(Passage p)
        {
            Passage current;
            Junction a,b;
            return TryJunction(p.A.Id,out a) && TryJunction(p.B.Id,out b) && TryPassage(a,b,EdgeClearance,out current) && p.LaneA.m_segment==current.LaneA.m_segment &&
                p.LaneB.m_segment==current.LaneB.m_segment &&
                (p.AnchorA-current.AnchorA).sqrMagnitude<2f && (p.AnchorB-current.AnchorB).sqrMagnitude<2f;
        }

        private static List<Passage> Scan(int limit,float clearance,out int candidateCount)
        {
            var bins=new Dictionary<long,List<Junction>>();
            var all=new List<Junction>();
            var net=NetManager.instance;
            var nodes=net.m_nodes.m_buffer;
            for (int i=1;i<nodes.Length;i++)
            {
                Junction item;
                if (!TryJunction((ushort)i,out item)) continue;
                all.Add(item);
                long key=Key(Bin(item.Point.x),Bin(item.Point.z));
                List<Junction> group;
                if (!bins.TryGetValue(key,out group)) {group=new List<Junction>(); bins.Add(key,group);}
                group.Add(item);
            }
            var possible=new List<Passage>();
            foreach (Junction a in all)
            {
                for (int z=Bin(a.Point.z-MaxSpan);z<=Bin(a.Point.z+MaxSpan);z++)
                    for (int x=Bin(a.Point.x-MaxSpan);x<=Bin(a.Point.x+MaxSpan);x++)
                    {
                        List<Junction> group;
                        if (!bins.TryGetValue(Key(x,z),out group)) continue;
                        foreach (Junction b in group)
                        {
                            Passage item;
                            if (b.Id>a.Id && TryPassage(a,b,clearance,out item)) possible.Add(item);
                        }
                    }
            }
            candidateCount=possible.Count;
            possible.Sort(delegate(Passage a,Passage b)
            {
                int rank=a.Length.CompareTo(b.Length);
                return rank!=0?rank:a.A.Id.CompareTo(b.A.Id);
            });
            if (possible.Count>limit) possible.RemoveRange(limit,possible.Count-limit);
            return possible;
        }

        private static bool TryJunction(ushort id,out Junction info)
        {
            info=null;
            if (id==0) return false;
            var net=NetManager.instance;
            var nodes=net.m_nodes.m_buffer;
            if (id>=nodes.Length || (nodes[id].m_flags & (NetNode.Flags.Created | NetNode.Flags.Deleted))!=NetNode.Flags.Created)
                return false;
            Vector2 tangent=Vector2.zero;
            float width=0f;
            int roads=0;
            var segments=net.m_segments.m_buffer;
            for (int slot=0;slot<8;slot++)
            {
                ushort s=nodes[id].GetSegment(slot);
                if (s==0) continue;
                NetSegment seg=segments[s];
                NetInfo prefab=seg.Info;
                if ((seg.m_flags & (NetSegment.Flags.Created | NetSegment.Flags.Deleted | NetSegment.Flags.Flooded |
                    NetSegment.Flags.Collapsed))!=NetSegment.Flags.Created || prefab==null ||
                    !(prefab.m_netAI is RoadBaseAI) || prefab.m_netAI.IsOverground() ||
                    prefab.m_netAI.IsUnderground() || !prefab.m_hasPedestrianLanes) return false;
                Vector3 d=id==seg.m_startNode?seg.m_startDirection:seg.m_endDirection;
                Vector2 next=new Vector2(d.x,d.z).normalized;
                if (++roads>2 || (roads==2 && Vector2.Dot(tangent,next)>-.82f)) return false;
                if (roads==1) tangent=next;
                width=Mathf.Max(width,prefab.m_halfWidth);
            }
            if (roads==0 || tangent.sqrMagnitude<.9f || width>16f) return false;
            info=new Junction{Id=id,Point=nodes[id].m_position,Along=tangent,RoadWidth=width};
            return true;
        }

        private static bool TryPassage(Junction a,Junction b,float clearance,out Passage passage)
        {
            passage=null;
            if (a.Id==b.Id) return false;
            Vector3 span=b.Point-a.Point;
            Vector2 trace=new Vector2(span.x,span.z);
            float length=trace.magnitude;
            if (length<MinSpan || length>MaxSpan || length-a.RoadWidth-b.RoadWidth<19f ||
                Mathf.Abs(span.y)>Mathf.Min(7f,length*.09f)) return false;
            trace/=length;
            if (Mathf.Abs(Vector2.Dot(trace,a.Along))>.46f || Mathf.Abs(Vector2.Dot(trace,b.Along))>.46f ||
                Mathf.Abs(Vector2.Dot(a.Along,b.Along))<.65f) return false;

            var terrain=TerrainManager.instance;
            var painting=ZoneManager.instance;
            var pool=painting.m_blocks.m_buffer;
            var grid=painting.m_zoneGrid;
            int gridWidth=(int)Math.Sqrt(grid.Length);
            if (gridWidth==0 || gridWidth*gridWidth!=grid.Length) return false;
            Vector3 axis=new Vector3(trace.x,0f,trace.y);
            Vector3 anchorA,anchorB;
            PathUnit.Position laneA,laneB;
            if (!SidewalkAnchor(a,axis,out anchorA,out laneA) ||
                !SidewalkAnchor(b,-axis,out anchorB,out laneB) || laneA.m_segment==laneB.m_segment) return false;
            Vector3 ground=anchorB-anchorA;
            float groundLength=new Vector2(ground.x,ground.z).magnitude;
            int colored=0,samples=0;
            for (float d=5.8f; d<groundLength-5.8f;d+=2f)
            {
                Vector3 p=anchorA+ground*(d/groundLength);
                float h=terrain.SampleDetailHeight(p);
                if (Mathf.Abs(h-p.y)>1.65f || terrain.SampleRawHeightSmoothWithWater(p,false,0f)>h+.42f ||
                    !Painted(p,pool,grid,gridWidth)) return false;
                colored++;
                samples++;
            }
            if (samples<7) return false;
            Vector2 start=new Vector2(anchorA.x,anchorA.z), end=new Vector2(anchorB.x,anchorB.z);
            Vector2 axis2=(end-start).normalized;
            Vector2 n=new Vector2(-axis2.y,axis2.x)*clearance;
            var footprint=new Quad2(start-n,start+n,end+n,end-n);
            float low=Mathf.Min(a.Point.y,b.Point.y)-.6f, high=Mathf.Max(a.Point.y,b.Point.y)+3f;
            if (NetManager.instance.OverlapQuad(footprint,low,high,ItemClass.CollisionType.Terrain,
                    ItemClass.Layer.Default,a.Id,b.Id,0) ||
                BuildingManager.instance.OverlapQuad(footprint,low,high,ItemClass.CollisionType.Terrain,
                    ItemClass.Layer.Default,0,0,0)) return false;
            passage=new Passage{A=a,B=b,AnchorA=anchorA,AnchorB=anchorB,
                LaneA=laneA,LaneB=laneB,Length=(end-start).magnitude,Painted=colored,Samples=samples};
            return true;
        }

        private static bool SidewalkAnchor(Junction junction,Vector3 dir,out Vector3 anchor,out PathUnit.Position position)
        {
            var net=NetManager.instance;
            var node=net.m_nodes.m_buffer[junction.Id];
            Vector3 target=junction.Point+dir*(junction.RoadWidth+.7f);
            float best=float.MaxValue;
            anchor=Vector3.zero;
            position=default(PathUnit.Position);
            for (int i=0;i<8;i++)
            {
                ushort id=node.GetSegment(i);
                if (id==0) continue;
                Vector3 sidewalk;
                uint lane;
                int laneIndex;
                float offset;
                if (!net.m_segments.m_buffer[id].GetClosestLanePosition(target,NetInfo.LaneType.Pedestrian,
                    VehicleInfo.VehicleType.None,VehicleInfo.VehicleCategory.None,out sidewalk,out lane,out laneIndex,out offset))
                    continue;
                Vector3 toward=sidewalk-junction.Point;
                if (Vector3.Dot(toward,dir)<Mathf.Max(1.6f,junction.RoadWidth*.35f)) continue;
                float score=(sidewalk-target).sqrMagnitude;
                if (score>=best) continue;
                best=score;
                anchor=sidewalk;
                position=new PathUnit.Position{m_segment=id,m_lane=(byte)laneIndex,
                    m_offset=(byte)Mathf.Clamp(Mathf.RoundToInt(offset*255f),1,254)};
            }
            return best<64f;
        }

        private static bool Painted(Vector3 p, ZoneBlock[] blocks, ushort[] grid,int size)
        {
            int x0=ZoneBucket(p.x-55f,size),x1=ZoneBucket(p.x+55f,size);
            int z0=ZoneBucket(p.z-55f,size),z1=ZoneBucket(p.z+55f,size);
            for (int z=z0;z<=z1;z++)
                for (int x=x0;x<=x1;x++)
                {
                    ushort id=grid[z*size+x];
                    for (int visit=0;id!=0 && id<blocks.Length && visit<blocks.Length;visit++)
                    {
                        ZoneBlock block=blocks[id];
                        id=block.m_nextGridBlock;
                        if ((block.m_flags&3u)!=1u) continue;
                        Vector3 delta=p-block.m_position;
                        if (Mathf.Abs(delta.y)>5f) continue;
                        float cos=Mathf.Cos(block.m_angle),sin=Mathf.Sin(block.m_angle);
                        int col=Mathf.FloorToInt((delta.x*cos+delta.z*sin)/8f+4f);
                        int row=Mathf.FloorToInt((delta.x*sin-delta.z*cos)/8f+4f);
                        if (row<0 || row>=block.RowCount || col<0 || col>=((block.m_flags&EightColumns)!=0?8:4)) continue;
                        ulong bit=1UL<<(8*row+col);
                        if ((block.m_valid & ~(block.m_shared|block.m_occupied1|block.m_occupied2)&bit)==0) continue;
                        ItemClass.Zone zone=block.GetZone(col,row);
                        if (zone!=ItemClass.Zone.Unzoned && zone!=ItemClass.Zone.Distant && zone!=ItemClass.Zone.None)
                            return true;
                    }
                }
            return false;
        }

        private static int Bin(float m) { return Mathf.FloorToInt(m/BinSize); }
        private static long Key(int x,int z) { return ((long)x<<32)|(uint)z; }
        private static int ZoneBucket(float m,int size) { return Mathf.Clamp((int)(m/64f+size/2f),0,size-1); }

        private static void Append(StringBuilder json,Passage p)
        {
            float x=(p.A.Point.x+p.B.Point.x)*.5f,z=(p.A.Point.z+p.B.Point.z)*.5f;
            json.Append("{\"ok\":true,\"first\":").Append(p.A.Id).Append(",\"last\":").Append(p.B.Id)
                .Append(",\"roadA\":").Append(p.LaneA.m_segment).Append(",\"roadB\":").Append(p.LaneB.m_segment)
                .Append(",\"laneA\":").Append(p.LaneA.m_lane).Append(",\"laneB\":").Append(p.LaneB.m_lane)
                .Append(",\"offsetA\":").Append(p.LaneA.m_offset).Append(",\"offsetB\":").Append(p.LaneB.m_offset)
                .Append(",\"x\":").Append(x.ToString("0.###",CultureInfo.InvariantCulture))
                .Append(",\"z\":").Append(z.ToString("0.###",CultureInfo.InvariantCulture))
                .Append(",\"length\":").Append(p.Length.ToString("0.###",CultureInfo.InvariantCulture))
                .Append(",\"zonedSamples\":").Append(p.Painted).Append(",\"samples\":").Append(p.Samples).Append('}');
        }
    }
}
