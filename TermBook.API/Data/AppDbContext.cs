using Microsoft.EntityFrameworkCore;
using TermBook.API.Models;

namespace TermBook.API.Data;

/// <summary>
/// Uygulamanın veritabanı bağlamı.
/// EF Core Migration'ları buradan üretilir.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Service> Services => Set<Service>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<BusinessConfig> BusinessConfigs => Set<BusinessConfig>();
    public DbSet<Customer> Customers => Set<Customer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ----- Service -----
        modelBuilder.Entity<Service>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Name).IsRequired().HasMaxLength(100);
            entity.Property(s => s.Price).HasColumnType("decimal(10,2)");
        });

        // ----- Appointment -----
        modelBuilder.Entity<Appointment>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.CustomerName).IsRequired().HasMaxLength(100);
            entity.Property(a => a.CustomerPhone).IsRequired().HasMaxLength(20);

            // Service → Appointments ilişkisi (1:N)
            entity.HasOne(a => a.Service)
                  .WithMany(s => s.Appointments)
                  .HasForeignKey(a => a.ServiceId)
                  .OnDelete(DeleteBehavior.Restrict);

            // Customer → Appointments ilişkisi (1:N, opsiyonel)
            entity.HasOne(a => a.Customer)
                  .WithMany(c => c.Appointments)
                  .HasForeignKey(a => a.CustomerId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        // ----- Customer -----
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.HasIndex(c => c.TelegramChatId).IsUnique();
            entity.Property(c => c.FullName).IsRequired().HasMaxLength(100);
            entity.Property(c => c.Phone).IsRequired().HasMaxLength(20);
        });

        // ----- BusinessConfig -----
        modelBuilder.Entity<BusinessConfig>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.BusinessName).IsRequired().HasMaxLength(150);
        });
    }
}

