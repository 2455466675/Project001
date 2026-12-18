namespace GameFramework.Host.Persistence
{
    [System.Serializable]
    public sealed class SaveDocument
    {
        public int version;
        public long createdUtc, updatedUtc;
        public string metadata, payload;
        [System.NonSerialized] public bool recovered;
    }
}
