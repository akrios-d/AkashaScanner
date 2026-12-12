using System.Windows.Forms;

namespace AkashaScanner.Ui
{
    public static class JsonFileSaver
    {
        /// <summary>
        /// Asks the user where to save and writes the content there.
        /// </summary>
        /// <returns>The saved path, or null if the user cancelled.</returns>
        public static async Task<string?> SaveAsync(string defaultFileName, string content)
        {
            using var dialog = new SaveFileDialog
            {
                Filter = "JSON files (*.json)|*.json",
                FileName = defaultFileName,
                AddExtension = true,
            };
            if (dialog.ShowDialog() != DialogResult.OK)
            {
                return null;
            }

            await File.WriteAllTextAsync(dialog.FileName, content);
            return dialog.FileName;
        }
    }
}
