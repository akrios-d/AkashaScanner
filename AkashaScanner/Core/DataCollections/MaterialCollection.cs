using AkashaScanner.Core.DataCollections.Repositories;
using Microsoft.Extensions.Logging;

namespace AkashaScanner.Core.DataCollections
{
    public sealed class MaterialCollection : BaseCollection<List<MaterialEntry>>, IMaterialCollection
    {
        protected override int CurrentVersion => 2;
        protected override string LocalFile => "materials.json";

        public MaterialCollection(ILogger<MaterialCollection> logger, IRepository<List<MaterialEntry>> repository)
        {
            Logger = logger;
            Repository = repository;
        }

        public MaterialEntry? SearchByName(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;

            var exact = Data.Data.FirstOrDefault(item =>
                string.Equals(item.Name, text, StringComparison.OrdinalIgnoreCase));
            if (exact != null) return exact;

            var matches = Data.Data
                .Select(item => (Item: item, Score: text.ToLowerInvariant().FuzzySearch(item.Name.ToLowerInvariant())))
                .Where(match => match.Score >= 90)
                .OrderByDescending(match => match.Score)
                .Take(2)
                .ToList();
            if (matches.Count == 0 || (matches.Count > 1 && matches[0].Score == matches[1].Score))
            {
                NotifyFail(text);
                return null;
            }

            NotifySuccess(text, matches[0].Item.Name, matches[0].Score);
            return matches[0].Item;
        }
    }
}
