using System.Globalization;
using Spectre.Console;
using TermBook.CLI.Models;
using TermBook.CLI.Services;

namespace TermBook.CLI.Menus;

/// <summary>
/// İşletme çalışma saatlerini, adını ve slot aralığını güncelleyen menü.
/// </summary>
public class BusinessHoursMenu
{
    private readonly ApiClient _api;
    public BusinessHoursMenu(ApiClient api) => _api = api;

    public async Task ShowAsync()
    {
        while (true)
        {
            AnsiConsole.Clear();
            AnsiConsole.Write(new Rule("[bold yellow]⚙️ Çalışma Saatleri & Dükkan Ayarları[/]").RuleStyle("yellow"));

            BusinessConfigDto? config = null;
            await AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots)
                .StartAsync("Mevcut ayarlar yükleniyor...", async _ =>
                    config = await _api.GetBusinessConfigAsync());

            if (config is null)
            {
                AnsiConsole.MarkupLine("[red]İşletme ayarları API'den alınamadı.[/]");
                Pause();
                return;
            }

            var panel = new Panel(
                $"[bold cyan]İşletme Adı:[/] {Markup.Escape(config.BusinessName)}\n" +
                $"[bold green]Açılış Saati:[/] {config.OpeningTime:hh\\:mm}\n" +
                $"[bold red]Kapanış Saati:[/] {config.ClosingTime:hh\\:mm}\n" +
                $"[bold yellow]Randevu Slot Aralığı:[/] {config.SlotIntervalMinutes} dk")
                .Border(BoxBorder.Rounded)
                .BorderStyle(Style.Parse("yellow"))
                .Header("[bold yellow]Mevcut Ayarlar[/]");

            AnsiConsole.Write(panel);
            AnsiConsole.WriteLine();

            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold white]Ne yapmak istersin?[/]")
                    .HighlightStyle(Style.Parse("bold yellow"))
                    .AddChoices(
                        "✏️  Çalışma Saatlerini Güncelle",
                        "🔙  Ana Menüye Dön"
                    ));

            if (action.StartsWith("🔙")) return;

            var businessName = AnsiConsole.Prompt(
                new TextPrompt<string>("[cyan]İşletme adı:[/]")
                    .DefaultValue(config.BusinessName)
                    .Validate(n => string.IsNullOrWhiteSpace(n)
                        ? ValidationResult.Error("[red]İşletme adı boş olamaz[/]")
                        : ValidationResult.Success()));

            var openTime = PromptTime("Açılış saati (SS:dd):", config.OpeningTime);
            var closeTime = PromptTime("Kapanış saati (SS:dd):", config.ClosingTime, openTime);

            var interval = AnsiConsole.Prompt(
                new TextPrompt<int>("[cyan]Slot aralığı (dakika, 5-120):[/]")
                    .DefaultValue(config.SlotIntervalMinutes)
                    .Validate(m => m is >= 5 and <= 120
                        ? ValidationResult.Success()
                        : ValidationResult.Error("[red]5 ile 120 arasında bir değer gir[/]")));

            var dto = new BusinessConfigUpdateDto(businessName.Trim(), openTime, closeTime, interval);
            var (success, message, _) = await _api.UpdateBusinessConfigAsync(dto);

            AnsiConsole.MarkupLine(success
                ? $"\n[bold green]✅ {Markup.Escape(message)}[/]"
                : $"\n[bold red]❌ Hata: {Markup.Escape(message)}[/]");
            Pause();
        }
    }

    private static TimeSpan PromptTime(string label, TimeSpan defaultValue, TimeSpan? mustBeAfter = null)
    {
        var input = AnsiConsole.Prompt(
            new TextPrompt<string>($"[cyan]{label}[/]")
                .DefaultValue(defaultValue.ToString(@"hh\:mm"))
                .Validate(raw =>
                {
                    if (!TimeSpan.TryParseExact(raw.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out var ts) &&
                        !TimeSpan.TryParseExact(raw.Trim(), @"h\:mm", CultureInfo.InvariantCulture, out ts))
                        return ValidationResult.Error("[red]Format SS:dd olmalı (örn: 09:00)[/]");

                    if (ts < TimeSpan.Zero || ts > TimeSpan.FromHours(24))
                        return ValidationResult.Error("[red]Saat 00:00 ile 24:00 arasında olmalı[/]");

                    if (mustBeAfter.HasValue && ts <= mustBeAfter.Value)
                        return ValidationResult.Error($"[red]Kapanış saati açılıştan ({mustBeAfter.Value:hh\\:mm}) sonra olmalı[/]");

                    return ValidationResult.Success();
                }));

        return TimeSpan.TryParseExact(input.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : TimeSpan.ParseExact(input.Trim(), @"h\:mm", CultureInfo.InvariantCulture);
    }

    private static void Pause()
    {
        AnsiConsole.MarkupLine("[grey]Devam etmek için bir tuşa bas...[/]");
        Console.ReadKey(true);
    }
}
