using AkashaScanner.Core.ScrapPlans;

namespace AkashaScanner.Core.Materials
{
    public sealed class MaterialScrapPlan : BaseScrapPlanManager<IMaterialConfig, Material>
    {
        protected override BasicScrapPlan GetScrapPlan(IMaterialConfig config) => new();
    }
}
