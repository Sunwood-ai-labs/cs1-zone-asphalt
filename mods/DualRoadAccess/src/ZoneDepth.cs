using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;
using ICities;
using UnityEngine;

namespace DualRoadAccess
{
    internal static class ZoneDepth
    {
        private const string PatchId = "sunwood.cs1.dual-road-access.zone-depth";
        private const string SettingsFile = "DualRoadAccess";
        private const int DefaultDepthMetres = 32;
        private const int NativeBlockDistance = 16;
        private const int RecordVersion = 2;
        private const int MaxRecords = 49151;
        private const float PositionTolerance = .25f;

        private static readonly SavedInt savedDepth = new SavedInt("ZoneDepthMetres", SettingsFile, DefaultDepthMetres, true);
        private static readonly Dictionary<ushort, Extension> byBlock = new Dictionary<ushort, Extension>();
        private static readonly Dictionary<ushort, List<ushort>> bySource = new Dictionary<ushort, List<ushort>>();
        private static Harmony patch;
        private static byte[] pending;
        private static bool loaded;
        private static bool releasing;
        private static bool creatingExtension;
        [ThreadStatic]
        private static int activeDepth = DefaultDepthMetres;

        private sealed class Extension
        {
            internal ushort Street;
            internal ushort Source;
            internal ushort Block;
            internal int OffsetMetres;
            internal Vector3 Across;
            internal Vector3 Along;
        }

        private sealed class SavedExtension
        {
            internal ushort Street;
            internal ushort Source;
            internal ushort Block;
            internal int OffsetMetres;
            internal uint SourceBuildIndex;
            internal uint BlockBuildIndex;
            internal ulong Valid;
            internal ulong Shared;
            internal ulong Occupied1;
            internal ulong Occupied2;
            internal ulong Zone1;
            internal ulong Zone2;
            internal uint Flags;
            internal Vector3 Position;
            internal float Angle;
            internal byte RowCount;
        }

        internal static int ConfiguredDepth
        {
            get { return NormalizeDepth(savedDepth.value); }
        }

        internal static int ActiveDepth
        {
            get { return activeDepth; }
        }

        internal static bool IsLoaded
        {
            get { return loaded; }
        }

        internal static void ConfigureDepth(int metres)
        {
            savedDepth.value = NormalizeDepth(metres);
        }

        internal static void SetDepth(int metres)
        {
            ConfigureDepth(metres);
        }

        internal static void Init()
        {
            if (loaded || ZoneManager.instance == null) return;
            loaded = true;
            activeDepth = ConfiguredDepth;
            try
            {
                List<SavedExtension> saved = ReadPending();
                if (activeDepth > DefaultDepthMetres || (saved != null && saved.Count > 0)) Install();
                if (saved != null)
                    foreach (SavedExtension item in saved) Restore(item);
                EnsureDepth(activeDepth);
                Debug.Log("[DualRoadAccess] Zoning depth " + activeDepth + " m, extended blocks " + byBlock.Count + ".");
            }
            catch
            {
                Shutdown();
                throw;
            }
            finally
            {
                pending = null;
            }
        }

        internal static void OnLevelLoaded()
        {
            Init();
        }

        internal static void Shutdown()
        {
            if (patch != null) patch.UnpatchAll(PatchId);
            patch = null;
            loaded = false;
            releasing = false;
            byBlock.Clear();
            bySource.Clear();
            activeDepth = DefaultDepthMetres;
        }

        internal static void OnLevelUnloading()
        {
            Shutdown();
        }

        internal static void Load(byte[] data)
        {
            pending = data;
        }

