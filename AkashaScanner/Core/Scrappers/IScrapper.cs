namespace AkashaScanner.Core.Scrappers
{
    public interface IScrapper<C> : IDisposable where C : IBaseScrapConfig
    {
        bool Start(C config);

        /// <summary>Problems found during the last scan that the user should know about.</summary>
        IReadOnlyList<string> ScanIssues { get; }
    }
}
