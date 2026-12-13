using Spectre.Console;
using TermBook.CLI.Models;
using TermBook.CLI.Services;

namespace TermBook.CLI.Menus;

/// <summary>
/// Hizmet ve kayıtlı müşteri yönetimi (Ekle / Güncelle / Sil) ekranı.
/// </summary>
public class ServicesMenu
{
    private readonly ApiClient _api;
    public ServicesMenu(ApiClient api) => _api = api;

    public async Task ShowAsync()
    {
        while (true)
        {
            AnsiConsole.Clear();
            AnsiConsole.Write(new Rule("[bold blue]💈 Hizmet & Müşteri Yönetimi[/]").RuleStyle("blue"));

            List<ServiceDto>  services  = new();
            List<CustomerDto> customers = new();
            await AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots)
                .StartAsync("Hizmetler ve kayıtlı müşteriler yükleniyor...", async _ =>
                {
                    services  = await _api.GetServicesAsync();
                    customers = await _api.GetCustomersAsync();
                });

            RenderServicesTable(services);
            AnsiConsole.WriteLine();
            RenderCustomersTable(customers);
            AnsiConsole.WriteLine();

            var action = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold white]İşlem seç:[/]")
                    .HighlightStyle(Style.Parse("bold blue"))
                    .PageSize(10)
                    .AddChoices(
                        "➕  Hizmet Ekle",
                        "✏️  Fiyat / Hizmet Güncelle",
                        "🗑️  Hizmet Sil",
                        "👤  Müşteri Ekle",
                        "📝  Müşteri Güncelle",
                        "🧹  Müşteri Sil",
                        "🔙  Ana Menüye Dön"
                    ));

            switch (action[..2].Trim())
            {
                case "➕": await AddServiceAsync(); break;
                case "✏️": await UpdateServiceAsync(services); break;
                case "🗑️": await DeleteServiceAsync(services); break;
                case "👤": await AddCustomerAsync(); break;
                case "📝": await UpdateCustomerAsync(customers); break;
                case "🧹": await DeleteCustomerAsync(customers); break;
                case "🔙": return;
            }
        }
    }

    private static void RenderServicesTable(List<ServiceDto> services)
    {
        if (!services.Any())
        {
            AnsiConsole.MarkupLine("[yellow]Henüz kayıtlı hizmet bulunmuyor.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(Style.Parse("blue"))
            .Title("[bold blue]💈 Mevcut Hizmetler[/]")
            .AddColumn(new TableColumn("[bold]#[/]").Centered())
            .AddColumn(new TableColumn("[bold cyan]Hizmet Adı[/]"))
            .AddColumn(new TableColumn("[bold]Süre[/]").Centered())
            .AddColumn(new TableColumn("[bold green]Fiyat[/]").RightAligned());

        foreach (var s in services)
        {
            table.AddRow(
                $"[dim]{s.Id}[/]",
                $"[cyan]{Markup.Escape(s.Name)}[/]",
                $"[yellow]{s.DurationMinutes} dk[/]",
                $"[bold green]{s.Price:N2} ₺[/]"
            );
        }

        AnsiConsole.Write(table);
    }

    private static void RenderCustomersTable(List<CustomerDto> customers)
    {
        if (!customers.Any())
        {
            AnsiConsole.MarkupLine("[grey]Henüz kayıtlı müşteri bulunmuyor.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(Style.Parse("cyan"))
            .Title($"[bold cyan]👥 Kayıtlı Müşteriler ({customers.Count})[/]")
            .AddColumn(new TableColumn("[bold]#[/]").Centered())
            .AddColumn(new TableColumn("[bold cyan]Ad Soyad[/]"))
            .AddColumn(new TableColumn("[bold]Telefon[/]"))
            .AddColumn(new TableColumn("[bold]Kaynak[/]").Centered());

        foreach (var c in customers)
        {
            var source = c.TelegramChatId.HasValue
                ? $"[cyan]Telegram ({c.TelegramChatId})[/]"
                : "[grey]Dükkan / CLI[/]";

            table.AddRow(
                $"[dim]{c.Id}[/]",
                $"[white]{Markup.Escape(c.FullName)}[/]",
                Markup.Escape(c.Phone),
                source
            );
        }

        AnsiConsole.Write(table);
    }

    // ── Hizmet İşlemleri ──────────────────────────────────────────────────────

    private async Task AddServiceAsync()
    {
        var name = AnsiConsole.Prompt(
            new TextPrompt<string>("[cyan]Yeni hizmet adı[/] [grey](veya 'geri')[/]:")
                .Validate(n => string.IsNullOrWhiteSpace(n)
                    ? ValidationResult.Error("[red]Hizmet adı boş olamaz[/]")
                    : ValidationResult.Success()));

        if (name.Trim().Equals("geri", StringComparison.OrdinalIgnoreCase)) return;

        var duration = AnsiConsole.Prompt(
            new TextPrompt<int>("[cyan]Süre (dakika):[/]")
                .DefaultValue(30)
                .Validate(d => d is > 0 and <= 480
                    ? ValidationResult.Success()
                    : ValidationResult.Error("[red]Süre 1 ile 480 dakika arasında olmalı[/]")));

        var price = AnsiConsole.Prompt(
            new TextPrompt<decimal>("[cyan]Fiyat (₺):[/]")
                .Validate(p => p >= 0
                    ? ValidationResult.Success()
                    : ValidationResult.Error("[red]Fiyat negatif olamaz[/]")));

        var (success, message, _) = await _api.CreateServiceAsync(new ServiceCreateDto(name.Trim(), duration, price));
        AnsiConsole.MarkupLine(success
            ? $"\n[bold green]✅ {Markup.Escape(message)}[/]"
            : $"\n[bold red]❌ Hata: {Markup.Escape(message)}[/]");
        MenuHelper.Pause();
    }

    private async Task UpdateServiceAsync(List<ServiceDto> services)
    {
        if (!services.Any())
        {
            AnsiConsole.MarkupLine("[yellow]Güncellenecek hizmet yok.[/]");
            MenuHelper.Pause();
            return;
        }

        var selected = MenuHelper.SelectOrBack(
            "[cyan]Güncellenecek hizmeti seç:[/]",
            services,
            s => $"{s.Id}. {s.Name} ({s.DurationMinutes} dk - {s.Price:N2} ₺)");

        if (selected is null) return;

        var name = AnsiConsole.Prompt(
            new TextPrompt<string>("[cyan]Hizmet adı:[/]")
                .DefaultValue(selected.Name)
                .Validate(n => string.IsNullOrWhiteSpace(n)
                    ? ValidationResult.Error("[red]Hizmet adı boş olamaz[/]")
                    : ValidationResult.Success()));

        var duration = AnsiConsole.Prompt(
            new TextPrompt<int>("[cyan]Süre (dakika):[/]")
                .DefaultValue(selected.DurationMinutes)
                .Validate(d => d is > 0 and <= 480
                    ? ValidationResult.Success()
                    : ValidationResult.Error("[red]Süre 1 ile 480 dakika arasında olmalı[/]")));

        var price = AnsiConsole.Prompt(
            new TextPrompt<decimal>("[cyan]Yeni fiyat (₺):[/]")
                .DefaultValue(selected.Price)
                .Validate(p => p >= 0
                    ? ValidationResult.Success()
                    : ValidationResult.Error("[red]Fiyat negatif olamaz[/]")));

        var (success, message, _) = await _api.UpdateServiceAsync(
            selected.Id,
            new ServiceUpdateDto(name.Trim(), duration, price));

        AnsiConsole.MarkupLine(success
            ? $"\n[bold green]✅ {Markup.Escape(message)}[/]"
            : $"\n[bold red]❌ Hata: {Markup.Escape(message)}[/]");
        MenuHelper.Pause();
    }

    private async Task DeleteServiceAsync(List<ServiceDto> services)
    {
        if (!services.Any())
        {
            AnsiConsole.MarkupLine("[yellow]Silinecek hizmet yok.[/]");
            MenuHelper.Pause();
            return;
        }

        var selected = MenuHelper.SelectOrBack(
            "[red]Silinecek hizmeti seç:[/]",
            services,
            s => $"{s.Id}. {s.Name} ({s.DurationMinutes} dk - {s.Price:N2} ₺)");

        if (selected is null) return;

        if (!AnsiConsole.Confirm($"[red]{Markup.Escape(selected.Name)}[/] hizmetini silmek istediğine emin misin?", false))
            return;

        var (success, message) = await _api.DeleteServiceAsync(selected.Id);
        AnsiConsole.MarkupLine(success
            ? $"\n[bold green]✅ {Markup.Escape(message)}[/]"
            : $"\n[bold red]❌ Silinemedi: {Markup.Escape(message)}[/]");
        MenuHelper.Pause();
    }

    // ── Kayıtlı Müşteri İşlemleri ─────────────────────────────────────────────

    private async Task AddCustomerAsync()
    {
        var fullName = AnsiConsole.Prompt(
            new TextPrompt<string>("[cyan]Müşteri adı soyadı[/] [grey](veya 'geri')[/]:")
                .Validate(n => string.IsNullOrWhiteSpace(n)
                    ? ValidationResult.Error("[red]Ad soyad boş olamaz[/]")
                    : ValidationResult.Success()));

        if (fullName.Trim().Equals("geri", StringComparison.OrdinalIgnoreCase)) return;

        var phone = AnsiConsole.Prompt(
            new TextPrompt<string>("[cyan]Telefon numarası:[/]")
                .Validate(p => p.Count(char.IsDigit) >= 10
                    ? ValidationResult.Success()
                    : ValidationResult.Error("[red]En az 10 haneli telefon numarası gir[/]")));

        var (success, message, _) = await _api.UpsertCustomerAsync(
            new CustomerUpsertDto(null, fullName.Trim(), phone.Trim()));

        AnsiConsole.MarkupLine(success
            ? $"\n[bold green]✅ {Markup.Escape(message)}[/]"
            : $"\n[bold red]❌ Hata: {Markup.Escape(message)}[/]");
        MenuHelper.Pause();
    }

    private async Task UpdateCustomerAsync(List<CustomerDto> customers)
    {
        if (!customers.Any())
        {
            AnsiConsole.MarkupLine("[yellow]Güncellenecek kayıtlı müşteri yok.[/]");
            MenuHelper.Pause();
            return;
        }

        var selected = MenuHelper.SelectOrBack(
            "[cyan]Güncellenecek müşteriyi seç:[/]",
            customers,
            c => $"{c.Id}. {c.FullName} — {c.Phone}");

        if (selected is null) return;

        var fullName = AnsiConsole.Prompt(
            new TextPrompt<string>("[cyan]Ad Soyad:[/]")
                .DefaultValue(selected.FullName)
                .Validate(n => string.IsNullOrWhiteSpace(n)
                    ? ValidationResult.Error("[red]Ad soyad boş olamaz[/]")
                    : ValidationResult.Success()));

        var phone = AnsiConsole.Prompt(
            new TextPrompt<string>("[cyan]Telefon:[/]")
                .DefaultValue(selected.Phone)
                .Validate(p => p.Count(char.IsDigit) >= 10
                    ? ValidationResult.Success()
                    : ValidationResult.Error("[red]En az 10 haneli telefon numarası gir[/]")));

        var (success, message, _) = await _api.UpsertCustomerAsync(
            new CustomerUpsertDto(selected.TelegramChatId, fullName.Trim(), phone.Trim()));

        AnsiConsole.MarkupLine(success
            ? $"\n[bold green]✅ {Markup.Escape(message)}[/]"
            : $"\n[bold red]❌ Hata: {Markup.Escape(message)}[/]");
        MenuHelper.Pause();
    }

    private async Task DeleteCustomerAsync(List<CustomerDto> customers)
    {
        if (!customers.Any())
        {
            AnsiConsole.MarkupLine("[yellow]Silinecek kayıtlı müşteri yok.[/]");
            MenuHelper.Pause();
            return;
        }

        var selected = MenuHelper.SelectOrBack(
            "[red]Silinecek müşteriyi seç:[/]",
            customers,
            c => $"{c.Id}. {c.FullName} — {c.Phone}");

        if (selected is null) return;

        if (!AnsiConsole.Confirm($"[red]{Markup.Escape(selected.FullName)}[/] müşterisini silmek istediğine emin misin?", false))
            return;

        var (success, message) = await _api.DeleteCustomerAsync(selected.Id);
        AnsiConsole.MarkupLine(success
            ? $"\n[bold green]✅ {Markup.Escape(message)}[/]"
            : $"\n[bold red]❌ Silinemedi: {Markup.Escape(message)}[/]");
        MenuHelper.Pause();
    }
}
