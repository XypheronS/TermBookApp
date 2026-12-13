using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TermBook.Bot.Models;

namespace TermBook.Bot.Services;

/// <summary>
/// Gemini REST API (v1beta/generateContent) ile function calling yapan AI asistan servisi.
/// Auth: ?key=API_KEY (Bearer header kullanılmaz)
/// </summary>
public class GeminiService
{
    private readonly HttpClient        _http;
    private readonly string            _apiKey;
    private readonly string            _model;
    private readonly TermBookApiClient _api;

    /// <summary>Yeni randevu oluşturulduğunda tetiklenir (randevu, hizmet fiyatı, müşteri chatId).</summary>
    public event Func<AppointmentDto, decimal?, long?, Task>? OnAppointmentCreated;

    /// <summary>Müşteri randevusunu iptal ettiğinde tetiklenir.</summary>
    public event Func<AppointmentDto, Task>? OnAppointmentCancelled;

    private static readonly JsonSerializerOptions _jsonOpts = new()
    {
        PropertyNamingPolicy   = JsonNamingPolicy.CamelCase,
        WriteIndented          = false,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private static string BuildSystemInstruction(CustomerDto? knownCustomer)
    {
        var basePrompt =
            "Sen TermBook Kuaför & Güzellik Salonu'nun güler yüzlü, sıcakkanlı ve pratik dijital asistanısın.\n" +
            "Müşterilerle mahalledeki samimi, saygılı ve güven veren bir esnaf gibi doğal Türkçe ile konuş ('Hoş geldiniz', 'Memnuniyetle', 'Hemen bakalım' gibi sıcak bir üslup kullan; robotik olma).\n" +
            $"Bugünün tarihi: {DateTime.Now:yyyy-MM-dd} (Şu anki saat: {DateTime.Now:HH:mm}).\n" +
            "Çalışma saatleri 09:00 - 19:00 arasındadır. GetAvailableSlots'tan dönen saatleri saat dilimi çevirmeden aynen kullan (örn: 14:30 için 2026-12-07T14:30:00Z).\n\n" +
            "RANDEVU ALMA AKIŞI (KESİNLİKLE UY):\n" +
            "1. Önce GetServices ve GetAvailableSlots ile gerçek müsaitliği kontrol et — asla tahmin etme.\n" +
            "2. Müşteri hizmet veya saat belirtmediyse sıcak bir şekilde yönlendir; müsait saatleri GetAvailableSlots ile çekip özetle ve hem yazarak hem de mesajın altındaki saat butonlarına dokunarak kolayca saat seçebileceğini söyle.\n" +
            "3. CreateAppointment çağırmadan ÖNCE müşteriden şu 4 bilginin TAMAMINI açıkça almış olmalısın:\n" +
            "   - Hizmet türü\n" +
            "   - Tarih ve net saat\n" +
            "   - Müşterinin gerçek Adı Soyadı\n" +
            "   - Müşterinin gerçek Telefon Numarası (en az 10 hane)\n" +
            "4. Ad-soyad veya telefon numarası eksikse ASLA 'Müşteri', 'Misafir', '05550000000' gibi sahte değer uydurma; nazikçe müşteriden iste.\n" +
            "5. Randevu oluşturulduğunda müşteriye randevu numarasını (#id) ver, talebinin alındığını ve esnafımız onayladığında ya da iptal ettiğinde buradan anında haber verileceğini söyle.\n\n" +
            "RANDEVU İPTAL AKIŞI:\n" +
            "1. Müşteri randevusunu iptal etmek isterse önce FindMyAppointments ile aktif (Pending/Confirmed) randevularını kontrol et.\n" +
            "2. Kayıtlı müşteri değilse nazikçe telefon numarasını (veya adını) sor, sonra FindMyAppointments ile bul ve detayları paylaş.\n" +
            "3. Müşteri teyit ettiğinde CancelAppointment ile iptal et; esnafımıza otomatik bilgi gideceğini söyle.\n\n" +
            "MÜŞTERİ KAYIT AKIŞI:\n" +
            "- Müşteri 'kaydolmak istiyorum', 'beni kaydet' veya 'bilgilerimi güncelle' derse gerçek Ad Soyad ve Telefon Numarasını alıp RegisterCustomer aracını çağır.";

        if (knownCustomer is null)
            return basePrompt;

        return basePrompt +
            "\n\nKAYITLI MÜŞTERİ HAFIZASI (ÇOK ÖNEMLİ):\n" +
            $"Bu müşteri sistemimizde zaten kayıtlı! Adı Soyadı: '{knownCustomer.FullName}', Telefonu: '{knownCustomer.Phone}'.\n" +
            $"- Müşteriyi her zaman ismiyle sıcak bir şekilde tanı ve hitap et (örneğin 'Tekrar hoş geldiniz {knownCustomer.FullName}!' veya adıyla hitap et).\n" +
            "- Müşteriden TEKRAR adını veya telefon numarasını SORMA; randevu alırken doğrudan kayıtlı bilgilerini kullan (müşteri farklı biri adına randevu almak istediğini belirtirse hariç).\n" +
            "- Müşteri 'randevumu iptal et' dediğinde telefon numarası sormadan doğrudan FindMyAppointments aracını çağırarak kendi aktif randevusunu bul!";
    }

    // ── Tool şeması (generateContent API formatı) ─────────────────────────────

    private static object BuildFunctionDeclarations() => new object[]
    {
        new
        {
            name        = "GetServices",
            description = "Mevcut tüm hizmetleri (ad, süre, fiyat) listeler.",
            parameters  = new
            {
                type       = "object",
                properties = new { },
                required   = Array.Empty<string>()
            }
        },
        new
        {
            name        = "GetAvailableSlots",
            description = "Belirli bir tarih ve hizmet ID'si için müsait saat dilimlerini getirir.",
            parameters  = new
            {
                type = "object",
                properties = new
                {
                    date      = new { type = "string",  description = "Tarih, yyyy-MM-dd formatında (örn: 2026-11-20)" },
                    serviceId = new { type = "integer", description = "Hizmet ID'si (GetServices'ten alınan id)" }
                },
                required = new[] { "date", "serviceId" }
            }
        },
        new
        {
            name        = "CreateAppointment",
            description = "Yeni randevu oluşturur. SADECE müşteri gerçek ad-soyad, telefon numarası, hizmet ve net saat verdikten sonra çağır.",
            parameters  = new
            {
                type = "object",
                properties = new
                {
                    customerName  = new { type = "string",  description = "Müşterinin adı soyadı" },
                    customerPhone = new { type = "string",  description = "Müşterinin telefon numarası" },
                    serviceId     = new { type = "integer", description = "Hizmet ID'si" },
                    startTime     = new { type = "string",  description = "Başlangıç saati, GetAvailableSlots'tan alınan ISO 8601 formatı (örn: 2026-12-07T14:30:00Z)" }
                },
                required = new[] { "customerName", "customerPhone", "serviceId", "startTime" }
            }
        },
        new
        {
            name        = "FindMyAppointments",
            description = "Müşterinin telefon numarası veya adına göre aktif (Pending veya Confirmed) randevularını listeler.",
            parameters  = new
            {
                type = "object",
                properties = new
                {
                    customerPhone = new { type = "string", description = "Müşterinin telefon numarası (tercih edilen)" },
                    customerName  = new { type = "string", description = "Telefon yoksa müşterinin adı soyadı" }
                },
                required = Array.Empty<string>()
            }
        },
        new
        {
            name        = "CancelAppointment",
            description = "Belirtilen randevuyu iptal eder ve esnafa bildirim gönderir. Önce FindMyAppointments ile randevuyu doğrula.",
            parameters  = new
            {
                type = "object",
                properties = new
                {
                    appointmentId = new { type = "integer", description = "İptal edilecek randevunun ID numarası" },
                    customerPhone = new { type = "string",  description = "Doğrulama için müşterinin telefon numarası" }
                },
                required = new[] { "appointmentId" }
            }
        },
        new
        {
            name        = "RegisterCustomer",
            description = "Müşterinin ad-soyad ve telefon numarasını kalıcı müşteri profiline kaydeder veya günceller.",
            parameters  = new
            {
                type = "object",
                properties = new
                {
                    fullName = new { type = "string", description = "Müşterinin gerçek adı soyadı" },
                    phone    = new { type = "string", description = "Müşterinin gerçek telefon numarası (en az 10 hane)" }
                },
                required = new[] { "fullName", "phone" }
            }
        }
    };

    public GeminiService(string apiKey, string model, string baseUrl, TermBookApiClient api)
    {
        _apiKey = apiKey;
        _model  = model;
        _api    = api;
        // Sadece ?key= ile auth — Bearer header YOK
        _http = new HttpClient
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/"),
            Timeout     = TimeSpan.FromSeconds(45)
        };
    }

