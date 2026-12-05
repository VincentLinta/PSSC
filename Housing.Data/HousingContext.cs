using Housing.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Housing.Data;

internal sealed class HousingContext(DbContextOptions<HousingContext> options) : DbContext(options)
{
    public DbSet<HousingApplicationEntity> Applications => Set<HousingApplicationEntity>();
    public DbSet<QualifiedCandidateEntity> Candidates => Set<QualifiedCandidateEntity>();
    public DbSet<HousingAllocationRoundEntity> Rounds => Set<HousingAllocationRoundEntity>();
    public DbSet<PaymentConfirmationEntity> Payments => Set<PaymentConfirmationEntity>();
    public DbSet<HousingRightEntity> Rights => Set<HousingRightEntity>();
    public DbSet<DormStayEntity> Stays => Set<DormStayEntity>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<HousingApplicationEntity>(entity =>
        {
            entity.ToTable("Applications", "Admission");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).ValueGeneratedNever();
            entity.Property(row => row.Phase).HasMaxLength(24).IsUnicode(false);
            entity.Property(row => row.Score).HasPrecision(8, 2);
            entity.Property(row => row.Version).IsRowVersion();
            entity.HasIndex(row => new { row.RoundId, row.StudentId }).IsUnique()
                .HasDatabaseName("UQ_Applications_Round_Student");
        });

        model.Entity<QualifiedCandidateEntity>(entity =>
        {
            entity.ToTable("Candidates", "Allocation");
            entity.HasKey(row => row.ApplicationId);
            entity.Property(row => row.ApplicationId).ValueGeneratedNever();
            entity.Property(row => row.Score).HasPrecision(8, 2);
            entity.HasIndex(row => new { row.RoundId, row.StudentId }).IsUnique()
                .HasDatabaseName("UQ_Candidates_Round_Student");
        });

        model.Entity<HousingAllocationRoundEntity>(entity =>
        {
            entity.ToTable("Rounds", "Allocation");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).ValueGeneratedNever();
            entity.Property(row => row.Phase).HasMaxLength(24).IsUnicode(false);
            entity.Property(row => row.Version).IsRowVersion();
            entity.HasIndex(row => new { row.StartsOn, row.EndsBefore });
        });

        model.Entity<PaymentConfirmationEntity>(entity =>
        {
            entity.ToTable("Payments", "Allocation");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).ValueGeneratedNever();
            entity.Property(row => row.Amount).HasPrecision(8, 2);
        });

        model.Entity<HousingRightEntity>(entity =>
        {
            entity.ToTable("Rights", "Occupancy");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).ValueGeneratedNever();
            entity.Property(row => row.PoolCode).HasMaxLength(32).IsUnicode(false);
        });

        model.Entity<DormStayEntity>(entity =>
        {
            entity.ToTable("Stays", "Occupancy");
            entity.HasKey(row => row.AllocationId);
            entity.Property(row => row.AllocationId).ValueGeneratedNever();
            entity.Property(row => row.BedCode).HasMaxLength(32).IsUnicode(false);
            entity.Property(row => row.Room).HasMaxLength(32).IsUnicode(false);
            entity.Property(row => row.ReleasedBedCode).HasMaxLength(32).IsUnicode(false);
            entity.HasIndex(row => new { row.BedCode, row.StartsOn, row.EndsBefore });
            entity.HasOne(row => row.Right).WithOne()
                .HasForeignKey<DormStayEntity>(row => row.AllocationId)
                .HasConstraintName("FK_Stays_Rights");
        });
    }
}
