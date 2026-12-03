using Microsoft.EntityFrameworkCore;
using ServerInfraValidator.Models;

namespace ServerInfraValidator.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Datacenter> Datacenters { get; set; }
        public DbSet<Rack> Racks { get; set; }
        public DbSet<Device> Devices { get; set; }
        public DbSet<DeviceTemplate> DeviceTemplates { get; set; }
        public DbSet<PowerConnection> PowerConnections { get; set; }
        public DbSet<NetworkConnection> NetworkConnections { get; set; }

        // [AI: Gemini] Konsultacja konfiguracji kluczy obcych (DeleteBehavior.Restrict) w celu obejścia ograniczeń kaskadowego usuwania w SQL Server.
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<NetworkConnection>()
                .HasOne(n => n.SourceDevice)
                .WithMany()
                .HasForeignKey(n => n.SourceDeviceId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<NetworkConnection>()
                .HasOne(n => n.TargetDevice)
                .WithMany()
                .HasForeignKey(n => n.TargetDeviceId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PowerConnection>()
                .HasOne(p => p.ConsumerDevice)
                .WithMany()
                .HasForeignKey(p => p.ConsumerDeviceId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PowerConnection>()
                .HasOne(p => p.ProviderDevice)
                .WithMany()
                .HasForeignKey(p => p.ProviderDeviceId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}