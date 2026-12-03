using System.ComponentModel;

namespace PWPartyScanner.Models;

public sealed class PlayerEntry(string name, bool isKnown) : INotifyPropertyChanged
{
    private string _name = name;
    private bool _isKnown = isKnown;

    public string Name
    {
        get => _name;
        set
        {
            if (_name == value) return;
            _name = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        }
    }

    public bool IsKnown
    {
        get => _isKnown;
        set
        {
            if (_isKnown == value) return;
            _isKnown = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsKnown)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
