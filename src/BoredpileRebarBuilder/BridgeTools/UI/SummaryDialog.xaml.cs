using System.Windows;
using System.Windows.Media;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.UI;

/// <summary>One warning or error line shown in the summary dialog.</summary>
public sealed record SummaryLine(string Text, bool IsError);

public partial class SummaryDialog : Window
{
    private static readonly Brush FailedTextBrush = new SolidColorBrush(Color.FromRgb(0xB4, 0x23, 0x18));
    private static readonly Brush FailedPanelBrush = new SolidColorBrush(Color.FromRgb(0xFD, 0xF3, 0xF2));
    private static readonly Brush FailedBorderBrush = new SolidColorBrush(Color.FromRgb(0xF0, 0xC9, 0xC4));

    static SummaryDialog()
    {
        FailedTextBrush.Freeze();
        FailedPanelBrush.Freeze();
        FailedBorderBrush.Freeze();
    }

    public SummaryDialog(TaggingResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        InitializeComponent();

        TotalValue.Text = Count(result.TotalCandidates);
        MraValue.Text = Count(result.MraCreated);
        TagValue.Text = Count(result.CategoryTagsCreated);
        FallbackValue.Text = Count(result.MraFallbackToCategory);
        TaggedSkipValue.Text = Count(result.SkippedAlreadyTagged);
        UnsupportedSkipValue.Text = Count(result.SkippedUnsupported);
        FailedValue.Text = Count(result.FailedCount);

        HeadlineText.Text = BuildHeadline(result);

        if (result.FailedCount > 0)
        {
            FailedCard.Background = FailedPanelBrush;
            FailedCard.BorderBrush = FailedBorderBrush;
            FailedValue.Foreground = FailedTextBrush;
        }

        List<SummaryLine> lines = [];
        foreach (string warning in result.Warnings)
        {
            lines.Add(new SummaryLine("•  " + warning, IsError: false));
        }

        foreach (string error in result.Errors)
        {
            lines.Add(new SummaryLine("•  " + error, IsError: true));
        }

        if (lines.Count > 0)
        {
            MessageList.ItemsSource = lines;
            MessageHeader.Text = $"PERINGATAN / GALAT ({lines.Count})";
            MessageSection.Visibility = Visibility.Visible;
        }
    }

    private static string BuildHeadline(TaggingResult result)
    {
        if (result.TotalCandidates <= 0)
        {
            return "Tidak ada kandidat tulangan yang ditemukan pada cakupan terpilih.";
        }

        if (result.TotalPlaced <= 0)
        {
            return $"{Count(result.TotalCandidates)} kandidat diperiksa, tetapi tidak ada anotasi yang berhasil ditempatkan.";
        }

        if (result.SkippedDuplicateType > 0)
        {
            return $"Berhasil menempatkan {Count(result.TotalPlaced)} anotasi pada {Count(result.TotalCandidates)} kandidat ({Count(result.SkippedDuplicateType)} duplikat tipe tulangan dilewati).";
        }

        return $"Berhasil menempatkan {Count(result.TotalPlaced)} anotasi pada {Count(result.TotalCandidates)} kandidat.";
    }

    private static string Count(int value) => value.ToString("N0");
}
