using System;
using CitiesHarmony.API;
using ICities;
using UnityEngine;

namespace ZoneAsphalt
{
    public sealed class ZoneAsphaltMod : IUserMod
    {
        public string Name { get { return "Zone Asphalt"; } }
        public string Description
        {
            get { return "Paves zoned ground and fills narrow gaps next to it."; }
        }
    }

    public sealed class ZoneAsphaltLoading : LoadingExtensionBase
    {
        private volatile bool active;

        public override void OnLevelLoaded(LoadMode mode)
        {
            if (mode != LoadMode.NewGame && mode != LoadMode.LoadGame) return;
            if (!HarmonyHelper.IsHarmonyInstalled)
            {
                Debug.LogWarning("[Zone Asphalt] Harmony 2 is required and must be enabled.");
                return;
            }

            try
            {
                AsphaltTerrain.Install();
                active = true;
                SimulationManager.instance.AddAction(() =>
                {
                    if (active) AsphaltTerrain.RefreshDetailedTiles();
                });
            }
            catch (Exception error)
            {
                Stop();
                Debug.LogError("[Zone Asphalt] Could not start. " + error);
            }
        }

        public override void OnLevelUnloading()
        {
            Stop();
        }

        public override void OnReleased()
        {
            Stop();
        }

        private void Stop()
        {
            if (!active) return;
            active = false;
            AsphaltTerrain.Uninstall();
        }
    }
}
