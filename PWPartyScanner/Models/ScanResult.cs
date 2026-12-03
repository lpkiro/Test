using System.ComponentModel;

namespace PWPartyScanner.Models;

public sealed class ScanResult : INotifyPropertyChanged
{
    public string FileName { get; init; } = "";
    public string FilePath { get; init; } = "";
    public System.Windows.Media.Imaging.BitmapSource? NearbyImage { get; init; }

    public IReadOnlyList<PlayerEntry> NearbyPlayers { get; init; } = Array.Empty<PlayerEntry>();
    public IReadOnlyList<PlayerEntry> PartyPlayers { get; init; } = Array.Empty<PlayerEntry>();
    public IReadOnlyList<PlayerEntry> UniquePlayers { get; private set; } = Array.Empty<PlayerEntry>();

    // Number of visually detected text rows, including rows OCR could not read.
    public int NearbyDetectedCount { get; init; }
    public int PartyDetectedCount { get; init; }

    public string Status { get; init; } = "";

    public int NearbyCount => NearbyPlayers.Count;
    public int PartyCount => PartyPlayers.Count;
    public int UniqueCount => UniquePlayers.Count;

    public event PropertyChangedEventHandler? PropertyChanged;

    public void RebuildUniquePlayers()
    {
        UniquePlayers = NearbyPlayers.Concat(PartyPlayers)
            .Where(x => x.IsKnown)
            .DistinctBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UniquePlayers)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UniqueCount)));
    }
}
