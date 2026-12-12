using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Identity.Models;

namespace currentweather.Models
{
    public partial class CurrentWeatherContext : IdentityDbContext<AppUser>
    {
        public IConfiguration Configuration { get; }

        public CurrentWeatherContext(DbContextOptions<CurrentWeatherContext> options, IConfiguration configuration) : base(options)
        {
            Configuration = configuration;
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if (!optionsBuilder.IsConfigured)
            {
                optionsBuilder.UseSqlServer(Configuration.GetConnectionString("DefaultConnection"));
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<AppUser>().Property(p => p.Id).ValueGeneratedOnAdd();

            modelBuilder.Entity<doc_document>(entity =>
            {
                entity.Property(e => e.url).IsUnicode(false);
            });

            modelBuilder.Entity<ker_reference>(entity =>
            {
                entity.HasIndex(e => new { e.id, e.reftabnm, e.namenm })
                    .HasName("UQ__ker_refe__9A5F5B8BFCAC0E20")
                    .IsUnique();

                entity.Property(e => e.namenm)
                    .HasMaxLength(50)
                    .IsUnicode(false);

                entity.Property(e => e.reftabnm)
                    .HasMaxLength(50)
                    .IsUnicode(false);
            });

            modelBuilder.Entity<ker_reftab>(entity =>
            {
                entity.HasIndex(e => new { e.id, e.reftabnm })
                    .HasName("UQ__ker_reft__7AFB89079E5D66BB")
                    .IsUnique();

                entity.Property(e => e.reftabnm)
                    .HasMaxLength(50)
                    .IsUnicode(false);
            });

            modelBuilder.Entity<iot_device>(entity =>
            {
                entity.Property(e => e.devicecategorynm)
                    .IsRequired()
                    .HasMaxLength(50)
                    .IsUnicode(false)
                    .HasComment("Device category (SENSOR, DRIVER)");

                entity.Property(e => e.code)
                    .IsRequired()
                    .HasMaxLength(50)
                    .IsUnicode(false);

                entity.Property(e => e.devicetypenm)
                    .IsRequired()
                    .HasMaxLength(50)
                    .IsUnicode(false);

                entity.Property(e => e.locationnm)
                    .HasMaxLength(50)
                    .IsUnicode(false);

                entity.Property(e => e.unitnm)
                    .HasMaxLength(50)
                    .IsUnicode(false);

                entity.HasOne(d => d.masterdevice)
                    .WithMany(p => p.iot_subdevice)
                    .HasForeignKey(d => d.masterdeviceid)
                    .HasConstraintName("iot_masterdevice_fk");
            });

            modelBuilder.Entity<iot_sample>(entity =>
            {
                entity.HasIndex(e => e.calendardayid)
                    .HasName("IX_Relationship3");

                entity.HasIndex(e => e.deviceid)
                    .HasName("IX_Relationship2");

                entity.Property(e => e.value).HasColumnType("numeric(18, 6)");

                entity.HasOne(d => d.calendarday)
                    .WithMany(p => p.iot_sample)
                    .HasForeignKey(d => d.calendardayid)
                    .OnDelete(DeleteBehavior.SetNull)
                    .HasConstraintName("iot_samplecalendarday_fk");

                entity.HasOne(d => d.device)
                    .WithMany(p => p.iot_sample)
                    .HasForeignKey(d => d.deviceid)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("iot_devicesample_fk");
            });

            modelBuilder.Entity<iot_task>(entity =>
            {
                entity.HasIndex(e => e.deviceid)
                    .HasName("IX_Relationship1");

                entity.Property(e => e.command)
                    .IsRequired()
                    .IsUnicode(false);

                entity.Property(e => e.taskstatusnm)
                    .IsRequired()
                    .HasMaxLength(50)
                    .IsUnicode(false);

                entity.HasOne(d => d.device)
                    .WithMany(p => p.iot_task)
                    .HasForeignKey(d => d.deviceid)
                    .HasConstraintName("iot_devicetask_fk");
            });

            modelBuilder.Entity<iot_weatherforecast>(entity =>
            {
                entity.HasIndex(e => e.calendardayid)
                    .HasName("IX_Relationship5");

                entity.Property(e => e.locationnm)
                    .IsRequired()
                    .HasMaxLength(50)
                    .IsUnicode(false);

                entity.HasOne(d => d.calendarday)
                    .WithMany(p => p.iot_weatherforecast)
                    .HasForeignKey(d => d.calendardayid)
                    .OnDelete(DeleteBehavior.SetNull)
                    .HasConstraintName("iot_calendardayweatherforecast_fk");
            });

            modelBuilder.Entity<iot_calendarday>(entity =>
            {
                entity.Property(e => e.date)
                    .IsRequired()
                    .HasMaxLength(10)
                    .IsUnicode(false);
            });

            modelBuilder.Entity<iot_log>(entity =>
            {
                entity.HasIndex(e => e.calendardayid)
                    .HasName("IX_Relationship7");

                entity.HasIndex(e => e.deviceid)
                    .HasName("IX_Relationship6");

                entity.HasOne(d => d.calendarday)
                    .WithMany(p => p.iot_log)
                    .HasForeignKey(d => d.calendardayid)
                    .OnDelete(DeleteBehavior.SetNull)
                    .HasConstraintName("iot_logcalendarday_fk");

                entity.HasOne(d => d.device)
                    .WithMany(p => p.iot_log)
                    .HasForeignKey(d => d.deviceid)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("iot_devicelog_fk");
            });

            OnModelCreatingPartial(modelBuilder);
        }

        partial void OnModelCreatingPartial(ModelBuilder modelBuilder);

        public virtual DbSet<doc_document> doc_document { get; set; }
        public virtual DbSet<ker_reference> ker_reference { get; set; }
        public virtual DbSet<ker_reftab> ker_reftab { get; set; }
        public virtual DbSet<iot_calendarday> iot_calendarday { get; set; }
        public virtual DbSet<iot_device> iot_device { get; set; }
        public virtual DbSet<iot_sample> iot_sample { get; set; }
        public virtual DbSet<iot_task> iot_task { get; set; }
        public virtual DbSet<iot_weatherforecast> iot_weatherforecast { get; set; }
        public virtual DbSet<iot_log> iot_log { get; set; }
    }
}
