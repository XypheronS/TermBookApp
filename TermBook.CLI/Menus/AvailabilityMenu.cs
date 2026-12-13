using Spectre.Console;
using TermBook.CLI.Models;
using TermBook.CLI.Services;

namespace TermBook.CLI.Menus;

/// <summary>
/// Seçilen tarih ve hizmet için müsait (yeşil) ve dolu (kırmızı) saatleri gösterir.
/// </summary>
public class AvailabilityMenu
{
    private readonly ApiClient _api;
    public AvailabilityMenu(ApiClient api) => _api = api;

    public async Task ShowAsync()
    {
        while (true)
        {
            AnsiConsole.Clear();
            AnsiConsole.Write(new Rule("[bold green]🕐 Müsait & Dolu Saatler[/]").RuleStyle("green"));

            var dateChoice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[cyan]Hangi günün saatlerini görmek istersin?[/]")
                    .AddChoices(
                        $"📅  Bugün ({DateTime.Today:dd.MM.yyyy})",
                        $"📅  Yarın ({DateTime.Today.AddDays(1):dd.MM.yyyy})",
                        "🗓️  Başka Tarih Gir",
                        "🔙  Ana Menüye Dön"
                    ));

            if (dateChoice.StartsWith("🔙")) return;

            DateOnly date;
            if (dateChoice.Contains("Bugün"))
                date = DateOnly.FromDateTime(DateTime.Today);
            else if (dateChoice.Contains("Yarın"))
                date = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
            else
            {
                var dateStr = AnsiConsole.Ask<string>(
                    "[cyan]Tarih gir[/] [grey](yyyy-MM-dd veya 'geri')[/]:",
                    DateTime.Today.AddDays(1).ToString("yyyy-MM-dd"));

                if (dateStr.Trim().Equals("geri", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!DateOnly.TryParse(dateStr, out date))
                {
                    AnsiConsole.MarkupLine("[red]Geçersiz tarih formatı.[/]");
                    MenuHelper.Pause();
                    continue;
                }
            }

            List<ServiceDto> services = new();
            await AnsiConsole.Status().StartAsync("Hizmetler yükleniyor...", async _ =>
                services = await _api.GetServicesAsync());

            if (!services.Any())
            {
                AnsiConsole.MarkupLine("[red]Hizmet bulunamadı.[/]");
                MenuHelper.Pause();
                return;
            }

            var selectedService = MenuHelper.SelectOrBack(
                "[cyan]Hizmet seç:[/]",
                services,
                s => $"{s.Name} [grey]({s.DurationMinutes} dk — {s.Price:N2} ₺)[/]");

            if (selectedService is null) continue;

            List<DaySlotStatusDto> schedule = new();
            await AnsiConsole.Status()
                .Spinner(Spinner.Known.Clock)
                .SpinnerStyle(Style.Parse("green"))
                .StartAsync("Takvim kontrol ediliyor...", async _ =>
                    schedule = await _api.GetDayScheduleAsync(date, selectedService.Id));

            AnsiConsole.Write(new Rule(
                $"[bold green]{date:dd MMMM yyyy} — {Markup.Escape(selectedService.Name)}[/]")
                .RuleStyle("green"));

            if (!schedule.Any())
            {
                AnsiConsole.MarkupLine("[red]Bu tarihte gösterilecek çalışma saati yok (mesai dışı veya geçmiş).[/]");
            }
            else
            {
                var grid = new Grid().AddColumns(5);

                foreach (var row in schedule.Chunk(5))
                {
                    var cells = new Panel[5];
                    for (int i = 0; i < 5; i++)
                    {
                        if (i < row.Length)
                        {
                            var slot = row[i];
                            cells[i] = slot.IsAvailable
                                ? new Panel($"[bold green]🟢 {slot.Start:HH:mm}[/]")
                                    .BorderStyle(Style.Parse("green"))
                                    .Expand()
                                : new Panel($"[bold red]🔴 {slot.Start:HH:mm}\nDOLU[/]")
                                    .BorderStyle(Style.Parse("red"))
                                    .Expand();
                        }
                        else
                        {
                            cells[i] = new Panel("").Border(BoxBorder.None);
                        }
                    }
                    grid.AddRow(cells);
                }

                AnsiConsole.Write(grid);

                int availableCount = schedule.Count(s => s.IsAvailable);
                int busyCount      = schedule.Count(s => !s.IsAvailable);
                AnsiConsole.MarkupLine($"\n[green]● Müsait: {availableCount}[/]   [red]● Dolu: {busyCount}[/]\n");
            }

            var next = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .AddChoices("🔄  Başka Tarih / Hizmet Bak", "🔙  Ana Menüye Dön"));

            if (next.StartsWith("🔙")) return;
        }
    }
}
