using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Reflection;
using System.Text;
using ColossalFramework.Math;
using HarmonyLib;
using ICities;
using UnityEngine;

namespace DualRoadAccess
{
    public static class ZoneTransit
    {
        private enum Phase : byte { Pending, RoadA, Ground, Backtrack }

        private sealed class Trip
        {
            internal uint Citizen, Original, In, Out, Started;
            internal ushort Goal;
            internal ZoneGround.Passage Span;
            internal bool Reverse;
            internal Phase Stage;
            internal Vector3 Destination;
            internal Vector3 Entry { get { return Reverse?Span.AnchorB:Span.AnchorA; } }
            internal Vector3 Exit { get { return Reverse?Span.AnchorA:Span.AnchorB; } }
            internal ushort RoadA { get { return Reverse?Span.LaneB.m_segment:Span.LaneA.m_segment; } }
            internal ushort RoadB { get { return Reverse?Span.LaneA.m_segment:Span.LaneB.m_segment; } }
        }

        private sealed class Trace
        {
            internal ushort RoadA,RoadB;
            internal bool Entered, Crossed, Returned;
            internal uint Citizen, ExitLane;
            internal float Metres;
            internal Vector3 Point;
        }

        private static readonly Dictionary<ushort,Trip> active=new Dictionary<ushort,Trip>();
        private static readonly Dictionary<ushort,Trace> examples=new Dictionary<ushort,Trace>();
        internal static byte[] PendingData;
        private static MethodInfo find;

        internal static void Install(Harmony h,MethodInfo start)
        {
            find=start;
            h.Patch(start,null,Hook("Consider"),null,null);
            h.Patch(typeof(ZoneBlock).GetMethod("SetZone"),null,
                new HarmonyMethod(typeof(ZoneGround).GetMethod("PaintChanged",BindingFlags.NonPublic|BindingFlags.Static)),null,null);
            var outer=typeof(HumanAI).GetMethod("SimulationStep",new[]{typeof(ushort),typeof(CitizenInstance).MakeByRefType(),typeof(Vector3)});
            var hidden=BindingFlags.Instance|BindingFlags.NonPublic;
            h.Patch(outer,Hook("Step"),null,null,null);
            h.Patch(typeof(HumanAI).GetMethod("GetBuildingTargetPosition",hidden),Hook("Target"),null,null,null);
            h.Patch(typeof(HumanAI).GetMethod("ArriveAtTarget",hidden),Hook("Arrival"),null,null,null);
            h.Patch(typeof(CitizenManager).GetMethod("ReleaseCitizenInstance"),Hook("ForgetCitizen"),null,null,null);
        }

        private static HarmonyMethod Hook(string name)
        {
            return new HarmonyMethod(typeof(ZoneTransit).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic));
        }

        private static bool FindStreet(Vector3 point,out PathUnit.Position pos)
        {
            return PathManager.FindPathPosition(point,ItemClass.Service.Road,NetInfo.LaneType.Pedestrian,
                VehicleInfo.VehicleType.None,VehicleInfo.VehicleCategory.None,false,false,32f,false,true,out pos);
        }

        private static bool NewPath(PathUnit.Position a,PathUnit.Position b,out uint id)
        {
            var sim=SimulationManager.instance;
            return PathManager.instance.CreatePath(out id,ref sim.m_randomizer,sim.m_currentBuildIndex,a,b,
                NetInfo.LaneType.Pedestrian,VehicleInfo.VehicleType.None,VehicleInfo.VehicleCategory.None,20000f);
        }

