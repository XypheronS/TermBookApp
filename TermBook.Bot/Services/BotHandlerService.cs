using System.Globalization;
using System.Text.Json.Nodes;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using TermBook.Bot.Models;

namespace TermBook.Bot.Services;

public class BotHandlerService
{
    private readonly ITelegramBotClient _bot;
    private readonly GeminiService      _gemini;
    private readonly TermBookApiClient  _api;
    private readonly long?              _adminChatId;

    // Her kullanıcı için ayrı konuşma geçmişi
    private readonly Dictionary<long, JsonArray> _conversations = new();

    // Randevu ID -> Müşteri ChatId (esnaf onay/iptal yaptığında müşteriye durum bilgisi göndermek için)
    private readonly Dictionary<int, long> _appointmentCustomerChats = new();

    // /kayit komutu için geçici kayıt durumu
    private sealed class PendingRegistration
    {
        public string? FullName { get; set; }
    }
    private readonly Dictionary<long, PendingRegistration> _pendingRegistrations = new();

    public BotHandlerService(
        ITelegramBotClient bot,
        GeminiService      gemini,
        TermBookApiClient  api,
        long?              adminChatId = null)
    {
        _bot         = bot;
        _gemini      = gemini;
        _api         = api;
        _adminChatId = adminChatId;

        _gemini.OnAppointmentCreated   += SendAdminAppointmentAlertAsync;
        _gemini.OnAppointmentCancelled += SendAdminCancellationAlertAsync;
    }

    public void Start(CancellationToken ct)
    {
        var options = new ReceiverOptions
        {
            AllowedUpdates = [UpdateType.Message, UpdateType.CallbackQuery]
        };

        _bot.StartReceiving(
            updateHandler:     HandleUpdateAsync,
            errorHandler:      HandleErrorAsync,
            receiverOptions:   options,
            cancellationToken: ct);
    }

    // ── Update Handler ────────────────────────────────────────────────────────

    private async Task HandleUpdateAsync(ITelegramBotClient bot, Update update, CancellationToken ct)
    {
        if (update.CallbackQuery is { } callback)
        {
            await HandleCallbackQueryAsync(bot, callback, ct);
            return;
        }

        if (update.Message is not { Text: { } text } message) return;

        var chatId   = message.Chat.Id;
        var username = message.From?.FirstName ?? "Müşteri";

        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] @{username} ({chatId}): {text}");

