using Spectre.Console;

namespace TermBook.CLI.Menus;

/// <summary>
/// Tüm CLI menülerinde ortak seçim ve "Geri" navigasyonu sağlayan yardımcı sınıf.
/// </summary>
internal static class MenuHelper
{
    private sealed record ChoiceItem<T>(string Label, T? Value, bool IsBack);

    public static T? SelectOrBack<T>(
        string         title,
        IEnumerable<T> items,
        Func<T, string> formatter,
        string         backLabel = "🔙  Geri",
        int            pageSize  = 12) where T : class
    {
        var choices = items
            .Select(i => new ChoiceItem<T>(formatter(i), i, false))
            .Append(new ChoiceItem<T>(backLabel, null, true))
            .ToList();

        var selected = AnsiConsole.Prompt(
            new SelectionPrompt<ChoiceItem<T>>()
                .Title(title)
                .PageSize(pageSize)
                .UseConverter(c => c.Label)
                .AddChoices(choices));

        return selected.IsBack ? null : selected.Value;
    }

    public static void Pause()
    {
        AnsiConsole.MarkupLine("[grey]Devam etmek için bir tuşa bas...[/]");
        Console.ReadKey(true);
    }
}