        internal static byte[] Save()
        {
            if (ZoneManager.instance == null) return pending;
            var pool = ZoneManager.instance.m_blocks.m_buffer;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(RecordVersion);
                writer.Write(activeDepth);
                var records = new List<Extension>();
                foreach (Extension item in byBlock.Values)
                    if (item.Block != 0 && item.Block < pool.Length && item.Source != 0 && item.Source < pool.Length)
                        records.Add(item);
                records.Sort(delegate(Extension left, Extension right) { return left.Block.CompareTo(right.Block); });
                writer.Write(records.Count);
                foreach (Extension item in records)
                {
                    if (item.Block == 0 || item.Block >= pool.Length || item.Source == 0 || item.Source >= pool.Length) continue;
                    ZoneBlock source = pool[item.Source];
                    ZoneBlock block = pool[item.Block];
                    writer.Write(item.Street);
                    writer.Write(item.Source);
                    writer.Write(item.Block);
                    writer.Write(item.OffsetMetres);
                    writer.Write(source.m_buildIndex);
                    writer.Write(block.m_buildIndex);
                    writer.Write(block.m_valid);
                    writer.Write(block.m_shared);
                    writer.Write(block.m_occupied1);
                    writer.Write(block.m_occupied2);
                    writer.Write(block.m_zone1);
                    writer.Write(block.m_zone2);
                    writer.Write(block.m_flags);
                    writer.Write(block.m_position.x);
                    writer.Write(block.m_position.y);
                    writer.Write(block.m_position.z);
                    writer.Write(block.m_angle);
                    writer.Write(block.RowCount);
                }
                writer.Flush();
                return stream.ToArray();
            }
        }

        internal static bool TryGetRoadAccess(Vector3 point, out ushort street)
        {
            street = 0;
            if (!loaded || byBlock.Count == 0) return false;
            var pool = ZoneManager.instance.m_blocks.m_buffer;
            float best = float.PositiveInfinity;
            foreach (Extension item in byBlock.Values)
            {
                if (item.Block == 0 || item.Block >= pool.Length || !Created(pool[item.Block])) continue;
                if (!LiveStreet(item.Street)) continue;
                float distance;
                if (!ContainsCell(pool[item.Block], point, out distance) || distance >= best) continue;
                best = distance;
                street = item.Street;
            }
            return street != 0;
        }

        internal static bool IsExtendedBlock(ushort block)
        {
            return byBlock.ContainsKey(block);
        }

        internal static int ExtendedBlockCount
        {
            get { return byBlock.Count; }
        }

        internal static void AddTo(UIHelperBase helper)
        {
            if (helper == null) return;
            string[] choices = { "32 m", "64 m", "96 m" };
            int selected = ConfiguredDepth == 64 ? 1 : ConfiguredDepth == 96 ? 2 : 0;
            helper.AddDropdown("Zoning depth", choices, selected, delegate(int index)
            {
                ConfigureDepth(index == 2 ? 96 : index == 1 ? 64 : 32);
            });
        }

        private static int NormalizeDepth(int metres)
        {
            if (metres >= 96) return 96;
            if (metres >= 64) return 64;
            return DefaultDepthMetres;
        }

        private static List<SavedExtension> ReadPending()
        {
            if (pending == null || pending.Length == 0) return null;
            var result = new List<SavedExtension>();
            using (var stream = new MemoryStream(pending, false))
            using (var reader = new BinaryReader(stream))
            {
                int version = reader.ReadInt32();
                reader.ReadInt32();
                int count = reader.ReadInt32();
                if (version != RecordVersion || count < 0 || count > MaxRecords)
                    throw new InvalidDataException("Unrecognized Dual Road Access zoning-depth data.");
                for (int i = 0; i < count; i++)
                {
                    var item = new SavedExtension
                    {
                        Street = reader.ReadUInt16(),
                        Source = reader.ReadUInt16(),
                        Block = reader.ReadUInt16(),
                        OffsetMetres = reader.ReadInt32(),
                        SourceBuildIndex = reader.ReadUInt32(),
                        BlockBuildIndex = reader.ReadUInt32(),
                        Valid = reader.ReadUInt64(),
                        Shared = reader.ReadUInt64(),
                        Occupied1 = reader.ReadUInt64(),
                        Occupied2 = reader.ReadUInt64(),
                        Zone1 = reader.ReadUInt64(),
                        Zone2 = reader.ReadUInt64(),
                        Flags = reader.ReadUInt32(),
                        Position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
                        Angle = reader.ReadSingle(),
                        RowCount = reader.ReadByte()
                    };
                    if ((item.OffsetMetres == 32 || item.OffsetMetres == 64) && item.Street != 0 && item.Source != 0 && item.Block != 0)
                        result.Add(item);
                }
                if (stream.Position != stream.Length) throw new InvalidDataException("Trailing zoning-depth data.");
            }
            return result;
        }

