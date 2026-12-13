using Spectre.Console;
using TermBook.CLI.Models;
using TermBook.CLI.Services;

namespace TermBook.CLI.Menus;

/// <summary>
/// Ana menü — en üstte canlı ciro & doluluk özeti paneli ve ok tuşlarıyla gezilen seçim listesi.
/// </summary>
public class MainMenu
{
    private readonly ApiClient             _api;
    private readonly TodayAppointmentsMenu _today;
    private readonly AvailabilityMenu      _availability;
    private readonly BookingMenu           _booking;
    private readonly ServicesMenu          _services;
    private readonly BusinessHoursMenu     _businessHours;

    public MainMenu(ApiClient api)
    {
        _api           = api;
        _today         = new TodayAppointmentsMenu(api);
        _availability  = new AvailabilityMenu(api);
        _booking       = new BookingMenu(api);
        _services      = new ServicesMenu(api);
        _businessHours = new BusinessHoursMenu(api);
    }

    public async Task RunAsync()
    {
        while (true)
        {
            AnsiConsole.Clear();
            PrintBanner();
            await PrintLiveSummaryAsync();

            var choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold white]Ne yapmak istersin?[/]")
                    .HighlightStyle(Style.Parse("bold cyan"))
                    .PageSize(10)
                    .AddChoices(
                        "📅  Bugünün Randevuları",
                        "🕐  Müsait Saatleri Gör",
                        "➕  Hızlı Randevu Ekle",
                        "💈  Hizmet & Müşteri Yönetimi",
                        "⚙️  Çalışma Saatlerini Güncelle",
                        "🔄  Özeti Yenile",
                        "🚪  Çıkış"
                    ));

            switch (choice[..2].Trim())
            {
                case "📅": await _today.ShowAsync();         break;
                case "🕐": await _availability.ShowAsync();  break;
                case "➕": await _booking.ShowAsync();       break;
                case "💈": await _services.ShowAsync();      break;
                case "⚙️": await _businessHours.ShowAsync(); break;
                case "🔄": continue;
                case "🚪":
                    AnsiConsole.MarkupLine("\n[bold cyan]Görüşürüz! 👋[/]\n");
                    return;
            }
        }
    }

    private async Task PrintLiveSummaryAsync()
    {
        try
        {
            var today        = DateOnly.FromDateTime(DateTime.Today);
            var apptsTask    = _api.GetAppointmentsAsync(today);
            var servicesTask = _api.GetServicesAsync();
            var configTask   = _api.GetBusinessConfigAsync();

            await Task.WhenAll(apptsTask, servicesTask, configTask);

            var appointments = apptsTask.Result;
            var services     = servicesTask.Result;
            var config       = configTask.Result;

            var priceByService = services.ToDictionary(s => s.Id, s => s.Price);

            var active    = appointments.Where(a => a.Status != "Cancelled").ToList();
            var confirmed = active.Count(a => a.Status == "Confirmed");
            var pending   = active.Count(a => a.Status == "Pending");
            var completed = active.Count(a => a.Status == "Completed");
            var cancelled = appointments.Count(a => a.Status == "Cancelled");

            decimal estimatedRevenue = active.Sum(a => priceByService.GetValueOrDefault(a.ServiceId, 0m));
            double  bookedMinutes    = active.Sum(a => Math.Max(0, (a.EndTime - a.StartTime).TotalMinutes));

            var openTime  = config?.OpeningTime ?? new TimeSpan(9, 0, 0);
            var closeTime = config?.ClosingTime ?? new TimeSpan(19, 0, 0);
            double totalWorkMinutes = Math.Max(1, (closeTime - openTime).TotalMinutes);

            double occupancyPct = Math.Min(100.0, Math.Round(bookedMinutes / totalWorkMinutes * 100.0, 1));
            double freeMinutes  = Math.Max(0, totalWorkMinutes - bookedMinutes);

            var statsGrid = new Grid()
                .AddColumn()
                .AddColumn()
                .AddColumn()
                .AddColumn();

            statsGrid.AddRow(
                new Markup($"[bold cyan]📅 Bugün[/]\n[white]{today:dd.MM.yyyy}[/]\n[dim]{openTime:hh\\:mm} - {closeTime:hh\\:mm}[/]"),
                new Markup($"[bold yellow]📌 Toplam Randevu[/]\n[bold white]{active.Count} Aktif[/]\n[green]✅ {confirmed}[/] [yellow]⏳ {pending}[/] [blue]🏁 {completed}[/] [red]❌ {cancelled}[/]"),
                new Markup($"[bold green]💰 Tahmini Ciro[/]\n[bold green]{estimatedRevenue:N2} ₺[/]\n[dim]{active.Count} aktif işlem[/]"),
                new Markup($"[bold magenta]📈 Doluluk Oranı[/]\n[bold white]%{occupancyPct:0.#}[/]\n[dim]{bookedMinutes:0} / {totalWorkMinutes:0} dk[/]")
            );

            var chartColor = occupancyPct >= 75 ? Color.Green
                           : occupancyPct >= 40 ? Color.Yellow
                           : Color.Cyan1;

            var chart = new BreakdownChart()
                .Width(60)
                .AddItem("Dolu Kapasite (dk)", Math.Round(bookedMinutes, 0), chartColor)
                .AddItem("Boş Kapasite (dk)", Math.Round(freeMinutes, 0), Color.Grey35);

            var content = new Rows(statsGrid, new Text(""), chart);

            var shopTitle = config is not null ? Markup.Escape(config.BusinessName) : "TermBook";
            var summaryPanel = new Panel(content)
                .Border(BoxBorder.Rounded)
                .BorderStyle(Style.Parse("cyan"))
                .Header($"[bold cyan] 📊 {shopTitle} — Canlı Günlük Özet [/]");

            AnsiConsole.Write(summaryPanel);
            AnsiConsole.WriteLine();
        }
        catch
        {
            var warnPanel = new Panel("[yellow]⚠️ Canlı özet alınamadı — TermBook.API çalışıyor mu? (http://localhost:5000)[/]")
                .Border(BoxBorder.Rounded)
                .BorderStyle(Style.Parse("yellow"));
            AnsiConsole.Write(warnPanel);
            AnsiConsole.WriteLine();
        }
    }

    private static void PrintBanner()
    {
        AnsiConsole.Write(new FigletText("TermBook CLI")
            .Centered()
            .Color(Color.Cyan1));

        AnsiConsole.Write(new Rule("[dim]Randevu & Hizmet Yönetim Sistemi[/]")
            .Centered()
            .RuleStyle(Style.Parse("grey")));

        AnsiConsole.WriteLine();
    }
}
