using Microsoft.EntityFrameworkCore;
using TermBook.API.Data;
using TermBook.API.Models;
using TermBook.API.Services;

var builder = WebApplication.CreateBuilder(args);

// ── Servisler ─────────────────────────────────────────────────────────────────

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "TermBook API", Version = "v1" });
});

// SQLite veritabanı
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("DefaultConnection")
        ?? "Data Source=termbook.db"));

// Uygulama servisleri
builder.Services.AddScoped<IAvailabilityService, AvailabilityService>();

// ── Uygulama ─────────────────────────────────────────────────────────────────

var app = builder.Build();

// Veritabanını oluştur + Seed Data yükle
await SeedDatabase(app);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();

// ── Seed Data ─────────────────────────────────────────────────────────────────

static async Task SeedDatabase(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    // Bekleyen migration varsa uygula (migration yoksa sadece DB oluşturur)
    await db.Database.MigrateAsync();

    // ── BusinessConfig ────────────────────────────────────────────────────────
    if (!await db.BusinessConfigs.AnyAsync())
    {
        db.BusinessConfigs.Add(new BusinessConfig
        {
            BusinessName      = "TermBook Kuaför Salonu",
            OpeningTime       = new TimeSpan(9, 0, 0),   // 09:00
            ClosingTime       = new TimeSpan(19, 0, 0),  // 19:00
            SlotIntervalMinutes = 15
        });

        await db.SaveChangesAsync();
        Console.WriteLine("[Seed] BusinessConfig eklendi.");
    }

    // ── Services ──────────────────────────────────────────────────────────────
    if (!await db.Services.AnyAsync())
    {
        db.Services.AddRange(
            new Service { Name = "Saç Kesimi",   DurationMinutes = 30, Price = 150m },
            new Service { Name = "Sakal Tıraşı", DurationMinutes = 20, Price = 100m },
            new Service { Name = "Cilt Bakımı",  DurationMinutes = 60, Price = 350m }
        );

        await db.SaveChangesAsync();
        Console.WriteLine("[Seed] 3 örnek hizmet eklendi.");
    }
}
