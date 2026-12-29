using System.IO;
using System.Windows;
using System.Windows.Media;

namespace NoIntroRenamer.Plugin;

/// <summary>Asks what to call a game that isn't recognized.</summary>
public partial class CustomNameWindow : Window
{
    private const string HackTag = "[Hack]";
    private static readonly Brush PreviewColor = new SolidColorBrush(Color.FromRgb(0x9A, 0xA4, 0xB2));
    private static readonly Brush ProblemColor = new SolidColorBrush(Color.FromRgb(0xF2, 0xB8, 0x4B));

    private readonly string _extension;

    public CustomNameWindow(Window owner, RenamePlan plan)
    {
        Resources = owner.Resources; // for the button style
        InitializeComponent();
        Owner = owner;
        _extension = Path.GetExtension(plan.RomPath);
        CurrentName.Text = $"Current name: {Path.GetFileNameWithoutExtension(plan.RomPath)}";
        (NameBox.Text, HackBox.IsChecked) = Split(Path.GetFileNameWithoutExtension(plan.NewRomPath));
        NameBox.SelectAll();
        Loaded += (_, _) => NameBox.Focus();
        Refresh();
    }

    /// <summary>The whole name, without a file extension.</summary>
    public string ChosenName => Join(NameBox.Text, HackBox.IsChecked == true);

    /// <summary>Takes the tag off the end of a name, to show it as a tick instead.</summary>
    internal static (string Name, bool IsHack) Split(string name) =>
        name.EndsWith(HackTag, StringComparison.OrdinalIgnoreCase) ? (name[..^HackTag.Length].TrimEnd(), true) : (name, false);

    internal static string Join(string typed, bool isHack)
    {
        var name = typed.Trim();
        return isHack && !Split(name).IsHack ? $"{name} {HackTag}" : name;
    }

    /// <summary>What's wrong with a typed name, or null if it can be used.</summary>
    internal static string? Problem(string typed)
    {
        if (string.IsNullOrWhiteSpace(typed)) return "Enter a name.";
        return typed.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 ? null : "A file name can't contain \\ / : * ? \" < > or |";
    }

    private void OnChanged(object sender, RoutedEventArgs e) => Refresh();

    private void Refresh()
    {
        var problem = Problem(NameBox.Text);
        Preview.Text = problem ?? ChosenName + _extension;
        Preview.Foreground = problem is null ? PreviewColor : ProblemColor;
        OkButton.IsEnabled = problem is null;
    }

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
}
