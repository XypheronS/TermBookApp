using Microsoft.Extensions.Configuration;
using Telegram.Bot;
using TermBook.Bot.Services;

// ── Konfigürasyon ─────────────────────────────────────────────────────────────
var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

var botToken      = config["Telegram:BotToken"]   ?? throw new Exception("Telegram:BotToken eksik!");
var adminChatId   = long.TryParse(config["Telegram:AdminChatId"], out var parsedAdminId) ? parsedAdminId : (long?)null;
var geminiKey     = config["Gemini:ApiKey"]        ?? throw new Exception("Gemini:ApiKey eksik!");
var geminiModel   = config["Gemini:Model"]      ?? "gemini-2.5-flash";
var geminiBaseUrl = config["Gemini:BaseUrl"]    ?? "https://generativelanguage.googleapis.com/v1beta";
var apiBaseUrl    = config["Api:BaseUrl"]        ?? "http://localhost:5000";

// ── Servisler ─────────────────────────────────────────────────────────────────
var httpClient = new HttpClient { BaseAddress = new Uri(apiBaseUrl) };
var apiClient  = new TermBookApiClient(httpClient);

// API bağlantı kontrolü
try
{
    await apiClient.GetServicesAsync();
    Console.WriteLine($"✅ TermBook.API bağlantısı başarılı: {apiBaseUrl}");
}
catch
{
    Console.WriteLine($"⚠️  UYARI: TermBook.API'ye bağlanılamadı ({apiBaseUrl})");
    Console.WriteLine("   Bot çalışacak ama API işlemleri hata verebilir.");
}

var geminiService = new GeminiService(geminiKey, geminiModel, geminiBaseUrl, apiClient);
var botClient     = new TelegramBotClient(botToken);
var botHandler    = new BotHandlerService(botClient, geminiService, apiClient, adminChatId);

// ── Bot bilgisi ───────────────────────────────────────────────────────────────
var me = await botClient.GetMe();
Console.WriteLine($"🤖 Bot başlatıldı: @{me.Username}");
Console.WriteLine(adminChatId is > 0
    ? $"🔔 Esnaf bildirimleri aktif (AdminChatId: {adminChatId})"
    : "⚠️  Esnaf bildirimleri pasif (appsettings.json → Telegram:AdminChatId ayarlanmamış)");
Console.WriteLine("   Durdurmak için Ctrl+C");
Console.WriteLine(new string('─', 50));

// ── Dinlemeye başla ───────────────────────────────────────────────────────────
using var cts = new CancellationTokenSource();

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
    Console.WriteLine("\n🛑 Bot durduruluyor...");
};

botHandler.Start(cts.Token);

// Program kapanana kadar bekle
await Task.Delay(Timeout.Infinite, cts.Token).ContinueWith(_ => { });

Console.WriteLine("✅ Bot kapatıldı.");