    // ── Ana konuşma metodu ────────────────────────────────────────────────────

    private sealed class TurnSlotContext
    {
        public List<SuggestedSlotOption> SuggestedSlots { get; } = new();
        public bool AppointmentMutated { get; set; }
    }

    public async Task<AiChatResult> ChatAsync(JsonArray history, string userMessage, long? customerChatId = null)
    {
        int initialCount = history.Count;

        CustomerDto? knownCustomer = null;
        if (customerChatId is > 0)
        {
            try { knownCustomer = await _api.GetCustomerByChatIdAsync(customerChatId.Value); }
            catch (Exception ex) { Console.WriteLine($"[Müşteri Hafıza Hatası] {ex.Message}"); }
        }

        // Kullanıcı mesajını geçmişe ekle
        history.Add(new JsonObject
        {
            ["role"]  = "user",
            ["parts"] = new JsonArray { new JsonObject { ["text"] = userMessage } }
        });

        try
        {
            return await RunToolLoopAsync(history, initialCount, customerChatId, knownCustomer);
        }
        catch
        {
            RollbackHistory(history, initialCount);
            throw;
        }
    }

    private static void RollbackHistory(JsonArray history, int targetCount)
    {
        while (history.Count > targetCount)
            history.RemoveAt(history.Count - 1);
    }

