using Identity.Models;
using iot.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ker.Models
{
    public partial class DBContext : IdentityDbContext<AppUser>
    {
        public DBContext(DbContextOptions<DBContext> options) : base(options)
        {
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
                    .HasMaxLength(255)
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

                entity.HasIndex(e => e.workflowrunid)
                    .HasName("IX_iot_task_workflowrunid");

                entity.HasIndex(e => new { e.workflowid, e.deviceid, e.taskstatusnm })
                    .HasName("IX_iot_task_workflow_dedup");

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

                entity.HasOne(d => d.workflow)
                    .WithMany()
                    .HasForeignKey(d => d.workflowid)
                    .OnDelete(DeleteBehavior.SetNull)
                    .HasConstraintName("iot_taskworkflow_fk");
            });

            modelBuilder.Entity<iot_workflow>(entity =>
            {
                entity.HasKey(e => e.id);
                entity.Property(e => e.name).IsRequired().HasMaxLength(200);
                entity.Property(e => e.definitionjson).IsRequired();
                entity.Property(e => e.timezone).IsRequired().HasMaxLength(100).HasDefaultValue("UTC");
                entity.HasIndex(e => new { e.enabled, e.next_run_at }).HasName("IX_iot_workflow_due");
            });

            modelBuilder.Entity<iot_workflow_state>(entity =>
            {
                entity.HasKey(e => new { e.workflowid, e.node_key });
                entity.Property(e => e.node_key).HasMaxLength(200);
                entity.Property(e => e.last_sample_value).HasColumnType("numeric(18, 6)");
                entity.HasOne(d => d.workflow)
                    .WithMany(p => p.states)
                    .HasForeignKey(d => d.workflowid)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<iot_workflow_run>(entity =>
            {
                entity.HasKey(e => e.id);
                entity.Property(e => e.status).IsRequired().HasMaxLength(20).IsUnicode(false);
                entity.HasIndex(e => new { e.workflowid, e.started_at }).HasName("IX_iot_workflow_run_workflow_started");
                entity.HasOne(d => d.workflow)
                    .WithMany(p => p.runs)
                    .HasForeignKey(d => d.workflowid)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(d => d.created_task)
                    .WithMany()
                    .HasForeignKey(d => d.created_task_id)
                    .OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<iot_sample>()
                .HasIndex(e => new { e.deviceid, e.timestamp })
                .HasName("IX_iot_sample_device_timestamp");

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
        public virtual DbSet<iot_workflow> iot_workflow { get; set; }
        public virtual DbSet<iot_workflow_state> iot_workflow_state { get; set; }
        public virtual DbSet<iot_workflow_run> iot_workflow_run { get; set; }
    }
}