        private static void Restore(SavedExtension item)
        {
            var manager = ZoneManager.instance;
            var pool = manager.m_blocks.m_buffer;
            if (!LiveStreet(item.Street) || item.Source >= pool.Length || !Created(pool[item.Source]) ||
                pool[item.Source].m_segment != item.Street || pool[item.Source].m_buildIndex != item.SourceBuildIndex) return;
            if (item.Block < pool.Length && Created(pool[item.Block]) && Matches(pool[item.Block], item))
            {
                Register(item.Street, item.Source, item.Block, item.OffsetMetres);
                return;
            }
            ushort id;
            if (!Create(manager, item.Street, item.Source, item.OffsetMetres, out id)) return;
            ZoneBlock block = pool[id];
            block.m_valid = item.Valid;
            block.m_shared = item.Shared;
            block.m_occupied1 = item.Occupied1;
            block.m_occupied2 = item.Occupied2;
            block.m_zone1 = item.Zone1;
            block.m_zone2 = item.Zone2;
            pool[id] = block;
            Register(item.Street, item.Source, id, item.OffsetMetres);
            pool[id].RefreshZoning(id);
        }

        private static void EnsureDepth(int depth)
        {
            if (depth < 64 || ZoneManager.instance == null) return;
            ushort[] candidates = Candidates();
            for (int i = 0; i < candidates.Length; i++) EnsureExtension(candidates[i], 32);
            if (depth < 96) return;
            for (int i = 0; i < candidates.Length; i++) EnsureExtension(candidates[i], 64);
        }

        private static void EnsureExtension(ushort sourceId, int offset)
        {
            if (HasSourceOffset(sourceId, offset)) return;
            var pool = ZoneManager.instance.m_blocks.m_buffer;
            if (sourceId == 0 || sourceId >= pool.Length || !Created(pool[sourceId])) return;
            ushort street = pool[sourceId].m_segment;
            if (!LiveStreet(street)) return;
            ushort id;
            if (!Create(ZoneManager.instance, street, sourceId, offset, out id)) return;
            Register(street, sourceId, id, offset);
        }

        private static bool Create(ZoneManager manager, ushort street, ushort sourceId, int offset, out ushort id)
        {
            id = 0;
            var pool = manager.m_blocks.m_buffer;
            if (sourceId == 0 || sourceId >= pool.Length || !Created(pool[sourceId]) ||
                offset != 32 && offset != 64 || manager.m_blockCount >= pool.Length - 1) return false;
            ZoneBlock source = pool[sourceId];
            Vector3 across = Across(source);
            var simulation = SimulationManager.instance;
            if (simulation == null) return false;
            creatingExtension = true;
            try
            {
                if (!manager.CreateBlock(out id, ref simulation.m_randomizer, street,
                    source.m_position + across * offset, source.m_angle, source.RowCount, NativeBlockDistance,
                    simulation.m_currentBuildIndex++)) return false;
            }
            finally { creatingExtension = false; }
            pool = manager.m_blocks.m_buffer;
            pool[id].CalculateBlock1(id);
            pool[id].CalculateBlock2(id);
            pool[id].CalculateBlock3(id);
            if (!HasUsableCells(pool[id]))
            {
                manager.ReleaseBlock(id);
                id = 0;
                return false;
            }
            pool[id].RefreshZoning(id);
            return true;
        }

        private static void Register(ushort street, ushort source, ushort block, int offset)
        {
            if (byBlock.ContainsKey(block)) return;
            var sourceBlock = ZoneManager.instance.m_blocks.m_buffer[source];
            var extension = new Extension
            {
                Street = street,
                Source = source,
                Block = block,
                OffsetMetres = offset,
                Across = Across(sourceBlock),
                Along = Along(sourceBlock)
            };
            byBlock.Add(block, extension);
            List<ushort> children;
            if (!bySource.TryGetValue(source, out children))
            {
                children = new List<ushort>();
                bySource.Add(source, children);
            }
            if (!children.Contains(block)) children.Add(block);
        }

