using Spectre.Console;
using TermBook.CLI.Menus;
using TermBook.CLI.Services;

namespace TermBook.CLI.Menus;

/// <summary>
/// Ana menü — ok tuşlarıyla gezilen SelectionPrompt.
/// </summary>
public class MainMenu
{
    private readonly TodayAppointmentsMenu _today;
    private readonly AvailabilityMenu      _availability;
    private readonly BookingMenu           _booking;
    private readonly ServicesMenu          _services;

    public MainMenu(ApiClient api)
    {
        _today        = new TodayAppointmentsMenu(api);
        _availability = new AvailabilityMenu(api);
        _booking      = new BookingMenu(api);
        _services     = new ServicesMenu(api);
    }

    public async Task RunAsync()
    {
        while (true)
        {
            AnsiConsole.Clear();
            PrintBanner();

            var choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold white]Ne yapmak istersin?[/]")
                    .HighlightStyle(Style.Parse("bold cyan"))
                    .PageSize(8)
                    .AddChoices(
                        "📅  Bugünün Randevuları",
                        "🕐  Müsait Saatleri Gör",
                        "➕  Hızlı Randevu Ekle",
                        "💈  Hizmet ve Fiyat Listesi",
                        "🚪  Çıkış"
                    ));

            switch (choice[..2].Trim())  // emoji prefix ile eşleştir
            {
                case "📅": await _today.ShowAsync();        break;
                case "🕐": await _availability.ShowAsync(); break;
                case "➕": await _booking.ShowAsync();      break;
                case "💈": await _services.ShowAsync();     break;
                case "🚪":
                    AnsiConsole.MarkupLine("\n[bold cyan]Görüşürüz! 👋[/]\n");
                    return;
            }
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
