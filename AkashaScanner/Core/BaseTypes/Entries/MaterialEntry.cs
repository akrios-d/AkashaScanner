namespace AkashaScanner.Core
{
    public record MaterialEntry : IEntry
    {
        public string Name { get; init; } = string.Empty;
    }
}