        private static bool HasSourceOffset(ushort source, int offset)
        {
            List<ushort> children;
            if (!bySource.TryGetValue(source, out children)) return false;
            var pool = ZoneManager.instance.m_blocks.m_buffer;
            for (int i = 0; i < children.Count; i++)
            {
                Extension item;
                if (byBlock.TryGetValue(children[i], out item) && item.OffsetMetres == offset &&
                    item.Block < pool.Length && Created(pool[item.Block])) return true;
            }
            return false;
        }

        private static void Install()
        {
            if (patch != null) return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            MethodInfo access = typeof(CommonBuildingAI).GetMethod("FindRoadAccess", flags, null,
                new[] { typeof(Vector3), typeof(ushort).MakeByRefType() }, null);
            MethodInfo release = typeof(ZoneManager).GetMethod("ReleaseBlock", flags, null, new[] { typeof(ushort) }, null);
            MethodInfo create = typeof(ZoneManager).GetMethod("CreateBlock", flags, null, new[]
            {
                typeof(ushort).MakeByRefType(), typeof(ColossalFramework.Math.Randomizer).MakeByRefType(),
                typeof(ushort), typeof(Vector3), typeof(float), typeof(int), typeof(int), typeof(uint)
            }, null);
            if (access == null || release == null || create == null)
                throw new MissingMethodException("Cities: Skylines zoning access API");
            var harmony = new Harmony(PatchId);
            try
            {
                harmony.Patch(access, null, Hook("RoadAccess"), null, null);
                harmony.Patch(release, Hook("ReleaseBlock"), null, null, null);
                harmony.Patch(create, null, Hook("AfterCreateBlock"), null, null);
                patch = harmony;
            }
            catch
            {
                harmony.UnpatchAll(PatchId);
                throw;
            }
        }

