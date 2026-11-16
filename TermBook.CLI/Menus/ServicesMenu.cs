using Spectre.Console;
using TermBook.CLI.Services;

namespace TermBook.CLI.Menus;

/// <summary>
/// Mevcut hizmetleri fiyatlarıyla birlikte tablo olarak gösterir.
/// </summary>
public class ServicesMenu
{
    private readonly ApiClient _api;
    public ServicesMenu(ApiClient api) => _api = api;

    public async Task ShowAsync()
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new Rule("[bold blue]💈 Hizmet ve Fiyat Listesi[/]").RuleStyle("blue"));

        List<TermBook.CLI.Models.ServiceDto> services = new();
        await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync("Hizmetler yükleniyor...", async _ =>
                services = await _api.GetServicesAsync());

        if (!services.Any())
        {
            AnsiConsole.MarkupLine("[red]Hizmet bulunamadı.[/]");
            Pause(); return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(Style.Parse("blue"))
            .Title("[bold blue]Hizmetlerimiz[/]")
            .AddColumn(new TableColumn("[bold]#[/]").Centered())
            .AddColumn(new TableColumn("[bold cyan]Hizmet Adı[/]"))
            .AddColumn(new TableColumn("[bold]Süre[/]").Centered())
            .AddColumn(new TableColumn("[bold green]Fiyat[/]").RightAligned());

        foreach (var s in services)
        {
            table.AddRow(
                $"[dim]{s.Id}[/]",
                $"[cyan]{s.Name}[/]",
                $"[yellow]{s.DurationMinutes} dk[/]",
                $"[bold green]{s.Price:C2}[/]"
            );
        }

        AnsiConsole.Write(table);
        Pause();
    }

    private static void Pause()
    {
        AnsiConsole.MarkupLine("[grey]Devam etmek için bir tuşa bas...[/]");
        Console.ReadKey(true);
    }
}
