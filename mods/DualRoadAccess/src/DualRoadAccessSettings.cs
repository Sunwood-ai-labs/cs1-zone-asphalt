using ColossalFramework;
using ICities;

namespace DualRoadAccess
{
    internal static class DualRoadAccessSettings
    {
        private const string SettingsFile = "DualRoadAccess";
        internal static readonly SavedBool ThroughZones = new SavedBool("ThroughZones", SettingsFile, true, true);
        internal static readonly SavedBool DualAccess = new SavedBool("DualAccess", SettingsFile, true, true);

        internal static bool ThroughZonesEnabled { get { return ThroughZones.value; } }
        internal static bool DualAccessEnabled { get { return DualAccess.value; } }

        internal static void Initialize()
        {
            if (GameSettings.FindSettingsFileByName(SettingsFile) == null)
                GameSettings.AddSettingsFile(new SettingsFile { fileName = SettingsFile });
        }

        internal static void AddTo(UIHelperBase helper)
        {
            helper.AddCheckbox("Allow pedestrians to cross zoned ground", ThroughZones.value,
                delegate(bool value) { ThroughZones.value = value; });
            helper.AddCheckbox("Allow buildings to use both road frontages", DualAccess.value,
                delegate(bool value) { DualAccess.value = value; });
        }
    }
}
