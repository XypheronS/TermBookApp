using Microsoft.Extensions.Configuration;
using Spectre.Console;
using TermBook.CLI.Menus;
using TermBook.CLI.Services;

// ── Konfigürasyon ─────────────────────────────────────────────────────────────
var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

var baseUrl = config["Api:BaseUrl"] ?? "http://localhost:5000";

// ── HttpClient + ApiClient ────────────────────────────────────────────────────
var httpClient = new HttpClient { BaseAddress = new Uri(baseUrl) };
var apiClient  = new ApiClient(httpClient);

// ── API bağlantısını kontrol et ───────────────────────────────────────────────
try
{
    await apiClient.GetServicesAsync();   // basit ping
}
catch
{
    AnsiConsole.MarkupLine($"[bold red]⚠️  API'ye bağlanılamadı![/]");
    AnsiConsole.MarkupLine($"[dim]Beklenen adres: {baseUrl}[/]");
    AnsiConsole.MarkupLine("[dim]TermBook.API projesinin çalıştığından emin ol.[/]");
    AnsiConsole.MarkupLine("\n[grey]Çıkmak için bir tuşa bas...[/]");
    Console.ReadKey(true);
    return;
}

// ── Ana menüyü başlat ─────────────────────────────────────────────────────────
var menu = new MainMenu(apiClient);
await menu.RunAsync();
