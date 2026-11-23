using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace ASTRA.Models;

public partial class AstraDbContext : DbContext
{
    public AstraDbContext()
    {
    }

    public AstraDbContext(DbContextOptions<AstraDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Approval> Approvals { get; set; }

    public virtual DbSet<Reservation> Reservations { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<Room> Rooms { get; set; }

    public virtual DbSet<SawCriterion> SawCriteria { get; set; }

    public virtual DbSet<SawScore> SawScores { get; set; }

    public virtual DbSet<Schedule> Schedules { get; set; }

    public virtual DbSet<Session> Sessions { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<VActiveReservation> VActiveReservations { get; set; }

    public virtual DbSet<VAvailableRoom> VAvailableRooms { get; set; }

    public virtual DbSet<VRoomDailyUsage> VRoomDailyUsages { get; set; }

    //    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    //#warning To protect potentially sensitive information in your connection string, you should move it out of source code. You can avoid scaffolding the connection string by using the Name= syntax to read it from configuration - see https://go.microsoft.com/fwlink/?linkid=2131148. For more guidance on storing connection strings, see https://go.microsoft.com/fwlink/?LinkId=723263.
    //        => optionsBuilder.UseNpgsql("Host=localhost;Port=5432;Database=new_astra;Username=postgres;Password=12345");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasPostgresEnum("reservation_status", new[] { "diajukan", "diproses", "diverifikasi", "disetujui", "ditolak", "dibatalkan", "dikembalikan" })
            .HasPostgresEnum("reservation_status", new[] { "diajukan", "diproses", "diverifikasi", "disetujui", "ditolak", "dibatalkan", "dikembalikan" })
            .HasPostgresEnum("room_status", new[] { "aktif", "maintenance", "nonaktif" })
            .HasPostgresEnum("room_type", new[] { "ruang_kelas", "studio_ta", "laboratorium", "ruang_literasi", "sekretariat", "lobby", "ruang_rapat", "area_luar" })
            .HasPostgresEnum("slot_status", new[] { "tersedia", "terisi", "maintenance", "kuliah" })
            .HasPostgresEnum<UserRole>()
            .HasPostgresExtension("uuid-ossp");

        modelBuilder.Entity<Approval>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("approvals_pkey");

            entity.ToTable("approvals");

            entity.HasIndex(e => e.ApproverId, "idx_approval_approver");

            entity.HasIndex(e => e.ReservationId, "idx_approval_res");

            entity.Property(e => e.Id)
                .HasDefaultValueSql("uuid_generate_v4()")
                .HasColumnName("id");
            entity.Property(e => e.ActionDate)
                .HasDefaultValueSql("now()")
                .HasColumnName("action_date");
            entity.Property(e => e.Status)
                .HasColumnName("status");
            entity.Property(e => e.ApproverId).HasColumnName("approver_id");
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.ReservationId).HasColumnName("reservation_id");

            entity.HasOne(d => d.Approver).WithMany(p => p.Approvals)
                .HasForeignKey(d => d.ApproverId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("approvals_approver_id_fkey");

            entity.HasOne(d => d.Reservation).WithMany(p => p.Approvals)
                .HasForeignKey(d => d.ReservationId)
                .HasConstraintName("approvals_reservation_id_fkey");
        });

        modelBuilder.Entity<Reservation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("reservations_pkey");

            entity.ToTable("reservations");

            entity.HasIndex(e => new { e.RoomId, e.ReservationDate, e.StartTime, e.EndTime }, "idx_res_collision");

            entity.HasIndex(e => e.ReservationDate, "idx_res_date");

            entity.HasIndex(e => e.GroupId, "idx_res_group").HasFilter("(group_id IS NOT NULL)");

            entity.HasIndex(e => e.RoomId, "idx_res_room");

            entity.HasIndex(e => e.UserId, "idx_res_user");

            entity.Property(e => e.Id)
                .HasDefaultValueSql("uuid_generate_v4()")
                .HasColumnName("id");
            entity.Property(e => e.ActivityName)
                .HasMaxLength(200)
                .HasColumnName("activity_name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
            entity.Property(e => e.DocumentPath).HasColumnName("document_path");
            entity.Property(e => e.ProposalPath).HasColumnName("proposal_path");
            entity.Property(e => e.SignaturePath).HasColumnName("signature_path");
            entity.Property(e => e.EndTime).HasColumnName("end_time");
            entity.Property(e => e.GroupId).HasColumnName("group_id");
            entity.Property(e => e.Nim)
                .HasMaxLength(20)
                .HasColumnName("nim");
            entity.Property(e => e.NoSurat)
                .HasMaxLength(100)
                .HasColumnName("no_surat");
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.Organization)
                .HasMaxLength(150)
                .HasColumnName("organization");
            entity.Property(e => e.ParticipantCount).HasColumnName("participant_count");
            entity.Property(e => e.Prodi)
                .HasMaxLength(100)
                .HasColumnName("prodi");
            entity.Property(e => e.RejectionReason).HasColumnName("rejection_reason");
            entity.Property(e => e.ReservationDate).HasColumnName("reservation_date");
            entity.Property(e => e.RoomId).HasColumnName("room_id");
            entity.Property(e => e.SawScore)
                .HasPrecision(10, 4)
                .HasColumnName("saw_score");
            entity.Property(e => e.Semester).HasColumnName("semester");
            entity.Property(e => e.StartTime).HasColumnName("start_time");
            entity.Property(e => e.TanggalSurat).HasColumnName("tanggal_surat");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("updated_at");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.Room).WithMany(p => p.Reservations)
                .HasForeignKey(d => d.RoomId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("reservations_room_id_fkey");

            entity.HasOne(d => d.User).WithMany(p => p.Reservations)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("reservations_user_id_fkey");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("roles_pkey");

            entity.ToTable("roles");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.RoleName)
                .HasColumnName("role_name");
        });

        modelBuilder.Entity<Room>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("rooms_pkey");

            entity.ToTable("rooms");

            entity.HasIndex(e => e.RoomName, "rooms_room_name_key").IsUnique();

            entity.Property(e => e.Id)
                .HasDefaultValueSql("uuid_generate_v4()")
                .HasColumnName("id");
            entity.Property(e => e.Building)
                .HasMaxLength(50)
                .HasColumnName("building");
            entity.Property(e => e.CapacityDefault)
                .HasDefaultValue(0)
                .HasColumnName("capacity_default");
            entity.Property(e => e.CapacityMax)
                .HasDefaultValue(0)
                .HasColumnName("capacity_max");
            entity.Property(e => e.CapacityMin)
                .HasDefaultValue(0)
                .HasColumnName("capacity_min");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.Floor).HasColumnName("floor");
            entity.Property(e => e.ImageUrls)
                .HasColumnType("text[]")
                .HasColumnName("image_urls");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.Location)
                .HasMaxLength(150)
                .HasColumnName("location");
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.RequiresLabPermit)
                .HasDefaultValue(false)
                .HasColumnName("requires_lab_permit");
            entity.Property(e => e.RoomCode)
                .HasMaxLength(20)
                .HasColumnName("room_code");
            entity.Property(e => e.RoomName)
                .HasMaxLength(100)
                .HasColumnName("room_name");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("updated_at");
        });

        modelBuilder.Entity<SawCriterion>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("saw_criteria_pkey");

            entity.ToTable("saw_criteria");

            entity.HasIndex(e => e.Name, "saw_criteria_name_key").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.Name)
                .HasMaxLength(100)
                .HasColumnName("name");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("updated_at");
            entity.Property(e => e.Weight)
                .HasPrecision(5, 4)
                .HasColumnName("weight");
        });

        modelBuilder.Entity<SawScore>(entity =>
        {
            entity.HasKey(e => new { e.RoomId, e.CriteriaId }).HasName("saw_scores_pkey");

            entity.ToTable("saw_scores");

            entity.Property(e => e.RoomId).HasColumnName("room_id");
            entity.Property(e => e.CriteriaId).HasColumnName("criteria_id");
            entity.Property(e => e.CalculatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("calculated_at");
            entity.Property(e => e.NormalizedValue)
                .HasPrecision(10, 4)
                .HasColumnName("normalized_value");
            entity.Property(e => e.ParticipantCountRef).HasColumnName("participant_count_ref");
            entity.Property(e => e.RawValue)
                .HasPrecision(10, 4)
                .HasColumnName("raw_value");
            entity.Property(e => e.ReservationId).HasColumnName("reservation_id");
            entity.Property(e => e.WeightedScore)
                .HasPrecision(10, 4)
                .HasColumnName("weighted_score");

            entity.HasOne(d => d.Criteria).WithMany(p => p.SawScores)
                .HasForeignKey(d => d.CriteriaId)
                .HasConstraintName("saw_scores_criteria_id_fkey");

            entity.HasOne(d => d.Reservation).WithMany(p => p.SawScores)
                .HasForeignKey(d => d.ReservationId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("saw_scores_reservation_id_fkey");

            entity.HasOne(d => d.Room).WithMany(p => p.SawScores)
                .HasForeignKey(d => d.RoomId)
                .HasConstraintName("saw_scores_room_id_fkey");
        });

        modelBuilder.Entity<Schedule>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("schedules_pkey");

            entity.ToTable("schedules");

            entity.HasIndex(e => new { e.RoomId, e.SlotDate }, "idx_schedule_room_date");

            entity.Property(e => e.Id)
                .HasDefaultValueSql("uuid_generate_v4()")
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
            entity.Property(e => e.EndTime).HasColumnName("end_time");
            entity.Property(e => e.Label)
                .HasMaxLength(150)
                .HasColumnName("label");
            entity.Property(e => e.ReservationId).HasColumnName("reservation_id");
            entity.Property(e => e.RoomId).HasColumnName("room_id");
            entity.Property(e => e.SlotDate).HasColumnName("slot_date");
            entity.Property(e => e.StartTime).HasColumnName("start_time");

            entity.HasOne(d => d.Reservation).WithMany(p => p.Schedules)
                .HasForeignKey(d => d.ReservationId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("schedules_reservation_id_fkey");

            entity.HasOne(d => d.Room).WithMany(p => p.Schedules)
                .HasForeignKey(d => d.RoomId)
                .HasConstraintName("schedules_room_id_fkey");
        });

        modelBuilder.Entity<Session>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("sessions_pkey");

            entity.ToTable("sessions");

            entity.HasIndex(e => e.UserId, "idx_sessions_user");

            entity.HasIndex(e => e.Token, "sessions_token_key").IsUnique();

            entity.Property(e => e.Id)
                .HasDefaultValueSql("uuid_generate_v4()")
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.Token).HasColumnName("token");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.User).WithMany(p => p.Sessions)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("sessions_user_id_fkey");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("users_pkey");

            entity.ToTable("users");

            entity.HasIndex(e => e.RoleId, "idx_users_role");

            entity.HasIndex(e => e.Email, "users_email_key").IsUnique();

            entity.HasIndex(e => e.Username, "users_username_key").IsUnique();

            entity.Property(e => e.Id)
                .HasDefaultValueSql("uuid_generate_v4()")
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
            entity.Property(e => e.Email)
                .HasMaxLength(150)
                .HasColumnName("email");
            entity.Property(e => e.FullName)
                .HasMaxLength(100)
                .HasColumnName("full_name");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.Password).HasColumnName("password");
            entity.Property(e => e.PhoneNumber)
                .HasMaxLength(20)
                .HasColumnName("phone_number");
            entity.Property(e => e.ProfilePicturePath).HasColumnName("profile_picture_path");
            entity.Property(e => e.RoleId).HasColumnName("role_id");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("updated_at");
            entity.Property(e => e.Username)
                .HasMaxLength(50)
                .HasColumnName("username");
            entity.Property(e => e.Nim)
                .HasMaxLength(20)
                .HasColumnName("nim");
            entity.Property(e => e.Nip)
                .HasMaxLength(30)
                .HasColumnName("nip");
            entity.HasIndex(e => e.Nim, "users_nim_unique").IsUnique();
            entity.HasIndex(e => e.Nip, "users_nip_unique").IsUnique();

            entity.HasOne(d => d.Role).WithMany(p => p.Users)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("users_role_id_fkey");
        });

        modelBuilder.Entity<VActiveReservation>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_active_reservations");

            entity.Property(e => e.ActivityName)
                .HasMaxLength(200)
                .HasColumnName("activity_name");
            entity.Property(e => e.EndTime).HasColumnName("end_time");
            entity.Property(e => e.GroupId).HasColumnName("group_id");
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Organization)
                .HasMaxLength(150)
                .HasColumnName("organization");
            entity.Property(e => e.ParticipantCount).HasColumnName("participant_count");
            entity.Property(e => e.ReservationDate).HasColumnName("reservation_date");
            entity.Property(e => e.RoomCode)
                .HasMaxLength(20)
                .HasColumnName("room_code");
            entity.Property(e => e.RoomId).HasColumnName("room_id");
            entity.Property(e => e.RoomName)
                .HasMaxLength(100)
                .HasColumnName("room_name");
            entity.Property(e => e.StartTime).HasColumnName("start_time");
        });

        modelBuilder.Entity<VAvailableRoom>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_available_rooms");

            entity.Property(e => e.Building)
                .HasMaxLength(50)
                .HasColumnName("building");
            entity.Property(e => e.CapacityDefault).HasColumnName("capacity_default");
            entity.Property(e => e.CapacityMax).HasColumnName("capacity_max");
            entity.Property(e => e.CapacityMin).HasColumnName("capacity_min");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.Floor).HasColumnName("floor");
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Location)
                .HasMaxLength(150)
                .HasColumnName("location");
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.RequiresLabPermit).HasColumnName("requires_lab_permit");
            entity.Property(e => e.RoomCode)
                .HasMaxLength(20)
                .HasColumnName("room_code");
            entity.Property(e => e.RoomName)
                .HasMaxLength(100)
                .HasColumnName("room_name");
        });

        modelBuilder.Entity<VRoomDailyUsage>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_room_daily_usage");

            entity.Property(e => e.FreeHours)
                .HasPrecision(10, 2)
                .HasColumnName("free_hours");
            entity.Property(e => e.ReservationDate).HasColumnName("reservation_date");
            entity.Property(e => e.RoomId).HasColumnName("room_id");
            entity.Property(e => e.TotalHoursUsed)
                .HasPrecision(10, 2)
                .HasColumnName("total_hours_used");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
