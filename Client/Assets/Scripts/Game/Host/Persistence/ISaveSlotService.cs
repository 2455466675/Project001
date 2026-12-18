namespace GameFramework.Host.Persistence
{
    public interface ISaveSlotService
    {
        int[] Slots();
        void Save(int slot, string payload, string metadata = "");
        SaveDocument Load(int slot);
        void Delete(int slot);
    }
}
