using Spectre.Console;
using TermBook.CLI.Services;

namespace TermBook.CLI.Menus;

/// <summary>
/// Bugünkü randevuları renkli tablo olarak listeler.
/// </summary>
public class TodayAppointmentsMenu
{
    private readonly ApiClient _api;
    public TodayAppointmentsMenu(ApiClient api) => _api = api;

    public async Task ShowAsync()
    {
        AnsiConsole.Clear();

        var today = DateOnly.FromDateTime(DateTime.Today);

        List<TermBook.CLI.Models.AppointmentDto> appointments = new();

        await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots2)
            .SpinnerStyle(Style.Parse("cyan"))
            .StartAsync("API'den randevular yükleniyor...", async ctx =>
            {
                appointments = await _api.GetAppointmentsAsync(today);
            });

        AnsiConsole.Write(new Rule($"[bold yellow]📅 Bugünün Randevuları — {today:dd MMMM yyyy}[/]")
            .RuleStyle("yellow"));

        if (!appointments.Any())
        {
            AnsiConsole.MarkupLine("\n[grey]Bugün için kayıtlı randevu yok.[/]\n");
            Pause();
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(Style.Parse("grey"))
            .AddColumn(new TableColumn("[bold]#[/]").Centered())
            .AddColumn(new TableColumn("[bold cyan]Müşteri[/]"))
            .AddColumn(new TableColumn("[bold]Telefon[/]"))
            .AddColumn(new TableColumn("[bold green]Hizmet[/]"))
            .AddColumn(new TableColumn("[bold yellow]Saat[/]").Centered())
            .AddColumn(new TableColumn("[bold]Durum[/]").Centered());

        foreach (var a in appointments)
        {
            var statusMarkup = a.Status switch
            {
                "Pending"   => "[yellow]⏳ Bekliyor[/]",
                "Confirmed" => "[green]✅ Onaylı[/]",
                "Completed" => "[blue]🏁 Tamamlandı[/]",
                "Cancelled" => "[red]❌ İptal[/]",
                _           => a.Status
            };

            table.AddRow(
                $"[dim]{a.Id}[/]",
                $"[cyan]{a.CustomerName}[/]",
                a.CustomerPhone,
                $"[green]{a.ServiceName}[/]",
                $"[yellow]{a.StartTime:HH:mm} - {a.EndTime:HH:mm}[/]",
                statusMarkup
            );
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"\n[dim]Toplam {appointments.Count} randevu.[/]");
        Pause();
    }

    private static void Pause()
    {
        AnsiConsole.MarkupLine("[grey]Devam etmek için bir tuşa bas...[/]");
        Console.ReadKey(true);
    }
}
