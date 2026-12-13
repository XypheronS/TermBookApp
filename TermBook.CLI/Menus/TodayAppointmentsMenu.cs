using Spectre.Console;
using TermBook.CLI.Models;
using TermBook.CLI.Services;

namespace TermBook.CLI.Menus;

/// <summary>
/// Bugünkü randevuları renkli tablo olarak listeler ve onay/iptal/geri işlemi sunar.
/// </summary>
public class TodayAppointmentsMenu
{
    private readonly ApiClient _api;
    public TodayAppointmentsMenu(ApiClient api) => _api = api;

    public async Task ShowAsync()
    {
        while (true)
        {
            AnsiConsole.Clear();

            var today = DateOnly.FromDateTime(DateTime.Today);
            List<AppointmentDto> appointments = new();

            await AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots2)
                .SpinnerStyle(Style.Parse("cyan"))
                .StartAsync("API'den randevular yükleniyor...", async _ =>
                    appointments = await _api.GetAppointmentsAsync(today));

            AnsiConsole.Write(new Rule($"[bold yellow]📅 Bugünün Randevuları — {today:dd MMMM yyyy}[/]")
                .RuleStyle("yellow"));

            if (!appointments.Any())
            {
                AnsiConsole.MarkupLine("\n[grey]Bugün için kayıtlı randevu yok.[/]\n");
            }
            else
            {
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
                        _           => Markup.Escape(a.Status)
                    };

                    table.AddRow(
                        $"[dim]{a.Id}[/]",
                        $"[cyan]{Markup.Escape(a.CustomerName)}[/]",
                        Markup.Escape(a.CustomerPhone),
                        $"[green]{Markup.Escape(a.ServiceName)}[/]",
                        $"[yellow]{a.StartTime:HH:mm} - {a.EndTime:HH:mm}[/]",
                        statusMarkup
                    );
                }

                AnsiConsole.Write(table);
                AnsiConsole.MarkupLine($"\n[dim]Toplam {appointments.Count} randevu.[/]\n");
            }

            var choices = new List<string>();
            if (appointments.Any(a => a.Status == "Pending"))
                choices.Add("✅  Randevu Onayla");
            if (appointments.Any(a => a.Status is "Pending" or "Confirmed"))
                choices.Add("❌  Randevu İptal Et");
            choices.Add("🔄  Yenile");
            choices.Add("🔙  Ana Menüye Dön");

            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold white]İşlem seç:[/]")
                    .HighlightStyle(Style.Parse("bold yellow"))
                    .AddChoices(choices));

            switch (action[..2].Trim())
            {
                case "✅":
                    var pending = appointments.Where(a => a.Status == "Pending").ToList();
                    var toConfirm = MenuHelper.SelectOrBack(
                        "[green]Onaylanacak randevuyu seç:[/]",
                        pending,
                        a => $"#{a.Id} | {a.StartTime:HH:mm} — {a.CustomerName} ({a.ServiceName})");
                    if (toConfirm is not null)
                    {
                        bool ok = await _api.ConfirmAppointmentAsync(toConfirm.Id);
                        AnsiConsole.MarkupLine(ok ? "[green]✅ Randevu onaylandı.[/]" : "[red]❌ Onaylanamadı.[/]");
                        MenuHelper.Pause();
                    }
                    break;

                case "❌":
                    var cancellable = appointments.Where(a => a.Status is "Pending" or "Confirmed").ToList();
                    var toCancel = MenuHelper.SelectOrBack(
                        "[red]İptal edilecek randevuyu seç:[/]",
                        cancellable,
                        a => $"#{a.Id} | {a.StartTime:HH:mm} — {a.CustomerName} ({a.ServiceName})");
                    if (toCancel is not null && AnsiConsole.Confirm($"#{toCancel.Id} randevuyu iptal etmek istediğine emin misin?", false))
                    {
                        bool ok = await _api.CancelAppointmentAsync(toCancel.Id);
                        AnsiConsole.MarkupLine(ok ? "[green]✅ Randevu iptal edildi.[/]" : "[red]❌ İptal edilemedi.[/]");
                        MenuHelper.Pause();
                    }
                    break;

                case "🔄":
                    continue;

                case "🔙":
                    return;
            }
        }
    }
}
