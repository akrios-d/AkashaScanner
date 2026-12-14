using AkashaScanner.Core.DataCollections;
using AkashaScanner.Core.Navigation.Inventory;
using AkashaScanner.Core.Navigation.Mouse;
using AkashaScanner.Core.ProcessControl;
using AkashaScanner.Core.ResultHandler;
using AkashaScanner.Core.Scrappers;
using AkashaScanner.Core.ScrapPlans;
using AkashaScanner.Core.Screenshot;
using AkashaScanner.Core.Suspender;
using AkashaScanner.Core.TextRecognition;
using Microsoft.Extensions.Logging;

namespace AkashaScanner.Core.Materials
{
    public sealed class MaterialScrapper : BaseInventoryScrapper<Material, MaterialEntry, IMaterialConfig>
    {
        private const int ScrollStep = 29;
        private const int MaxPages = 300;
        private readonly IMouseService Mouse;
        private Rectangle GridRect;
        private Rectangle TabNameRect;
        private Rectangle MoraRect;

        public MaterialScrapper(
            ILogger<MaterialScrapper> logger,
            ISuspender suspender,
            GameWindow win,
            IProcessControl control,
            ITextRecognitionService ocr,
            IInventoryNavigation navigation,
            IMouseService mouse,
            IScreenshotProvider screenshots,
            IResultHandler<Material> resultHandler,
            IScrapPlanManager<IMaterialConfig, Material> scrapPlan,
            IMaterialCollection materials)
        {
            Logger = logger;
            Suspender = suspender;
            Win = win;
            Control = control;
            Ocr = ocr;
            Navigation = navigation;
            Mouse = mouse;
            Screenshots = screenshots;
            ResultHandler = resultHandler;
            ScrapPlan = scrapPlan;
            InventoryCollection = materials;
        }

        protected override void Init()
        {
            base.Init();
            GridRect = Win.GetRectangle(0, 60, 860, -80);
            TabNameRect = Win.GetRectangle(90, 8, 320, 55);
            MoraRect = Win.GetRectangle(262, -54, 358, -26);
        }

        protected override void Execute(IMaterialConfig config)
        {
            var materials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            var conflicts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var moraReadings = new List<int>();
            StartMonitoringProcess();
            try
            {
                using var ocr = Ocr.GetInstance();
                foreach (var (tab, name) in new[] { (2, "Character Development Items"), (4, "Materials") })
                {
                    if (ShouldStop()) break;
                    Navigation.SelectTab(tab);
                    Suspender.Sleep(300);
                    using var tabNameImage = Screenshots.Capture(TabNameRect);
                    var tabName = string.Join(' ', Ocr.FindLines(tabNameImage, inverted: true));
                    if (tabName.FuzzySearch(name) < 85)
                    {
                        AddIssue($"Could not open the {name} tab (read \"{tabName}\"); it was skipped.");
                        continue;
                    }
                    if (ReadMora(ocr, out var mora))
                    {
                        Logger.LogInformation("Mora on {tab}: {mora}", name, mora);
                        moraReadings.Add(mora);
                    }
                    else AddIssue($"Could not read the mora amount on the {name} tab.");
                    if (!MoveToTop(name)) continue;
                    ScanTab(name, materials, conflicts);
                }
            }
            finally
            {
                StopMonitoringProcess();
            }

            if (Interrupted) return;
            AddMora(moraReadings, materials);

            var order = 0;
            foreach (var material in materials.Values)
                ResultHandler.Add(material, ++order);
            ResultHandler.Save();
        }

        private bool ReadMora(ITextRecognitionService ocr, out int mora)
        {
            using var image = Screenshots.Capture(MoraRect);
            if (MaterialGrid.TryParseQuantity(CleanMora(ocr.FindText(image, inverted: true)), out mora)) return true;

            using var enlarged = MaterialGrid.Enlarge(image, 3);
            return MaterialGrid.TryParseQuantity(CleanMora(ocr.FindText(enlarged, inverted: true)), out mora);
        }

        private static string CleanMora(string text) => new(text.Where(c => c is >= '0' and <= '9').ToArray());

