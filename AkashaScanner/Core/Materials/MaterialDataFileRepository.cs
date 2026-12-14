using AkashaScanner.Core.DataFiles;

namespace AkashaScanner.Core.Materials
{
    public sealed class MaterialDataFileRepository : DataFileRepository<MaterialOutput>
    {
        public MaterialDataFileRepository() : base("materials") { }
    }
}