    private async Task<AiChatResult> RunToolLoopAsync(
        JsonArray    history,
        int          initialCount,
        long?        customerChatId,
        CustomerDto? knownCustomer)
    {
        var slotCtx  = new TurnSlotContext();
        int maxLoops = 5;
        while (maxLoops-- > 0)
        {
            // contents: history'yi object[] olarak gönder
            var contentsJson = history.ToJsonString();
            var contentsArr  = JsonSerializer.Deserialize<object[]>(contentsJson) ?? Array.Empty<object>();

            var requestBody = new
            {
                system_instruction = new
                {
                    parts = new[] { new { text = BuildSystemInstruction(knownCustomer) } }
                },
                contents          = contentsArr,
                tools             = new[] { new { functionDeclarations = BuildFunctionDeclarations() } },
                generation_config = new { temperature = 0.7 }
            };

            var modelName = _model.StartsWith("models/") ? _model[7..] : _model;
            var url       = $"v1beta/models/{modelName}:generateContent?key={_apiKey}";
            var json      = JsonSerializer.Serialize(requestBody, _jsonOpts);
            var content   = new StringContent(json, Encoding.UTF8, "application/json");

            Console.WriteLine($"[Gemini] İstek → {modelName}, history={history.Count} mesaj");

            HttpResponseMessage httpResp;
            string              body;

            try
            {
                httpResp = await _http.PostAsync(url, content);
                body     = await httpResp.Content.ReadAsStringAsync();
            }
            catch (TaskCanceledException)
            {
                Console.WriteLine("[Gemini] Zaman aşımı (45s)");
                RollbackHistory(history, initialCount);
                return new AiChatResult("AI yanıt vermedi (zaman aşımı). Lütfen tekrar deneyin.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Gemini HTTP Hatası] {ex.Message}");
                RollbackHistory(history, initialCount);
                return new AiChatResult("API'ye bağlanırken hata oluştu.");
            }

            if (!httpResp.IsSuccessStatusCode)
            {
                Console.WriteLine($"[Gemini API Hatası] HTTP {(int)httpResp.StatusCode}");
                Console.WriteLine($"[Gemini Yanıt] {body}");
                RollbackHistory(history, initialCount);
                return new AiChatResult($"AI servisinde hata (HTTP {(int)httpResp.StatusCode}). Lütfen tekrar deneyin.");
            }

            JsonNode? root;
            try { root = JsonNode.Parse(body); }
            catch
            {
                Console.WriteLine($"[Gemini Parse Hatası] {body}");
                RollbackHistory(history, initialCount);
                return new AiChatResult("Yanıt işlenirken hata oluştu.");
            }

            var candidate = root?["candidates"]?[0];
            var parts     = candidate?["content"]?["parts"];

            if (parts == null)
            {
                // Belki finishReason = SAFETY veya başka neden
                var reason = candidate?["finishReason"]?.GetValue<string>() ?? "UNKNOWN";
                Console.WriteLine($"[Gemini] parts null, finishReason={reason}\n{body}");
                RollbackHistory(history, initialCount);
                return new AiChatResult("Yanıt alınamadı.");
            }

            // Modelin yanıtını geçmişe ekle
            history.Add(JsonNode.Parse(candidate!["content"]!.ToJsonString())!);

            // FunctionCall var mı?
            var functionCalls = parts.AsArray()
                .Where(p => p?["functionCall"] != null)
                .Select(p => p!["functionCall"]!)
                .ToList();

            if (functionCalls.Count == 0)
            {
                // Metin yanıtı
                var text = parts.AsArray()
                    .Where(p => p?["text"] != null)
                    .Select(p => p!["text"]!.GetValue<string>())
                    .FirstOrDefault();

                var suggested = !slotCtx.AppointmentMutated && slotCtx.SuggestedSlots.Count > 0
                    ? slotCtx.SuggestedSlots
                    : null;

                return new AiChatResult(text ?? "Yanıt alınamadı.", suggested);
            }

            // Tool'ları çalıştır
            var responseParts = new JsonArray();

            foreach (var fc in functionCalls)
            {
                var funcName = fc["name"]?.GetValue<string>() ?? "";
                var funcId   = fc["id"]?.GetValue<string>();
                var funcArgs = fc["args"] as JsonObject ?? new JsonObject();

                Console.WriteLine($"[Tool Çağrısı] {funcName}({funcArgs.ToJsonString()})");

                var toolResult = await ExecuteToolAsync(funcName, funcArgs, customerChatId, knownCustomer, slotCtx);

                Console.WriteLine($"[Tool Sonucu] {funcName} → {toolResult[..Math.Min(150, toolResult.Length)]}");

                var fnResponse = new JsonObject
                {
                    ["name"]     = funcName,
                    ["response"] = JsonNode.Parse(toolResult)
                };
                if (!string.IsNullOrEmpty(funcId))
                    fnResponse["id"] = funcId;

                responseParts.Add(new JsonObject
                {
                    ["functionResponse"] = fnResponse
                });
            }

            // Tool sonuçlarını history'e ekle (role: "user")
            history.Add(new JsonObject
            {
                ["role"]  = "user",
                ["parts"] = responseParts
            });
        }

        return new AiChatResult("Çok fazla adım gerekti. Lütfen isteğinizi basitleştirin.");
    }