        try
        {
            await bot.SendChatAction(chatId, ChatAction.Typing, cancellationToken: ct);

            AiChatResult? aiResult = null;
            string?       textReply = null;

            var trimmed = text.Trim();
            if (trimmed.StartsWith('/') && trimmed != "/kayit")
                _pendingRegistrations.Remove(chatId);

            if (trimmed == "/kayit" || trimmed.StartsWith("/kayit "))
            {
                textReply = await HandleRegisterCommandAsync(chatId, trimmed);
            }
            else if (_pendingRegistrations.ContainsKey(chatId))
            {
                textReply = await HandleRegistrationStepAsync(chatId, trimmed);
            }
            else
            {
                switch (trimmed)
                {
                    case "/start":        textReply = await HandleStartAsync(chatId, username); break;
                    case "/hizmetler":    textReply = await HandleServicesAsync(); break;
                    case "/randevularim": textReply = await HandleMyAppointmentsAsync(chatId); break;
                    case "/id":           textReply = $"🆔 Telegram Chat ID'niz: `{chatId}`"; break;
                    case "/sifirla":      textReply = HandleReset(chatId); break;
                    default:              aiResult  = await HandleAiAsync(chatId, text); break;
                }
            }

            if (aiResult is not null)
                await SendAiReplyAsync(bot, chatId, aiResult, ct);
            else if (textReply is not null)
                await SendTextWithMarkdownFallbackAsync(bot, chatId, textReply, replyMarkup: null, ct);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[HATA] ChatId={chatId} Mesaj='{text}'");
            Console.WriteLine($"[HATA] {ex.GetType().Name}: {ex.Message}");
            Console.WriteLine($"[HATA] StackTrace: {ex.StackTrace}");

            await bot.SendMessage(chatId,
                "⚠️ Bir hata oluştu. Lütfen tekrar deneyin.",
                cancellationToken: ct);
        }
    }

    // ── Komutlar ──────────────────────────────────────────────────────────────

    private async Task<string> HandleStartAsync(long chatId, string fallbackName)
    {
        var greetingName = fallbackName;
        var extraWelcome = "Ben TermBook asistanıyım.";

        try
        {
            var customer = await _api.GetCustomerByChatIdAsync(chatId);
            if (customer is not null)
            {
                greetingName = customer.FullName;
                extraWelcome = "Seni tekrar görmek ne güzel! Kayıtlı bilgilerinle hızlıca randevu alabilir veya mevcut randevunu yönetebilirsin.";
            }
        }
        catch { /* API erişilemiyorsa varsayılan karşılama kullanılır */ }

        return $"""
        👋 Hoş geldin *{greetingName}*! {extraWelcome}

        Benimle doğal dilde konuşabilirsin:
        • "Yarın saç kesimi için müsait saatler neler?"
        • "Yarın saat 14:30'a saç kesimi randevusu istiyorum"
        • "Randevumu iptal etmek istiyorum"
        • "Hizmet fiyatlarını göster"

        *Hızlı Komutlar:*
        /kayit — Ad ve telefonunuzu kaydedin (tekrar sormayalım)
        /hizmetler — Fiyat listesi
        /randevularim — Randevularım
        /id — Telegram Chat ID'nizi öğrenin
        /sifirla — Konuşmayı sıfırla
        """;
    }

    private async Task<string> HandleRegisterCommandAsync(long chatId, string rawText)
    {
        // Tek satır formatı: "/kayit Ahmet Yılmaz - 05510707773" veya "/kayit Ahmet Yılmaz, 05510707773"
        var arg = rawText.Length > 6 ? rawText[6..].Trim() : string.Empty;
        if (!string.IsNullOrWhiteSpace(arg))
        {
            var split = arg.Split(new[] { '-', ',', '|' }, 2, StringSplitOptions.TrimEntries);
            if (split.Length == 2)
                return await SaveCustomerRegistrationAsync(chatId, split[0], split[1]);
        }

        _pendingRegistrations[chatId] = new PendingRegistration();
        return "📝 *Müşteri Kaydı*\n\nLütfen *Adınızı ve Soyadınızı* yazın:\n_(İptal etmek için /sifirla yazabilirsiniz)_";
    }

    private async Task<string> HandleRegistrationStepAsync(long chatId, string input)
    {
        var state = _pendingRegistrations[chatId];

        if (string.IsNullOrWhiteSpace(state.FullName))
        {
            // Tek mesajda "Ahmet Yılmaz, 0551..." yazdıysa ikisini birden al
            var inlineSplit = input.Split(new[] { '-', ',', '|' }, 2, StringSplitOptions.TrimEntries);
            if (inlineSplit.Length == 2)
                return await SaveCustomerRegistrationAsync(chatId, inlineSplit[0], inlineSplit[1]);

            if (input.Length < 2)
                return "⚠️ Lütfen geçerli bir Ad Soyad yazın:";

            state.FullName = input;
            return $"Teşekkürler *{state.FullName}*! Şimdi de *telefon numaranızı* yazın (örn: `0551 070 77 73`):";
        }

        return await SaveCustomerRegistrationAsync(chatId, state.FullName, input);
    }

    private async Task<string> SaveCustomerRegistrationAsync(long chatId, string fullName, string phone)
    {
        if (GeminiService.ValidateCustomerIdentity(fullName, phone) is { } validationError)
            return $"⚠️ {validationError}";

        var (success, message, data) = await _api.UpsertCustomerAsync(new CustomerUpsertDto(chatId, fullName, phone));
        if (!success || data is null)
            return $"⚠️ Kayıt yapılamadı: {message}";

        _pendingRegistrations.Remove(chatId);
        return $"✅ Kaydınız tamamlandı *{data.FullName}* (`{data.Phone}`)!\nBundan sonra randevu alırken veya iptal ederken bilgilerinizi tekrar sormayacağım.";
    }

    private async Task<string> HandleServicesAsync()
    {
        var services = await _api.GetServicesAsync();
        if (!services.Any()) return "Hizmet bulunamadı.";
        var lines = services.Select(s =>
            $"💈 *{s.Name}* — {s.DurationMinutes} dk — `{s.Price:C2}`");
        return $"*Hizmetlerimiz:*\n\n{string.Join("\n", lines)}";
    }

    private async Task<string> HandleMyAppointmentsAsync(long chatId)
    {
        bool isAdmin = _adminChatId is > 0 && chatId == _adminChatId.Value;

        if (isAdmin)
        {
            var today        = DateOnly.FromDateTime(DateTime.Today);
            var appointments = await _api.GetAppointmentsAsync(today);
            if (!appointments.Any())
                return $"📅 Bugün ({today:dd.MM.yyyy}) için randevu bulunmuyor.";

            var lines = appointments.Select(FormatAppointmentLine);
            return $"*📅 Bugünün Randevuları ({today:dd.MM.yyyy}):*\n\n{string.Join("\n", lines)}";
        }

        var myAppointments = await _api.GetCustomerAppointmentsAsync(chatId, activeOnly: false);
        if (!myAppointments.Any())
            return "📅 Kayıtlı bir randevunuz henüz bulunmuyor. İsterseniz hemen yeni randevu alabiliriz!";

        var myLines = myAppointments.TakeLast(10).Select(a =>
            $"{FormatStatusLabel(a.Status)} | `{a.StartTime:dd.MM HH:mm}` — {a.ServiceName} (`#{a.Id}`)");
        return $"*📅 Randevularınız:*\n\n{string.Join("\n", myLines)}";
    }

    private static string FormatAppointmentLine(AppointmentDto a) =>
        $"{FormatStatusLabel(a.Status)} | `{a.StartTime:HH:mm}` — *{a.CustomerName}* — {a.ServiceName}";

    private static string FormatStatusLabel(string status) => status switch
    {
        "Pending"   => "⏳ Onay Bekliyor",
        "Confirmed" => "✅ Onaylandı",
        "Completed" => "🏁 Tamamlandı",
        "Cancelled" => "❌ İptal Edildi",
        _           => $"• {status}"
    };

    private string HandleReset(long chatId)
    {
        _conversations.Remove(chatId);
        return "🔄 Konuşma sıfırlandı. Nasıl yardımcı olabilirim?";
    }

    // ── AI Asistan ────────────────────────────────────────────────────────────

    private async Task<AiChatResult> HandleAiAsync(long chatId, string userMessage)
    {
        if (!_conversations.TryGetValue(chatId, out var history))
        {
            history = new JsonArray();
            _conversations[chatId] = history;
        }

        // Geçmiş çok büyüyünce eski mesajları temizle
        while (history.Count > 20)
            history.RemoveAt(0);

        return await _gemini.ChatAsync(history, userMessage, chatId);
    }

    private static async Task SendAiReplyAsync(
        ITelegramBotClient bot,
        long               chatId,
        AiChatResult       result,
        CancellationToken  ct)
    {
        InlineKeyboardMarkup? keyboard = null;

        if (result.SuggestedSlots is { Count: > 0 } slots)
        {
            var rows = slots
                .Take(40)
                .Select(s => s.IsAvailable
                    ? InlineKeyboardButton.WithCallbackData(
                        $"🕒 {s.StartTime:HH:mm}",
                        $"slot:{s.ServiceId}:{s.StartTime:yyyyMMddHHmm}")
                    : InlineKeyboardButton.WithCallbackData(
                        $"🔴 {s.StartTime:HH:mm} DOLU",
                        $"busy:{s.StartTime:HH\\:mm}"))
                .Chunk(3)
                .Select(chunk => chunk.ToArray())
                .ToArray();

            keyboard = new InlineKeyboardMarkup(rows);
        }

        await SendTextWithMarkdownFallbackAsync(bot, chatId, result.Text, keyboard, ct);
    }

    private static async Task SendTextWithMarkdownFallbackAsync(
        ITelegramBotClient    bot,
        long                  chatId,
        string                text,
        InlineKeyboardMarkup? replyMarkup,
        CancellationToken     ct)
    {
        try
        {
            await bot.SendMessage(chatId, text,
                parseMode: ParseMode.Markdown,
                replyMarkup: replyMarkup,
                cancellationToken: ct);
        }
        catch (ApiRequestException)
        {
            // Markdown formatı bozuksa düz metin olarak gönder
            await bot.SendMessage(chatId, text,
                replyMarkup: replyMarkup,
                cancellationToken: ct);
        }
    }

    // ── Esnaf Bildirimi & Callback Handler ───────────────────────────────────

    private async Task SendAdminAppointmentAlertAsync(AppointmentDto appointment, decimal? price, long? customerChatId)
    {
        if (customerChatId is > 0)
            _appointmentCustomerChats[appointment.Id] = customerChatId.Value;

        if (_adminChatId is null || _adminChatId <= 0)
        {
            Console.WriteLine("[Admin Bildirim] AdminChatId ayarlı değil, bildirim gönderilmedi.");
            return;
        }

        try
        {
            var dateLabel  = FormatDateLabel(appointment.StartTime);
            var priceLabel = price.HasValue ? $" ({price.Value:0.##}₺)" : string.Empty;
            var alertText  = $"🔔 Yeni Randevu! {appointment.CustomerName} - {dateLabel} {appointment.StartTime:HH:mm} - {appointment.ServiceName}{priceLabel}";

            if (!string.IsNullOrWhiteSpace(appointment.CustomerPhone))
                alertText += $"\n📞 {appointment.CustomerPhone}";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("✅ Onayla",                $"confirm:{appointment.Id}"),
                    InlineKeyboardButton.WithCallbackData("❌ Randevuyu İptal Et",   $"cancel:{appointment.Id}")
                }
            });

            await _bot.SendMessage(_adminChatId.Value, alertText, replyMarkup: keyboard);
            Console.WriteLine($"[Admin Bildirim] Esnafa gönderildi (ChatId={_adminChatId.Value}, RandevuId={appointment.Id})");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Admin Bildirim Hatası] {ex.Message}");
        }
    }

    private async Task SendAdminCancellationAlertAsync(AppointmentDto appointment)
    {
        if (_adminChatId is null || _adminChatId <= 0)
            return;

        try
        {
            var dateLabel = FormatDateLabel(appointment.StartTime);
            var alertText = $"🚫 Randevu Müşteri Tarafından İptal Edildi!\n" +
                            $"👤 {appointment.CustomerName} - {dateLabel} {appointment.StartTime:HH:mm} - {appointment.ServiceName}";

            if (!string.IsNullOrWhiteSpace(appointment.CustomerPhone))
                alertText += $"\n📞 {appointment.CustomerPhone}";

            await _bot.SendMessage(_adminChatId.Value, alertText);
            Console.WriteLine($"[Admin İptal Bildirimi] Esnafa gönderildi (RandevuId={appointment.Id})");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Admin İptal Bildirim Hatası] {ex.Message}");
        }
    }

    private async Task HandleCallbackQueryAsync(ITelegramBotClient bot, CallbackQuery callback, CancellationToken ct)
    {
        if (callback.Data is not { } data || callback.Message is not { } msg) return;

        if (data.StartsWith("busy:"))
        {
            var busyTime = data["busy:".Length..];
            await bot.AnswerCallbackQuery(
                callback.Id,
                $"⛔ {busyTime} saati dolu! Lütfen yeşil/saatli boş dilimlerden birini seçin.",
                showAlert: true,
                cancellationToken: ct);
            return;
        }

        if (data.StartsWith("slot:"))
        {
            await HandleSlotSelectionCallbackAsync(bot, callback, msg, data, ct);
            return;
        }

        var parts = data.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[1], out var appointmentId))
            return;

        var action = parts[0];
        if (action is not ("confirm" or "cancel"))
            return;

        if (_adminChatId is > 0 && callback.From.Id != _adminChatId.Value)
        {
            await bot.AnswerCallbackQuery(callback.Id, "Bu işlem sadece esnaf içindir.", showAlert: true, cancellationToken: ct);
            return;
        }

        bool isConfirm = action == "confirm";

        try
        {
            var (success, message) = isConfirm
                ? await _api.ConfirmAppointmentAsync(appointmentId)
                : await _api.CancelAppointmentAsync(appointmentId);

            if (!success)
            {
                await bot.AnswerCallbackQuery(callback.Id, $"İşlem başarısız: {message}", showAlert: true, cancellationToken: ct);
                return;
            }

            await bot.AnswerCallbackQuery(
                callback.Id,
                isConfirm ? "Randevu onaylandı ✅" : "Randevu iptal edildi ❌",
                cancellationToken: ct);

            var statusNote  = isConfirm
                ? $"✅ Esnaf tarafından onaylandı ({DateTime.Now:HH:mm})"
                : $"❌ Esnaf tarafından iptal edildi ({DateTime.Now:HH:mm})";
            var updatedText = $"{msg.Text}\n\n{statusNote}";

            await bot.EditMessageText(msg.Chat.Id, msg.MessageId, updatedText, replyMarkup: null, cancellationToken: ct);
            Console.WriteLine($"[Admin İşlem] RandevuId={appointmentId} -> {action}");

            await NotifyCustomerStatusAsync(appointmentId, isConfirm, ct);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Callback Hatası] {ex.Message}");
            await bot.AnswerCallbackQuery(callback.Id, "Bir hata oluştu.", showAlert: true, cancellationToken: ct);
        }
    }

    private async Task HandleSlotSelectionCallbackAsync(
        ITelegramBotClient bot,
        CallbackQuery      callback,
        Message            msg,
        string             data,
        CancellationToken  ct)
    {
        var parts = data.Split(':');
        if (parts.Length != 3 ||
            !int.TryParse(parts[1], out var serviceId) ||
            !DateTime.TryParseExact(parts[2], "yyyyMMddHHmm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var selectedTime))
        {
            await bot.AnswerCallbackQuery(callback.Id, "Saat bilgisi okunamadı.", cancellationToken: ct);
            return;
        }

        var chatId = msg.Chat.Id;

        try
        {
            await bot.AnswerCallbackQuery(callback.Id, $"{selectedTime:HH:mm} seçildi 👍", cancellationToken: ct);

            // Aynı saat listesine tekrar tıklanmasın diye butonları temizle
            try { await bot.EditMessageReplyMarkup(chatId, msg.MessageId, replyMarkup: null, cancellationToken: ct); }
            catch { /* Mesaj eskimiş veya zaten temizlenmiş olabilir */ }

            await bot.SendChatAction(chatId, ChatAction.Typing, cancellationToken: ct);

            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Saat Butonu ({chatId}): HizmetId={serviceId}, {selectedTime:yyyy-MM-dd HH:mm}");

            var prompt = $"Saat {selectedTime:HH:mm} ({selectedTime:yyyy-MM-dd}) için randevu almak istiyorum (Hizmet ID: {serviceId}).";
            var aiResult = await HandleAiAsync(chatId, prompt);
            await SendAiReplyAsync(bot, chatId, aiResult, ct);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Saat Seçim Hatası] {ex.Message}");
            await bot.SendMessage(chatId, "⚠️ Saat seçilirken bir hata oluştu. Lütfen saati yazarak deneyin.", cancellationToken: ct);
        }
    }

    private async Task NotifyCustomerStatusAsync(int appointmentId, bool isConfirmed, CancellationToken ct)
    {
        if (!_appointmentCustomerChats.TryGetValue(appointmentId, out var customerChatId))
            return;

        try
        {
            var appt = await _api.GetAppointmentByIdAsync(appointmentId);
            string detailLine = appt is not null
                ? $"\n💈 {appt.ServiceName}\n📅 {FormatDateLabel(appt.StartTime)} {appt.StartTime:HH:mm}"
                : string.Empty;

            var customerText = isConfirmed
                ? $"✅ Randevunuz esnaf tarafından ONAYLANDI!{detailLine}"
                : $"❌ Randevunuz esnaf tarafından iptal edildi.{detailLine}\nYeni bir saat seçmek isterseniz bana yazabilirsiniz.";

            await _bot.SendMessage(customerChatId, customerText, cancellationToken: ct);
            Console.WriteLine($"[Müşteri Bildirim] ChatId={customerChatId}, RandevuId={appointmentId}, Onay={isConfirmed}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Müşteri Bildirim Hatası] {ex.Message}");
        }
    }

    private static string FormatDateLabel(DateTime startTime)
    {
        var date = startTime.Date;
        if (date == DateTime.Today) return "Bugün";
        if (date == DateTime.Today.AddDays(1)) return "Yarın";
        return startTime.ToString("dd.MM.yyyy");
    }

    // ── Hata Handler ──────────────────────────────────────────────────────────

    private static Task HandleErrorAsync(ITelegramBotClient bot, Exception ex, CancellationToken ct)
    {
        var msg = ex switch
        {
            ApiRequestException api => $"Telegram API [{api.ErrorCode}]: {api.Message}",
            _                       => ex.ToString()
        };
        Console.WriteLine($"[Polling Hatası] {msg}");
        return Task.CompletedTask;
    }
}
