# TermBook — Randevu & Hizmet Yönetim Sistemi & Berber Randevu Sistemi

ASP.NET Core 8 Web API + Entity Framework Core (SQLite)

## 📁 Klasör Yapısı

```
TermBOOK/
├── README.md
└── TermBook.API/
    ├── Controllers/
    │   ├── ServicesController.cs      ← Hizmet CRUD
    │   └── AppointmentsController.cs  ← Randevu + müsait saat
    ├── Data/
    │   ├── AppDbContext.cs
    │   └── Migrations/                ← (dotnet ef ile üretilir)
    ├── DTOs/
    │   ├── ServiceDtos.cs             ← ServiceCreateDto, ServiceDto
    │   └── AppointmentDtos.cs         ← AppointmentCreateDto, AppointmentDto, AvailableSlotDto
    ├── Models/
    │   ├── Service.cs
    │   ├── Appointment.cs             ← AppointmentStatus enum dahil
    │   └── BusinessConfig.cs
    ├── Services/
    │   └── AvailabilityService.cs     ← IAvailabilityService + impl.
    ├── Program.cs                     ← Seed Data dahil
    ├── appsettings.json
    └── TermBook.API.csproj
```

## 🚀 Kurulum & Çalıştırma

```bash
# 1. Proje klasörüne gir
cd TermBook.API

# 2. Bağımlılıkları yükle
dotnet restore

# 3. EF Core araçlarını yükle (bir kez gerekli)
dotnet tool install --global dotnet-ef

# 4. Migration oluştur
dotnet ef migrations add InitialCreate --output-dir Data/Migrations

# 5. Veritabanını oluştur
dotnet ef database update

# 6. Uygulamayı çalıştır (Seed Data otomatik yüklenir)
dotnet run
```

Swagger UI: `https://localhost:{PORT}/swagger`

---

## 🌐 API Endpoint Özeti

### Hizmetler `/api/services`
| Metod | Yol | Açıklama |
|-------|-----|----------|
| GET | `/api/services` | Tüm hizmetleri listele |
| GET | `/api/services/{id}` | Tek hizmet |
| POST | `/api/services` | Yeni hizmet ekle |
| DELETE | `/api/services/{id}` | Hizmet sil (aktif randevu yoksa) |

### Randevular `/api/appointments`
| Metod | Yol | Açıklama |
|-------|-----|----------|
| GET | `/api/appointments` | Tüm randevular (opsiyonel `?date=YYYY-MM-DD`) |
| GET | `/api/appointments/{id}` | Tek randevu |
| GET | `/api/appointments/available?date=&serviceId=` | Müsait saatler |
| POST | `/api/appointments` | Yeni randevu oluştur |
| PATCH | `/api/appointments/{id}/cancel` | Randevu iptal |
| PATCH | `/api/appointments/{id}/confirm` | Randevu onayla |

---

## 🗂️ Entity Özeti

| Entity | Alanlar |
|--------|---------|
| `Service` | Id, Name, DurationMinutes, Price |
| `Appointment` | Id, CustomerName, CustomerPhone, ServiceId, StartTime, EndTime, Status |
| `BusinessConfig` | Id, BusinessName, OpeningTime, ClosingTime, SlotIntervalMinutes |

## 🔜 Sonraki Adımlar

- [ ] FluentValidation ile giriş doğrulaması
- [ ] Global Exception Middleware
- [ ] Çoklu şube (Branch) desteği
- [ ] Authentication / Authorization
