using Microsoft.Extensions.Logging;

namespace AkashaScanner.Core.DataCollections.Repositories
{
    public sealed class MaterialsHoYoWikiRepository : HoYoWikiRepository<MaterialEntry>
    {
        private const string MaterialCategoryId = "9";
        private const string AnimalCategoryId = "15";
        protected override int PageSize => 50;

        public MaterialsHoYoWikiRepository(ILogger<MaterialsHoYoWikiRepository> logger)
        {
            Logger = logger;
        }

        public override async Task<List<MaterialEntry>?> Load()
        {
            using var client = CreateClient();
            var items = await LoadEntryPageList<WikiMaterial>(client, MaterialCategoryId);
            if (items == null || items.Count == 0)
            {
                Logger.LogError("Failed to load material names from HoYoWiki.");
                throw new InvalidDataException("HoYoWiki returned no material names.");
            }

            var animals = await LoadEntryPageList<WikiMaterial>(client, AnimalCategoryId);
            if (animals == null || animals.Count == 0)
                throw new InvalidDataException("HoYoWiki returned no animal names.");
            items.AddRange(animals);

            return items
                .Where(item => !string.IsNullOrWhiteSpace(item.name))
                .Select(item => item.name.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(name => new MaterialEntry { Name = name })
                .ToList();
        }

        private record WikiMaterial
        {
            public string name = string.Empty;
        }
    }
}