        private static HarmonyMethod Hook(string name)
        {
            return new HarmonyMethod(typeof(ZoneDepth).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic));
        }

        private static void RoadAccess(Vector3 __0, ref ushort __1, ref bool __result)
        {
            if (__result || !TryGetRoadAccess(__0, out __1)) return;
            __result = true;
        }

        private static void AfterCreateBlock(bool __result, ref ushort __0)
        {
            if (!__result || !loaded || creatingExtension || activeDepth <= DefaultDepthMetres || __0 == 0) return;
            ushort source = __0;
            uint buildIndex = ZoneManager.instance.m_blocks.m_buffer[source].m_buildIndex;
            SimulationManager.instance.AddAction(() =>
            {
                var pool = ZoneManager.instance.m_blocks.m_buffer;
                if (!loaded || !Created(pool[source]) || pool[source].m_buildIndex != buildIndex) return;
                if (activeDepth >= 64) EnsureExtension(source, 32);
                if (activeDepth >= 96) EnsureExtension(source, 64);
            });
        }

        private static void ReleaseBlock(ushort __0)
        {
            if (releasing) return;
            Extension extension;
            if (byBlock.TryGetValue(__0, out extension))
            {
                Remove(extension);
                return;
            }
            List<ushort> children;
            if (!bySource.TryGetValue(__0, out children)) return;
            var ids = children.ToArray();
            bySource.Remove(__0);
            releasing = true;
            try
            {
                for (int i = 0; i < ids.Length; i++)
                {
                    Extension child;
                    if (!byBlock.TryGetValue(ids[i], out child)) continue;
                    Remove(child);
                    if (child.Block != __0 && child.Block < ZoneManager.instance.m_blocks.m_buffer.Length &&
                        Created(ZoneManager.instance.m_blocks.m_buffer[child.Block])) ZoneManager.instance.ReleaseBlock(child.Block);
                }
            }
            finally { releasing = false; }
        }

        private static void Remove(Extension extension)
        {
            byBlock.Remove(extension.Block);
            List<ushort> children;
            if (!bySource.TryGetValue(extension.Source, out children)) return;
            children.Remove(extension.Block);
            if (children.Count == 0) bySource.Remove(extension.Source);
        }

        private static ushort[] Candidates()
        {
            var result = new HashSet<ushort>();
            var roads = NetManager.instance.m_segments.m_buffer;
            var pool = ZoneManager.instance.m_blocks.m_buffer;
            for (int i = 1; i < roads.Length; i++)
            {
                ushort street = (ushort)i;
                if (!LiveStreet(street)) continue;
                NetSegment road = roads[i];
                AddCandidate(result, road.m_blockStartLeft, street, pool);
                AddCandidate(result, road.m_blockStartRight, street, pool);
                AddCandidate(result, road.m_blockEndLeft, street, pool);
                AddCandidate(result, road.m_blockEndRight, street, pool);
            }
            var sorted = new ushort[result.Count];
            result.CopyTo(sorted);
            Array.Sort(sorted);
            return sorted;
        }

        private static void AddCandidate(HashSet<ushort> result, ushort id, ushort street, ZoneBlock[] pool)
        {
            if (id == 0 || id >= pool.Length || !Created(pool[id]) || pool[id].m_segment != street ||
                pool[id].RowCount < 1) return;
            result.Add(id);
        }

        private static bool Matches(ZoneBlock block, SavedExtension item)
        {
            return block.m_segment == item.Street && block.m_buildIndex == item.BlockBuildIndex && block.RowCount == item.RowCount &&
                (block.m_position - item.Position).sqrMagnitude <= PositionTolerance * PositionTolerance &&
                Mathf.Abs(block.m_angle - item.Angle) <= .01f;
        }

        private static bool ContainsCell(ZoneBlock block, Vector3 point, out float distance)
        {
            distance = float.PositiveInfinity;
            if (!Created(block) || Mathf.Abs(point.y - block.m_position.y) > 12f) return false;
            Vector3 across = Across(block);
            Vector3 along = Along(block);
            Vector3 delta = point - block.m_position;
            float cross = Vector3.Dot(delta, across);
            float longitudinal = Vector3.Dot(delta, along);
            int col = Mathf.FloorToInt(cross / 8f + 2f);
            int row = Mathf.FloorToInt(longitudinal / 8f + 4f);
            if (col < 0 || col >= 4 || row < 0 || row >= block.RowCount) return false;
            ulong bit = 1UL << (row * 8 + col);
            if ((block.m_valid & ~block.m_shared & bit) == 0) return false;
            Vector3 cell = block.m_position + across * (8f * (col - 1.5f)) + along * (8f * (row - 3.5f));
            distance = (new Vector3(point.x - cell.x, 0f, point.z - cell.z)).sqrMagnitude;
            return distance <= 12f * 12f;
        }

        private static Vector3 Across(ZoneBlock block)
        {
            return new Vector3(Mathf.Cos(block.m_angle), 0f, Mathf.Sin(block.m_angle));
        }

        private static Vector3 Along(ZoneBlock block)
        {
            Vector3 across = Across(block);
            return new Vector3(across.z, 0f, -across.x);
        }

        private static bool HasUsableCells(ZoneBlock block)
        {
            return (block.m_valid & ~block.m_shared) != 0;
        }

        private static bool Created(ZoneBlock block)
        {
            return (block.m_flags & 3u) == 1u;
        }

        private static bool LiveStreet(ushort id)
        {
            var roads = NetManager.instance.m_segments.m_buffer;
            if (id == 0 || id >= roads.Length) return false;
            NetSegment road = roads[id];
            NetInfo info = road.Info;
            return (road.m_flags & (NetSegment.Flags.Created | NetSegment.Flags.Deleted)) == NetSegment.Flags.Created &&
                info != null && info.m_netAI is RoadAI && info.m_class.m_layer == ItemClass.Layer.Default &&
                !info.name.Contains("Elevated") && !info.name.Contains("Bridge") && !info.name.Contains("Tunnel") &&
                !info.name.Contains("Slope");
        }
    }
}
