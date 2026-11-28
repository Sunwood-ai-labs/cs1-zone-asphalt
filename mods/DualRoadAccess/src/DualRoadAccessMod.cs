using System;
using System.Reflection;
using ColossalFramework.Math;
using CitiesHarmony.API;
using HarmonyLib;
using ICities;
using UnityEngine;

namespace DualRoadAccess
{
    public sealed class DualRoadAccessMod : IUserMod
    {
        public string Name { get { return "Dual Road Access"; } }
        public string Description { get { return "Pedestrians can cross contiguous zoned land between roads."; } }

        public void OnEnabled()
        {
            DualRoadAccessSettings.Initialize();
        }

        public void OnSettingsUI(UIHelperBase helper)
        {
            DualRoadAccessSettings.AddTo(helper);
            ZoneDepth.AddTo(helper);
        }

    }

    public sealed class Loading : LoadingExtensionBase
    {
        internal static bool CityLoaded { get; private set; }

        public override void OnLevelLoaded(LoadMode mode)
        {
            if (mode != LoadMode.LoadGame && mode != LoadMode.NewGame) return;
            if (!HarmonyHelper.IsHarmonyInstalled)
            {
                Debug.LogWarning("[DualRoadAccess] Harmony 2 is required and must be enabled.");
                return;
            }
            try
            {
                RoutePatches.Install();
                CityLoaded = true;
                SimulationMetaData city = SimulationManager.instance.m_metaData;
                SimulationManager.instance.AddAction(() =>
                {
                    if (!CityLoaded || SimulationManager.instance.m_metaData != city) return;
                    try { ZoneDepth.Init(); }
                    catch (Exception error) { Debug.LogError("[DualRoadAccess] Could not initialize zoning depth. " + error); }
                });
            }
            catch (Exception error) { Debug.LogError("[DualRoadAccess] " + error); }
        }

        public override void OnLevelUnloading()
        {
            CityLoaded=false;
            ZoneDepth.Shutdown();
            RoutePatches.Uninstall();
            ZoneGround.Clear();
            ZoneTransit.Clear();
        }
    }

    internal static class RoutePatches
    {
        private const string PatchId = "sunwood.cs1.dual-road-access";
        private static readonly Guid AssemblyVersion = new Guid("34370a81-9d28-47db-b3d0-af5b4ab4c9a1");
        private static Harmony patches;

        private struct Journey
        {
            internal ushort Source;
            internal ushort Target;
            internal Vector3 Start;
            internal Vector3 End;
        }

        [ThreadStatic]
        private static Journey journey;

        internal static void Install()
        {
            if (patches != null) return;
            if (typeof(PathManager).Module.ModuleVersionId != AssemblyVersion)
                throw new NotSupportedException("This Cities: Skylines build is not verified for Dual Road Access.");

            var patch = new Harmony(PatchId);
            try
            {
                var scope = Hook("EndJourney");
                var citizen = Method(typeof(CitizenAI),"StartPathFind",new[] {typeof(ushort),
                    typeof(CitizenInstance).MakeByRefType(),typeof(Vector3),typeof(Vector3),typeof(VehicleInfo),typeof(bool),typeof(bool)});
                var vehicleArguments = new[] {typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(Vector3),
                    typeof(Vector3),typeof(bool),typeof(bool),typeof(bool)};
                patch.Patch(citizen,Hook("BeginCitizen"),null,null,scope);
                ZoneTransit.Install(patch,citizen);
                patch.Patch(Method(typeof(CarAI),"StartPathFind",vehicleArguments),Hook("BeginVehicle"),null,null,scope);
                patch.Patch(Method(typeof(PassengerCarAI),"StartPathFind",vehicleArguments),Hook("BeginVehicle"),null,null,scope);
                patch.Patch(Method(typeof(CargoTruckAI),"StartPathFind",vehicleArguments),Hook("BeginVehicle"),null,null,scope);
                var route = Method(typeof(PathManager),"CreatePath",new[] {typeof(uint).MakeByRefType(),
                    typeof(Randomizer).MakeByRefType(),typeof(uint),typeof(PathUnit.Position),typeof(PathUnit.Position),
                    typeof(PathUnit.Position),typeof(PathUnit.Position),typeof(PathUnit.Position),typeof(NetInfo.LaneType),
                    typeof(VehicleInfo.VehicleType),typeof(VehicleInfo.VehicleCategory),typeof(float),typeof(bool),typeof(bool),
                    typeof(bool),typeof(bool),typeof(bool),typeof(bool),typeof(bool),typeof(bool),typeof(bool)});
                var alternatives = Hook("AddAlternatives");
                alternatives.priority = Priority.First;
                patch.Patch(route,alternatives,null,null,null);
                patches = patch;
                Debug.Log("[DualRoadAccess] Native citizen and road vehicle routing enabled.");
            }
            catch
            {
                patch.UnpatchAll(PatchId);
                throw;
            }
        }

        internal static void Uninstall()
        {
            if (patches != null) patches.UnpatchAll(PatchId);
            patches = null;
        }

        private static MethodInfo Method(Type type, string name, Type[] arguments)
        {
            var method = type.GetMethod(name,BindingFlags.DeclaredOnly | BindingFlags.Instance |
                BindingFlags.Public | BindingFlags.NonPublic,null,arguments,null);
            if (method == null) throw new MissingMethodException(type.FullName,name);
            return method;
        }

        private static HarmonyMethod Hook(string name)
        {
            return new HarmonyMethod(typeof(RoutePatches).GetMethod(name,BindingFlags.Static | BindingFlags.NonPublic));
        }

        private static void BeginCitizen(ref CitizenInstance __1, Vector3 __2, Vector3 __3, out Journey __state)
        {
            __state = journey;
            journey = new Journey
            {
                Source = __1.m_sourceBuilding,
                Target = (__1.m_flags & CitizenInstance.Flags.TargetIsNode) != 0 ? (ushort)0 : __1.m_targetBuilding,
                Start = __2, End = __3
            };
        }

        private static void BeginVehicle(ref Vehicle __1, Vector3 __2, Vector3 __3, out Journey __state)
        {
            __state = journey;
            journey = new Journey
            {
                Source = (__1.m_flags & Vehicle.Flags.Spawned) == 0 ? __1.m_sourceBuilding : (ushort)0,
                Target = __1.m_targetBuilding, Start = __2, End = __3
            };
        }

        private static void EndJourney(Journey __state)
        {
            journey = __state;
        }

        private static void AddAlternatives(PathUnit.Position startPosA, ref PathUnit.Position startPosB,
            PathUnit.Position endPosA, ref PathUnit.Position endPosB, NetInfo.LaneType laneTypes,
            VehicleInfo.VehicleType vehicleTypes, VehicleInfo.VehicleCategory vehicleCategories, bool ignoreClosed)
        {
            PathUnit.Position other;
            if (startPosB.m_segment == 0 && RearFrontage.TryAlternate(journey.Source,journey.Start,startPosA,
                laneTypes,vehicleTypes,vehicleCategories,ignoreClosed,out other)) startPosB = other;
            if (endPosB.m_segment == 0 && RearFrontage.TryAlternate(journey.Target,journey.End,endPosA,
                laneTypes,vehicleTypes,vehicleCategories,ignoreClosed,out other)) endPosB = other;
        }
    }
}