    // ── Tool çalıştırıcı ─────────────────────────────────────────────────────

    private async Task<string> ExecuteToolAsync(
        string          name,
        JsonObject      args,
        long?           customerChatId,
        CustomerDto?    knownCustomer,
        TurnSlotContext slotCtx)
    {
        try
        {
            return name switch
            {
                "GetServices"        => await GetServicesToolAsync(),
                "GetAvailableSlots"  => await GetAvailableSlotsToolAsync(args, slotCtx),
                "CreateAppointment"  => await CreateAppointmentToolAsync(args, customerChatId, knownCustomer, slotCtx),
                "FindMyAppointments" => await FindMyAppointmentsToolAsync(args, customerChatId),
                "CancelAppointment"  => await CancelAppointmentToolAsync(args, customerChatId, slotCtx),
                "RegisterCustomer"   => await RegisterCustomerToolAsync(args, customerChatId),
                _                    => Js(new { error = $"Bilinmeyen tool: {name}" })
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Tool Hata] {name}: {ex.Message}");
            return Js(new { error = ex.Message });
        }
    }

    private async Task<string> GetServicesToolAsync()
    {
        var list = await _api.GetServicesAsync();
        return Js(new
        {
            services = list.Select(s => new { id = s.Id, name = s.Name, durationMinutes = s.DurationMinutes, price = s.Price })
        });
    }

