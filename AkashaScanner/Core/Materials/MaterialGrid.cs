using AkashaScanner.Core.TextRecognition;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

namespace AkashaScanner.Core.Materials
{
    internal static class MaterialGrid
    {
        internal readonly record struct Tile(int Column, int Top, int Height);

        public static List<Tile> FindTiles(Bitmap image, GameWindow win)
        {
            var tiles = new List<Tile>();
            for (var column = 0; column < 8; column++)
            {
                var left = win.Scale(82 + column * 98);
                var right = win.Scale(155 + column * 98);
                if (right >= image.Width) break;

                var start = -1;
                for (var y = 0; y <= image.Height; y++)
                {
                    var isStrip = y < image.Height &&
                        IsLight(image.GetPixel(left, y)) && IsLight(image.GetPixel(right, y));
                    if (isStrip && start < 0) start = y;
                    if (isStrip || start < 0) continue;

                    var height = y - start;
                    if (start >= win.Scale(35) && y < image.Height &&
                        height >= win.Scale(12) && height <= win.Scale(30))
                        tiles.Add(new Tile(column, start, height));
                    start = -1;
                }
            }
            return GetRows(tiles, win).SelectMany(row => row).ToList();
        }

        private static bool IsLight(Color color) =>
            color.R > 190 && color.G > 185 && color.B > 170;

        public static List<List<Tile>> GetRows(IEnumerable<Tile> tiles, GameWindow win)
        {
            var rows = new List<List<Tile>>();
            foreach (var tile in tiles.OrderBy(tile => tile.Top))
            {
                if (rows.Count == 0 || tile.Top - rows[^1][0].Top > win.Scale(4))
                    rows.Add(new List<Tile>());
                rows[^1].Add(tile);
            }
            foreach (var row in rows) row.Sort((a, b) => a.Column.CompareTo(b.Column));
            return rows;
        }

        public static bool HasIncompleteRows(List<Tile> tiles, GameWindow win)
        {
            var rows = GetRows(tiles, win);
            for (var i = 0; i < rows.Count; i++)
            {
                var columns = rows[i].Select(tile => tile.Column).ToHashSet();
                if (columns.Count != rows[i].Count ||
                    Enumerable.Range(0, columns.Max() + 1).Any(column => !columns.Contains(column)) ||
                    (i < rows.Count - 1 && columns.Count != 8))
                    return true;
            }
            return false;
        }

        public static bool IsRepeatedRow(
            Bitmap image, List<Tile> row, Bitmap previousImage, List<List<Tile>> previousRows, GameWindow win)
        {
            if (row.Count != 8) return false;
            foreach (var previous in previousRows)
            {
                if (previous.Count != 8) continue;
                var matching = 0;
                var total = 0;
                for (var column = 0; column < 8; column++)
                {
                    if (row[column].Column != column || previous[column].Column != column) break;
                    var best = -1;
                    var samples = 0;
                    for (var shift = -win.Scale(3); shift <= win.Scale(3); shift++)
                    {
                        var currentMatch = 0;
                        var currentSamples = 0;
                        for (var xOffset = -18; xOffset <= 18; xOffset += 6)
                        {
                            var x = win.Scale(119 + column * 98 + xOffset);
                            for (var yOffset = -55; yOffset <= 9; yOffset += 4)
                            {
                                var y = row[column].Top + win.Scale(yOffset);
                                var previousY = previous[column].Top + win.Scale(yOffset) + shift;
                                if (x >= image.Width || x >= previousImage.Width ||
                                    y < win.Scale(12) || y >= image.Height ||
                                    previousY < win.Scale(12) || previousY >= previousImage.Height)
                                    continue;
                                var a = image.GetPixel(x, y);
                                var b = previousImage.GetPixel(x, previousY);
                                currentSamples++;
                                if (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) <= 45)
                                    currentMatch++;
                            }
                        }
                        if (currentMatch > best)
                        {
                            best = currentMatch;
                            samples = currentSamples;
                        }
                    }
                    matching += best;
                    total += samples;
                }
                if (total >= 8 * 50 && matching * 100 >= total * 97) return true;
            }
            return false;
        }

        public static bool TryReadQuantity(
            Bitmap image, Tile tile, GameWindow win, ITextRecognitionService ocr, out int count, out string text)
        {
            var rect = new Rectangle(win.Scale(94 + tile.Column * 98), tile.Top, win.Scale(50), tile.Height);
            text = ocr.FindText(image, region: rect).Trim();
            if (TryParseQuantity(text, out count)) return true;

            var first = ReadUpscaled(image, tile, win, ocr, 50);
            var second = ReadUpscaled(image, tile, win, ocr, 60);
            if (TryParseQuantity(first, out var a) && TryParseQuantity(second, out var b) && a == b)
            {
                count = a;
                return true;
            }
            return false;
        }

        internal static bool TryParseQuantity(string text, out int count) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count) && count > 0;

        internal static Bitmap Enlarge(Bitmap image, int factor)
        {
            var scaled = new Bitmap(image.Width * factor, image.Height * factor, PixelFormat.Format24bppRgb);
            using var graphics = Graphics.FromImage(scaled);
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.DrawImage(image, new Rectangle(0, 0, scaled.Width, scaled.Height));
            return scaled;
        }

        private static string ReadUpscaled(
            Bitmap image, Tile tile, GameWindow win, ITextRecognitionService ocr, int width)
        {
            var rect = new Rectangle(
                win.Scale(119 + tile.Column * 98 - width / 2), tile.Top, win.Scale(width), tile.Height);
            using var crop = image.Clone(rect, PixelFormat.Format24bppRgb);
            using var scaled = Enlarge(crop, 3);
            return ocr.FindText(scaled).Trim();
        }

        public static bool HasMoved(Bitmap before, Bitmap after, GameWindow win)
        {
            var total = 0;
            var changed = 0;
            for (var column = 0; column < 8; column++)
            {
                var x = win.Scale(118 + column * 98);
                if (x >= before.Width || x >= after.Width) break;
                for (var y = win.Scale(20); y < Math.Min(before.Height, after.Height); y += win.Scale(18))
                {
                    var a = before.GetPixel(x, y);
                    var b = after.GetPixel(x, y);
                    total++;
                    if (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 90)
                        changed++;
                }
            }
            return total > 0 && changed * 100 >= total * 3;
        }
    }
}