        private static void Consider(ushort __0,ref CitizenInstance __1,Vector3 __2,Vector3 __3,VehicleInfo __4,bool __result)
        {
            if (!DualRoadAccessSettings.ThroughZonesEnabled) return;
            if (!Loading.CityLoaded || !__result || __0==0 || __1.m_citizen==0 || __1.m_path==0 || __4!=null ||
                __1.Info==null || !(__1.Info.m_citizenAI is ResidentAI) || active.Count>=128 ||
                (__1.m_flags & (CitizenInstance.Flags.Underground|CitizenInstance.Flags.Transition|CitizenInstance.Flags.OnTour|
                    CitizenInstance.Flags.RidingBicycle|CitizenInstance.Flags.Panicking))!=0) return;
            Drop(__0);
            if ((__3-__2).sqrMagnitude>230f*230f) return;
            bool reverse;
            ZoneGround.Passage option=ZoneGround.Find(__2,__3,out reverse);
            if (option==null) return;
            PathUnit.Position from,to;
            if (!FindStreet(__2,out from) || !FindStreet(__3,out to)) return;

            PathUnit.Position entrance=reverse?option.LaneB:option.LaneA;
            PathUnit.Position exit=reverse?option.LaneA:option.LaneB;
            if (from.m_segment!=entrance.m_segment || to.m_segment!=exit.m_segment)
                return;

            uint inside,outside;
            if (!NewPath(from,entrance,out inside)) return;
            if (!NewPath(exit,to,out outside))
            { Release(inside); return; }
            active[__0]=new Trip{Citizen=__1.m_citizen,Goal=__1.m_targetBuilding,Original=__1.m_path,
                Span=option,Reverse=reverse,Stage=Phase.Pending,Destination=__3,In=inside,Out=outside,
                Started=SimulationManager.instance.m_currentFrameIndex};
        }

        private static bool Step(ushort __0,ref CitizenInstance __1)
        {
            if (!Loading.CityLoaded) return true;
            if (PendingData!=null) Restore();
            Trip t;
            if (!active.TryGetValue(__0,out t))
            {
                ConfirmOnOtherRoad(__0,ref __1);
                return true;
            }
            if (__1.m_citizen!=t.Citizen || __1.m_targetBuilding!=t.Goal ||
                (__1.m_flags & (CitizenInstance.Flags.Character|CitizenInstance.Flags.WaitingPath))==0)
            { Drop(__0);return true; }
            if (t.Stage==Phase.Pending)
            {
                if (__1.m_path!=t.Original) { Drop(__0);return true; }
                byte initial=Status(t.Original), first=Status(t.In), last=Status(t.Out);
                if (Failed(first)||Failed(last)||SimulationManager.instance.m_currentFrameIndex-t.Started>48)
                { Drop(__0);return true; }
                if (!(Ready(first)&&Ready(last)&&(Ready(initial)||Failed(initial)))) return false;
                var paths=PathManager.instance.m_pathUnits.m_buffer;
                float via=paths[t.In].m_length+t.Span.Length+paths[t.Out].m_length;
                if (Ready(initial)&&via+11f>=paths[t.Original].m_length)
                { Drop(__0);return true; }
                Release(__1.m_path);
                __1.m_path=t.In;
                t.In=0;
                t.Stage=Phase.RoadA;
                t.Started=SimulationManager.instance.m_currentFrameIndex;
                if (examples.Count>=192) examples.Clear();
                examples[__0]=new Trace{RoadA=t.RoadA,RoadB=t.RoadB,Citizen=t.Citizen,Point=__1.GetLastFramePosition()};
                return true;
            }
            if ((__1.m_flags & CitizenInstance.Flags.Character)==0) return true;
            Vector3 point=__1.GetLastFramePosition();
            if (t.Stage==Phase.RoadA)
            {
                if ((point-t.Entry).sqrMagnitude<=2.56f)
                {
                    if (!ZoneGround.StillSafe(t.Span)) { ResumeVanilla(__0,ref __1,t,point);return true; }
                    Release(__1.m_path);
                    __1.m_path=0;
                    __1.m_flags &= ~(CitizenInstance.Flags.OnPath|CitizenInstance.Flags.WaitingPath|CitizenInstance.Flags.AtTarget);
                    t.Stage=Phase.Ground;
                    t.Started=SimulationManager.instance.m_currentFrameIndex;
                    Trace trace=GetTrace(__0,t);
                    trace.Entered=true;
                    trace.Point=point;
                    Aim(ref __1,t.Exit);
                }
                else if (SimulationManager.instance.m_currentFrameIndex-t.Started>1800)
                    ResumeVanilla(__0,ref __1,t,point);
                return true;
            }
            if (t.Stage==Phase.Backtrack)
            {
                if ((point-t.Entry).sqrMagnitude<=2.56f) ResumeVanilla(__0,ref __1,t,point);
                else Aim(ref __1,t.Entry);
                return true;
            }

            Trace crossing=GetTrace(__0,t);
            crossing.Entered=true;
            Vector3 direction=t.Exit-t.Entry;
            direction.y=0;
            crossing.Metres=Mathf.Max(crossing.Metres,Mathf.Clamp(Vector3.Dot(point-t.Entry,direction.normalized),0f,t.Span.Length));
            crossing.Point=point;
            if ((point-t.Exit).sqrMagnitude<=1.21f)
            {
                crossing.Crossed=true;
                crossing.ExitLane=PathManager.GetLaneID(t.Reverse?t.Span.LaneA:t.Span.LaneB);
                uint exit=t.Out;
                t.Out=0;
                Drop(__0);
                __1.m_path=exit;
                __1.m_pathPositionIndex=byte.MaxValue;
                __1.m_flags=(__1.m_flags & ~CitizenInstance.Flags.TargetFlags) | CitizenInstance.Flags.WaitingPath;
                Aim(ref __1,point);
                return true;
            }
            if (((SimulationManager.instance.m_currentFrameIndex+t.Citizen)&63)==0 && !ZoneGround.StillSafe(t.Span))
                t.Stage=Phase.Backtrack;
            Aim(ref __1,t.Stage==Phase.Backtrack?t.Entry:t.Exit);
            return true;
        }