    private async Task<string> GetAvailableSlotsToolAsync(JsonObject args, TurnSlotContext slotCtx)
    {
        var dateStr   = args["date"]?.GetValue<string>() ?? DateTime.Today.AddDays(1).ToString("yyyy-MM-dd");
        var serviceId = args["serviceId"]?.GetValue<int>() ?? 1;
        var date      = DateOnly.Parse(dateStr);
        var schedule  = await _api.GetDayScheduleAsync(date, serviceId);

        var services    = await _api.GetServicesAsync();
        var serviceName = services.FirstOrDefault(s => s.Id == serviceId)?.Name ?? $"Hizmet #{serviceId}";

        slotCtx.SuggestedSlots.Clear();
        slotCtx.SuggestedSlots.AddRange(
            schedule.Select(s => new SuggestedSlotOption(serviceId, serviceName, s.Start, s.IsAvailable)));

        var available = schedule.Where(s => s.IsAvailable).ToList();
        var busy      = schedule.Where(s => !s.IsAvailable).ToList();

        return Js(new
        {
            availableSlots = available.Take(50).Select(s => new
            {
                start = s.Start.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                end   = s.End.ToString("yyyy-MM-ddTHH:mm:ssZ")
            }),
            busySlots = busy.Take(50).Select(s => new
            {
                start = s.Start.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                end   = s.End.ToString("yyyy-MM-ddTHH:mm:ssZ")
            }),
            availableCount = available.Count,
            busyCount      = busy.Count
        });
    }

