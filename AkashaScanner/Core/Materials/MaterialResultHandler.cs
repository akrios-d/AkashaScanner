using AkashaScanner.Core.DataFiles;
using AkashaScanner.Core.ResultHandler;
using Microsoft.Extensions.Logging;

namespace AkashaScanner.Core.Materials
{
    public sealed class MaterialResultHandler : ListResultHandler<Material, MaterialOutput>
    {
        public MaterialResultHandler(ILogger<MaterialResultHandler> logger, IDataFileRepository<MaterialOutput> repository)
        {
            Logger = logger;
            DataFileRepository = repository;
        }
    }
}