        private static Trace GetTrace(ushort id,Trip t)
        {
            Trace row;
            if (!examples.TryGetValue(id,out row))
            { row=new Trace{RoadA=t.RoadA,RoadB=t.RoadB,Citizen=t.Citizen};examples[id]=row; }
            return row;
        }

        private static void ConfirmOnOtherRoad(ushort id,ref CitizenInstance data)
        {
            Trace trace;
            if (!examples.TryGetValue(id,out trace)||!trace.Crossed||trace.Returned||trace.ExitLane==0||
                data.m_citizen!=trace.Citizen||(data.m_flags&(CitizenInstance.Flags.Character|
                    CitizenInstance.Flags.WaitingPath|CitizenInstance.Flags.RidingBicycle))!=CitizenInstance.Flags.Character)
                return;
            var net=NetManager.instance;
            var lane=net.m_lanes.m_buffer[trace.ExitLane];
            if (lane.m_segment!=trace.RoadB) return;
            Vector3 where=data.GetLastFramePosition(),sidewalk;
            float offset;
            lane.GetClosestPosition(where,out sidewalk,out offset);
            trace.Returned=(where-sidewalk).sqrMagnitude<=4.41f;
        }

        private static void Aim(ref CitizenInstance data,Vector3 p)
        {
            data.m_targetPos=new Vector4(p.x,p.y,p.z,1f);
            data.m_targetDir=Vector2.zero;
        }

        private static bool Target(ushort __0,ref CitizenInstance __1)
        {
            Trip t;
            if (!active.TryGetValue(__0,out t)||t.Stage==Phase.Pending) return true;
            Aim(ref __1,t.Stage==Phase.Ground?t.Exit:t.Entry);
            return false;
        }

        private static bool Arrival(ushort __0,ref bool __result)
        {
            Trip t;
            if (!active.TryGetValue(__0,out t)||t.Stage==Phase.Pending) return true;
            __result=true;
            return false;
        }

        private static void ResumeVanilla(ushort id,ref CitizenInstance data,Trip t,Vector3 current)
        {
            Drop(id);
            object[] arguments={id,data,current,t.Destination,null,false,false};
            if ((bool)find.Invoke(data.Info.m_citizenAI,arguments))
            {
                data=(CitizenInstance)arguments[1];
                // The replacement starts on ordinary native streets, with no recursion into this trip.
                Drop(id);
            }
        }

        private static byte Status(uint path)
        { return path==0 ? PathUnit.FLAG_FAILED : PathManager.instance.m_pathUnits.m_buffer[path].m_pathFindFlags; }
        private static bool Ready(byte status) { return (status&PathUnit.FLAG_READY)!=0; }
        private static bool Failed(byte status) { return (status&PathUnit.FLAG_FAILED)!=0; }
        private static void Release(uint path) { if (path!=0) PathManager.instance.ReleasePath(path); }
        private static void ForgetCitizen(ushort __0) { Drop(__0); }
        private static void Drop(ushort id)
        {
            Trip t;
            if (!active.TryGetValue(id,out t)) return;
            active.Remove(id);
            Release(t.In);
            Release(t.Out);
        }