    private static readonly HashSet<string> _placeholderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "müşteri", "musteri", "misafir", "belirtilmedi", "bilinmiyor",
        "yok", "test", "ad soyad", "user", "anonymous", "isim", "name"
    };

    private static readonly HashSet<string> _fakePhones = new()
    {
        "05550000000", "5550000000", "05555555555", "5555555555",
        "05000000000", "5000000000", "05320000000", "05551234567",
        "5551234567",  "1234567890", "0123456789",  "0000000000"
    };

    internal static string? ValidateCustomerIdentity(string fullName, string phone)
    {
        if (fullName.Length < 2 || _placeholderNames.Contains(fullName))
            return "Müşterinin gerçek adı ve soyadı alınmadan işlem yapılamaz. Lütfen müşteriye ad-soyadını sor.";

        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.Length < 10 || digits.Distinct().Count() <= 2 || _fakePhones.Contains(digits))
            return "Müşterinin geçerli telefon numarası (en az 10 rakam) alınmadan işlem yapılamaz. Lütfen müşteriden telefon numarasını iste.";

        return null;
    }

    private async Task<string> RegisterCustomerToolAsync(JsonObject args, long? customerChatId)
    {
        var fullName = (args["fullName"]?.GetValue<string>() ?? "").Trim();
        var phone    = (args["phone"]?.GetValue<string>()    ?? "").Trim();

        if (ValidateCustomerIdentity(fullName, phone) is { } validationError)
            return Js(new { success = false, error = validationError });

        var (success, message, data) = await _api.UpsertCustomerAsync(new CustomerUpsertDto(customerChatId, fullName, phone));
        return success && data is not null
            ? Js(new { success = true, customerId = data.Id, fullName = data.FullName, phone = data.Phone })
            : Js(new { success = false, error = message });
    }

    private async Task<string> CreateAppointmentToolAsync(
        JsonObject      args,
        long?           customerChatId,
        CustomerDto?    knownCustomer,
        TurnSlotContext slotCtx)
    {
        var customerName  = (args["customerName"]?.GetValue<string>()  ?? "").Trim();
        var customerPhone = (args["customerPhone"]?.GetValue<string>() ?? "").Trim();
        var serviceId     = args["serviceId"]?.GetValue<int>()        ?? 0;
        var startTimeStr  = (args["startTime"]?.GetValue<string>()     ?? "").Trim();

        // Kayıtlı müşteriyse eksik alanları profilinden tamamla
        if (knownCustomer is not null)
        {
            if (string.IsNullOrWhiteSpace(customerName) || _placeholderNames.Contains(customerName))
                customerName = knownCustomer.FullName;
            if (string.IsNullOrWhiteSpace(customerPhone))
                customerPhone = knownCustomer.Phone;
        }

        // İsim ve telefon doğrulaması (AI eksik/sahte bilgiyle randevu açamasın)
        if (ValidateCustomerIdentity(customerName, customerPhone) is { } validationError)
            return Js(new { success = false, error = validationError });

        if (!DateTime.TryParse(startTimeStr, null,
                System.Globalization.DateTimeStyles.RoundtripKind, out var parsedTime))
            return Js(new { success = false, error = $"Geçersiz tarih/saat: {startTimeStr}" });

        if (parsedTime.Hour == 0 && parsedTime.Minute == 0)
            return Js(new { success = false, error = "Randevu saati belirtilmemiş. Önce GetAvailableSlots ile müsait saatleri çek ve müşteriden saat seçmesini iste." });

        var utcStart = parsedTime.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(parsedTime, DateTimeKind.Utc)
            : parsedTime.ToUniversalTime();

        var dto    = new AppointmentCreateDto(customerName, customerPhone, serviceId, utcStart, customerChatId);
        var result = await _api.CreateAppointmentAsync(dto);

        if (result.Success && result.Data is not null)
        {
            slotCtx.AppointmentMutated = true;
            await NotifyAppointmentCreatedAsync(result.Data, customerChatId);
            return Js(new
            {
                success       = true,
                appointmentId = result.Data.Id,
                status        = result.Data.Status,
                customerName  = result.Data.CustomerName,
                serviceName   = result.Data.ServiceName,
                startTime     = result.Data.StartTime.ToString("yyyy-MM-ddTHH:mm:ssZ")
            });
        }

        return Js(new { success = false, error = result.Message });
    }

    private async Task NotifyAppointmentCreatedAsync(AppointmentDto appointment, long? customerChatId)
    {
        if (OnAppointmentCreated is null) return;
        try
        {
            var services = await _api.GetServicesAsync();
            var price    = services.FirstOrDefault(s => s.Id == appointment.ServiceId)?.Price;
            await OnAppointmentCreated.Invoke(appointment, price, customerChatId);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Admin Bildirim Hatası] {ex.Message}");
        }
    }

    private async Task<string> FindMyAppointmentsToolAsync(JsonObject args, long? customerChatId)
    {
        var phoneQuery = NormalizePhone(args["customerPhone"]?.GetValue<string>() ?? "");
        var nameQuery  = (args["customerName"]?.GetValue<string>() ?? "").Trim();

        // Kayıtlı müşteri kendi Telegram ChatId'siyle direkt kendi aktif randevularını görebilir
        if (customerChatId is > 0 && phoneQuery.Length < 4 && nameQuery.Length < 2)
        {
            var own = await _api.GetCustomerAppointmentsAsync(customerChatId.Value, activeOnly: true);
            var ownFormatted = own.Select(a => new
            {
                id           = a.Id,
                customerName = a.CustomerName,
                serviceName  = a.ServiceName,
                startTime    = a.StartTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                status       = a.Status
            }).ToList();

            if (ownFormatted.Count > 0)
                return Js(new { appointments = ownFormatted, count = ownFormatted.Count });
        }

        if (phoneQuery.Length < 4 && nameQuery.Length < 2)
        {
            if (customerChatId is > 0)
                return Js(new { appointments = Array.Empty<object>(), count = 0, message = "Aktif randevunuz bulunamadı." });

            return Js(new { success = false, error = "Randevu aramak için lütfen telefon numaranızı veya adınızı paylaşın." });
        }

        var all = await _api.GetAppointmentsAsync();
        var matches = all
            .Where(a => a.Status is "Pending" or "Confirmed")
            .Where(a =>
                (phoneQuery.Length >= 4 && NormalizePhone(a.CustomerPhone).EndsWith(phoneQuery)) ||
                (phoneQuery.Length >= 4 && phoneQuery.EndsWith(NormalizePhone(a.CustomerPhone)) && NormalizePhone(a.CustomerPhone).Length >= 4) ||
                (nameQuery.Length >= 2 && a.CustomerName.Contains(nameQuery, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(a => a.StartTime)
            .Select(a => new
            {
                id            = a.Id,
                customerName  = a.CustomerName,
                serviceName   = a.ServiceName,
                startTime     = a.StartTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                status        = a.Status
            })
            .ToList();

        return Js(new { appointments = matches, count = matches.Count });
    }

    private async Task<string> CancelAppointmentToolAsync(JsonObject args, long? customerChatId, TurnSlotContext slotCtx)
    {
        var appointmentId = args["appointmentId"]?.GetValue<int>() ?? 0;
        var phoneQuery    = NormalizePhone(args["customerPhone"]?.GetValue<string>() ?? "");

        if (appointmentId <= 0)
            return Js(new { success = false, error = "Geçersiz randevu ID." });

        var appt = await _api.GetAppointmentByIdAsync(appointmentId);
        if (appt is null)
            return Js(new { success = false, error = $"#{appointmentId} numaralı randevu bulunamadı." });

        // Kayıtlı müşteri kontrolü veya telefon doğrulaması
        if (phoneQuery.Length >= 4)
        {
            var storedPhone = NormalizePhone(appt.CustomerPhone);
            if (!storedPhone.EndsWith(phoneQuery) && !phoneQuery.EndsWith(storedPhone))
                return Js(new { success = false, error = "Telefon numarası bu randevuyla eşleşmiyor." });
        }
        else if (customerChatId is > 0)
        {
            var ownAppts = await _api.GetCustomerAppointmentsAsync(customerChatId.Value, activeOnly: true);
            if (!ownAppts.Any(a => a.Id == appointmentId))
                return Js(new { success = false, error = "Bu randevuyu iptal etmek için telefon numaranızı doğrulamanız gerekiyor." });
        }

        var (success, message) = await _api.CancelAppointmentAsync(appointmentId);
        if (!success)
            return Js(new { success = false, error = message });

        slotCtx.AppointmentMutated = true;

        if (OnAppointmentCancelled is not null)
        {
            try { await OnAppointmentCancelled.Invoke(appt); }
            catch (Exception ex) { Console.WriteLine($"[Admin İptal Bildirim Hatası] {ex.Message}"); }
        }

        return Js(new
        {
            success       = true,
            appointmentId = appt.Id,
            customerName  = appt.CustomerName,
            serviceName   = appt.ServiceName,
            startTime     = appt.StartTime.ToString("yyyy-MM-ddTHH:mm:ssZ")
        });
    }

    private static string NormalizePhone(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        // Türkiye numarası başındaki 90 veya 0'ı sadeleştir (son 10 hane)
        return digits.Length > 10 ? digits[^10..] : digits;
    }

    private static string Js(object obj) =>
        JsonSerializer.Serialize(obj, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
}