        private void AddMora(List<int> readings, Dictionary<string, Material> materials)
        {
            var distinct = readings.Distinct().ToList();
            if (distinct.Count == 0)
            {
                AddIssue("Mora was not read on any tab; it was not exported.");
                return;
            }
            if (distinct.Count > 1)
            {
                AddIssue($"Conflicting mora readings ({string.Join(" and ", distinct)}); mora was not exported.");
                return;
            }
            materials.Add("Mora", new Material { Name = "Mora", Count = distinct[0] });
        }

        private bool MoveToTop(string tab)
        {
            for (var i = 0; i < MaxPages && !ShouldStop(); i++)
            {
                using var before = Screenshots.Capture(GridRect);
                Scroll(ScrollStep * 3);
                using var after = Screenshots.Capture(GridRect);
                if (!MaterialGrid.HasMoved(before, after, Win)) return true;
            }
            if (!Interrupted) AddIssue($"Could not reach the top of {tab}; the tab was skipped.");
            return false;
        }

        private void ScanTab(string tab, Dictionary<string, Material> materials, HashSet<string> conflicts)
        {
            using var ocr = Ocr.GetInstance();
            Bitmap? previousGrid = null;
            var previousRows = new List<List<MaterialGrid.Tile>>();
            try
            {
                for (var page = 0; page < MaxPages && !ShouldStop(); page++)
                {
                    using var grid = Screenshots.Capture(GridRect);
                    var tiles = MaterialGrid.FindTiles(grid, Win);
                    if (tiles.Count == 0)
                    {
                        AddIssue($"Could not find material quantities on the {tab} tab; the scan stopped for this tab.");
                        return;
                    }
                    if (MaterialGrid.HasIncompleteRows(tiles, Win))
                        AddIssue($"Some material tiles on the {tab} tab could not be located; the scan may be incomplete.");

                    var rows = MaterialGrid.GetRows(tiles, Win);
                    foreach (var row in rows)
                    {
                        if (previousGrid != null && MaterialGrid.IsRepeatedRow(grid, row, previousGrid, previousRows, Win))
                            continue;
                        foreach (var tile in row)
                        {
                            if (ShouldStop()) return;
                            var hasCount = MaterialGrid.TryReadQuantity(grid, tile, Win, ocr, out var count, out var quantityText);
                            Mouse.MoveCursorTo(
                                Win.GetX(119 + tile.Column * 98),
                                GridRect.Top + tile.Top - Win.Scale(25));
                            Suspender.Sleep(40);
                            Mouse.Click();
                            Suspender.Sleep(150);
                            using var info = GetInfoImg();
                            var entry = GetItemEntry(ocr, info, out var name);
                            if (entry == null)
                            {
                                AddIssue($"Could not identify a material from \"{name}\" on the {tab} tab; it was skipped.");
                                continue;
                            }
                            if (!hasCount)
                            {
                                AddIssue($"Could not read the quantity of {entry.Name}: \"{quantityText}\"; it was skipped.");
                                continue;
                            }
                            if (conflicts.Contains(entry.Name)) continue;
                            if (materials.TryGetValue(entry.Name, out var existing))
                            {
                                if (existing.Count == count) continue;
                                materials.Remove(entry.Name);
                                conflicts.Add(entry.Name);
                                AddIssue($"Conflicting quantities for {entry.Name} ({existing.Count} and {count}); it was skipped.");
                                continue;
                            }
                            materials.Add(entry.Name, new Material { Name = entry.Name, Count = count });
                            Logger.LogInformation("Material: {name}, quantity: {count}", entry.Name, count);
                        }
                    }

                    if (ShouldStop()) return;
                    using var before = Screenshots.Capture(GridRect);
                    Scroll(-ScrollStep);
                    using var after = Screenshots.Capture(GridRect);
                    if (!MaterialGrid.HasMoved(before, after, Win)) return;
                    previousGrid?.Dispose();
                    previousGrid = (Bitmap)grid.Clone();
                    previousRows = rows;
                }
                if (!Interrupted) AddIssue($"The {tab} scan reached the page limit and may be incomplete.");
            }
            finally
            {
                previousGrid?.Dispose();
            }
        }

        private void Scroll(int amount)
        {
            Mouse.MoveCursorTo(Win.GetX(845), Win.GetY(150));
            Suspender.Sleep(40);
            Mouse.ScrollVerticalBy(amount);
            Suspender.Sleep(300);
        }
    }
}
