using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.UI;

/// <summary>
/// Shared observable row item for the "Per Tipe & Filter 3D" DataGrid across all rebar builders.
/// </summary>
public sealed class MarkConfigItemViewModel : INotifyPropertyChanged
{
    private readonly Action? _onChanged;
    private bool _enabled = true;
    private byte _colorR = 128;
    private byte _colorG = 128;
    private byte _colorB = 128;
    private string _description = string.Empty;

    public MarkConfigItemViewModel(Action? onChanged = null)
    {
        _onChanged = onChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Mark { get; set; } = string.Empty;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value)
                return;
            _enabled = value;
            OnPropertyChanged();
            _onChanged?.Invoke();
        }
    }

    public byte ColorR
    {
        get => _colorR;
        set
        {
            if (_colorR == value)
                return;
            _colorR = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ColorBrush));
        }
    }

    public byte ColorG
    {
        get => _colorG;
        set
        {
            if (_colorG == value)
                return;
            _colorG = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ColorBrush));
        }
    }

    public byte ColorB
    {
        get => _colorB;
        set
        {
            if (_colorB == value)
                return;
            _colorB = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ColorBrush));
        }
    }

    public Brush ColorBrush
    {
        get
        {
            var brush = new SolidColorBrush(Color.FromRgb(ColorR, ColorG, ColorB));
            brush.Freeze();
            return brush;
        }
    }

    public string Description
    {
        get => _description;
        set
        {
            if (string.Equals(_description, value, StringComparison.Ordinal))
                return;
            _description = value ?? string.Empty;
            OnPropertyChanged();
        }
    }

    public RebarMarkConfig ToModel()
    {
        return new RebarMarkConfig
        {
            Mark = Mark,
            Enabled = Enabled,
            ColorR = ColorR,
            ColorG = ColorG,
            ColorB = ColorB,
            Description = Description
        };
    }

    public static MarkConfigItemViewModel FromModel(RebarMarkConfig mc, Action? onChanged)
    {
        return new MarkConfigItemViewModel(onChanged)
        {
            Mark = mc.Mark,
            _enabled = mc.Enabled,
            _colorR = mc.ColorR,
            _colorG = mc.ColorG,
            _colorB = mc.ColorB,
            _description = mc.Description
        };
    }

    public static void LoadInto(
        ObservableCollection<MarkConfigItemViewModel> target,
        IReadOnlyDictionary<string, RebarMarkConfig>? source,
        IReadOnlyDictionary<string, RebarMarkConfig> defaults,
        Action? onChanged)
    {
        target.Clear();
        foreach (KeyValuePair<string, RebarMarkConfig> kvp in defaults)
        {
            RebarMarkConfig mc = source is not null && source.TryGetValue(kvp.Key, out RebarMarkConfig? existing)
                ? existing
                : kvp.Value;
            target.Add(FromModel(mc, onChanged));
        }

        if (source is not null)
        {
            foreach (KeyValuePair<string, RebarMarkConfig> kvp in source)
            {
                if (!defaults.ContainsKey(kvp.Key))
                    target.Add(FromModel(kvp.Value, onChanged));
            }
        }
    }

    public static Dictionary<string, RebarMarkConfig> ToDictionary(IEnumerable<MarkConfigItemViewModel> items)
    {
        var dict = new Dictionary<string, RebarMarkConfig>(StringComparer.OrdinalIgnoreCase);
        foreach (MarkConfigItemViewModel item in items)
        {
            if (!string.IsNullOrWhiteSpace(item.Mark))
                dict[item.Mark] = item.ToModel();
        }
        return dict;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