        internal static void Clear()
        {
            active.Clear();
            examples.Clear();
            PendingData=null;
        }

        public static string Read(ushort id)
        {
            Trace t;
            if (!examples.TryGetValue(id,out t)) return "{\"ok\":true,\"selected\":false}";
            var ci=CultureInfo.InvariantCulture;
            return "{\"ok\":true,\"selected\":true,\"inside\":"+(t.Entered?"true":"false")+
                ",\"crossed\":"+(t.Crossed?"true":"false")+",\"onRoadB\":"+(t.Returned?"true":"false")+",\"roadA\":"+t.RoadA+",\"roadB\":"+t.RoadB+
                ",\"metres\":"+t.Metres.ToString("0.###",ci)+",\"x\":"+t.Point.x.ToString("0.###",ci)+
                ",\"z\":"+t.Point.z.ToString("0.###",ci)+"}";
        }

        internal static byte[] Save()
        {
            using (var stream=new MemoryStream())
            using (var writer=new BinaryWriter(stream))
            {
                foreach (var pair in active)
                {
                    Trip t=pair.Value;
                    if (t.Stage==Phase.Pending)continue;
                    writer.Write(pair.Key);writer.Write(t.Citizen);writer.Write(t.Goal);
                    writer.Write(t.Span.A.Id);writer.Write(t.Span.B.Id);writer.Write(t.Reverse);writer.Write((byte)t.Stage);
                    writer.Write(t.Destination.x);writer.Write(t.Destination.y);writer.Write(t.Destination.z);
                }
                writer.Flush();
                return stream.ToArray();
            }
        }

        private static void Restore()
        {
            byte[] pending=PendingData;
            PendingData=null;
            var pool=CitizenManager.instance.m_instances.m_buffer;
            if (pending.Length==0) return;
            using (var stream=new MemoryStream(pending,false))
            using (var reader=new BinaryReader(stream))
                for (int index=0;index<128&&stream.Length-stream.Position>=26;index++)
                {
                    ushort id=reader.ReadUInt16();uint citizen=reader.ReadUInt32();ushort goal=reader.ReadUInt16();
                    ushort a=reader.ReadUInt16(),b=reader.ReadUInt16();
                    bool reverse=reader.ReadBoolean(); Phase phase=(Phase)reader.ReadByte();
                    var end=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                    if(id==0||id>=pool.Length||pool[id].m_citizen!=citizen||pool[id].m_targetBuilding!=goal)continue;
                    var span=ZoneGround.ByNodes(a,b);
                    PathUnit.Position destination;
                    uint exit;
                    if (span==null||!ZoneGround.StillSafe(span)||!FindStreet(end,out destination)||
                        !NewPath(reverse?span.LaneA:span.LaneB,destination,out exit))
                    {
                        ResumeVanilla(id,ref pool[id],new Trip{Destination=end},pool[id].GetLastFramePosition());
                        continue;
                    }
                    active[id]=new Trip{Citizen=citizen,Goal=goal,Span=span,Reverse=reverse,Stage=phase,Destination=end,Out=exit,
                        Started=SimulationManager.instance.m_currentFrameIndex};
                }
        }

        public static bool StartTestTrip(ushort id,Vector3 origin,Vector3 destination)
        {
            var pool=CitizenManager.instance.m_instances.m_buffer;
            object[] parameters={id,pool[id],origin,destination,null,false,false};
            bool ok=(bool)find.Invoke(pool[id].Info.m_citizenAI,parameters);
            pool[id]=(CitizenInstance)parameters[1];
            return ok && active.ContainsKey(id);
        }
    }

    public sealed class ZoneGroundSave : SerializableDataExtensionBase
    {
        private const string Key="sunwood.zone-ground-trips.v1";
        public override void OnSaveData() { serializableDataManager.SaveData(Key,ZoneTransit.Save()); }
        public override void OnLoadData() { ZoneTransit.PendingData=serializableDataManager.LoadData(Key); }
    }
}
