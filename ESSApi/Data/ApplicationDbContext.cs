using ESSApi.Models;
using Microsoft.EntityFrameworkCore;

namespace ESSApi.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users => Set<User>();
        public DbSet<Office> Offices => Set<Office>();
        public DbSet<Attendance> Attendances => Set<Attendance>();
        public DbSet<Outofoffice> Outofoffices => Set<Outofoffice>();
        public DbSet<Leave> Leaves => Set<Leave>();
        public DbSet<Hierarchy> Hierarchies => Set<Hierarchy>();
        public DbSet<Overtime> Overtimes => Set<Overtime>();
        public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
        public DbSet<Notification> Notifications => Set<Notification>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ===== Office =====
            modelBuilder.Entity<Office>(e =>
            {
                e.HasKey(o => o.Id);
                e.Property(o => o.OfficeName).HasMaxLength(200).IsRequired();
            });

            // ===== User =====
            modelBuilder.Entity<User>(e =>
            {
                e.HasKey(u => u.Id);
                e.Property(u => u.EmployeeCode).HasMaxLength(50).IsRequired();
                e.Property(u => u.FullName).HasMaxLength(200).IsRequired();
                e.Property(u => u.Email).HasMaxLength(200).IsRequired();
                e.Property(u => u.PhoneNumber).HasMaxLength(30);
                e.Property(u => u.Department).HasMaxLength(100);
                e.Property(u => u.Position).HasMaxLength(100);
                e.Property(u => u.ProfilePhotoUrl).HasMaxLength(500);
                e.Property(u => u.ProfilePhotoPublicId).HasMaxLength(300);

                // relasi User -> Office
                // ❗ Jangan cascade, supaya tidak bikin multiple cascade path
                e.HasOne(u => u.Office)
                 .WithMany(o => o.Users)
                 .HasForeignKey(u => u.OfficeId)
                 .OnDelete(DeleteBehavior.Restrict);

                e.HasMany(u => u.RefreshTokens)
                 .WithOne(t => t.User)
                 .HasForeignKey(t => t.UserId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            // ===== Notification =====
            modelBuilder.Entity<Notification>(e =>
            {
                e.HasKey(n => n.Id);
                e.Property(n => n.Type).HasMaxLength(40).IsRequired();
                e.Property(n => n.Title).HasMaxLength(160).IsRequired();
                e.Property(n => n.Message).HasMaxLength(1000).IsRequired();
                e.Property(n => n.ReferenceType).HasMaxLength(60);
                e.HasIndex(n => new { n.UserId, n.IsArchived, n.CreatedAt });

                e.HasOne(n => n.User)
                 .WithMany()
                 .HasForeignKey(n => n.UserId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            // ===== Refresh Token =====
            modelBuilder.Entity<RefreshToken>(e =>
            {
                e.HasKey(t => t.Id);
                e.Property(t => t.Token).HasMaxLength(200).IsRequired();
                e.HasIndex(t => t.Token).IsUnique();
            });

            // ===== Attendance =====
            modelBuilder.Entity<Attendance>(e =>
            {
                e.HasKey(a => a.Id);

                // Kalau user dihapus, attendance boleh ikut kehapus → boleh cascade
                e.HasOne(a => a.User)
                 .WithMany()
                 .HasForeignKey(a => a.UserId)
                 .OnDelete(DeleteBehavior.Cascade);

                // Relasi ke Office: jangan cascade lagi (biar nggak double path)
                e.HasOne(a => a.Office)
                 .WithMany()
                 .HasForeignKey(a => a.OfficeId)
                 .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}
