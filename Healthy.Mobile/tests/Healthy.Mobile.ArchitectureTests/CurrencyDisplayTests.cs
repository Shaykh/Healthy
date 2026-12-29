using System.Text.RegularExpressions;
using Shouldly;

namespace Healthy.Mobile.ArchitectureTests;

/// <summary>
/// Devise affichée (décision du 28/12/2026) : « FCFA » partout, jamais le code ISO, et les montants avec séparateur de milliers. Les noms de code
/// (<c>...Xof</c>) et le client d'API généré ne sont pas concernés.
/// </summary>
public partial class CurrencyDisplayTests
{
    private static string Source()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
        return Path.Combine(root, "Healthy.Mobile", "src");
    }

    private static IEnumerable<string> Files(params string[] extensions) =>
        Directory.EnumerateFiles(Source(), "*", SearchOption.AllDirectories)
            .Where(path => extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or "Generated"));

    [Fact]
    public void Given_TheScreensAndTheirStrings_When_Read_Then_NoneShowsTheIsoCode() =>
        Files(".resx", ".xaml", ".cs")
            .SelectMany(path => File.ReadLines(path).Where(line => IsoCode().IsMatch(line) && !line.TrimStart().StartsWith("///", StringComparison.Ordinal))
                .Select(line => $"{Path.GetFileName(path)}: {line.Trim()}"))
            .ShouldBeEmpty();

    [Fact]
    public void Given_TheStringsWithAnAmount_When_Formatted_Then_ThousandsAreSeparated() =>
        Files(".resx")
            .SelectMany(path => File.ReadLines(path).Where(line => UngroupedAmount().IsMatch(line)).Select(line => $"{Path.GetFileName(path)}: {line.Trim()}"))
            .ShouldBeEmpty();

    [Fact]
    public void Given_TheBoundAmounts_When_Displayed_Then_TheyCarryAThousandsFormat() =>
        Files(".xaml")
            .SelectMany(path => File.ReadLines(path).Where(line => BoundAmount().IsMatch(line)).Select(line => $"{Path.GetFileName(path)}: {line.Trim()}"))
            .ShouldBeEmpty();

    [GeneratedRegex(@"\bXOF\b")]
    private static partial Regex IsoCode();

    [GeneratedRegex(@"\{0\} FCFA")]
    private static partial Regex UngroupedAmount();

    [GeneratedRegex(@"Text=""\{Binding [\w.]*Xof\}""")]
    private static partial Regex BoundAmount();
}
