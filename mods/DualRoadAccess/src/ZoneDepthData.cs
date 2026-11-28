using ICities;

namespace DualRoadAccess
{
    public sealed class ZoneDepthData : SerializableDataExtensionBase
    {
        private const string Key = "sunwood.dual-road-access.zone-depth-v1";

        public override void OnLoadData()
        {
            ZoneDepth.Load(serializableDataManager.LoadData(Key));
        }

        public override void OnSaveData()
        {
            byte[] data = ZoneDepth.Save();
            if (data != null) serializableDataManager.SaveData(Key, data);
        }
    }
}
