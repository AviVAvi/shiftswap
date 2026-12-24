using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ShiftSwap.Domain.Entities;
using ShiftSwap.Infrastructure.Seeding;

namespace ShiftSwap.Infrastructure;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityUserContext<AppUser, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<SwapRequest> SwapRequests => Set<SwapRequest>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<DemoState> DemoStates => Set<DemoState>();

    /// <summary>Keeps login cookies valid when the container is replaced.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<EmployeeRole>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<LeaveType>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<LeaveStatus>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<SwapStatus>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Team>(team =>
        {
            team.Property(t => t.Name).HasMaxLength(100);
            team.Property(t => t.TimeZone).HasMaxLength(64);
        });

        builder.Entity<Employee>(employee =>
        {
            employee.Property(e => e.Name).HasMaxLength(100);
            employee.HasIndex(e => e.UserId).IsUnique();
            employee.HasOne<AppUser>().WithOne().HasForeignKey<Employee>(e => e.UserId).OnDelete(DeleteBehavior.Restrict);
            employee.HasOne<Team>().WithMany().HasForeignKey(e => e.TeamId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Shift>(shift =>
        {
            shift.Property(s => s.Position).HasMaxLength(Shift.MaxPositionLength);
            shift.HasQueryFilter(s => s.DeletedAt == null);
            shift.HasIndex(s => new { s.TeamId, s.StartsAt });
            shift.HasIndex(s => new { s.EmployeeId, s.StartsAt });
            shift.ToTable(t => t.HasCheckConstraint("CK_Shifts_EndsAfterStart", "\"EndsAt\" > \"StartsAt\""));
            shift.HasOne<Team>().WithMany().HasForeignKey(s => s.TeamId).OnDelete(DeleteBehavior.Restrict);
            shift.HasOne<Employee>().WithMany().HasForeignKey(s => s.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<LeaveRequest>(leave =>
        {
            leave.Property(l => l.Comment).HasMaxLength(Limits.Comment);
            leave.HasIndex(l => new { l.EmployeeId, l.Status });
            leave.ToTable(t => t.HasCheckConstraint("CK_LeaveRequests_Dates", "\"ToDate\" >= \"FromDate\""));
            leave.HasOne<Employee>().WithMany().HasForeignKey(l => l.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            leave.HasOne<Employee>().WithMany().HasForeignKey(l => l.DecidedById).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<SwapRequest>(swap =>
        {
            swap.Ignore(s => s.IsActive).Ignore(s => s.ShiftIds);
            swap.Property(s => s.Comment).HasMaxLength(Limits.Comment);
            swap.HasOne<Employee>().WithMany().HasForeignKey(s => s.RequesterId).OnDelete(DeleteBehavior.Restrict);
            swap.HasOne<Employee>().WithMany().HasForeignKey(s => s.ColleagueId).OnDelete(DeleteBehavior.Restrict);
            swap.HasOne<Employee>().WithMany().HasForeignKey(s => s.DecidedById).OnDelete(DeleteBehavior.Restrict);
            swap.HasOne<Shift>().WithMany().HasForeignKey(s => s.OfferedShiftId).OnDelete(DeleteBehavior.Restrict);
            swap.HasOne<Shift>().WithMany().HasForeignKey(s => s.ReturnShiftId).OnDelete(DeleteBehavior.Restrict);
            // A shift can be on offer to one person at a time. SwapService checks this first; the index is the backstop.
            swap.HasIndex(s => s.OfferedShiftId, "IX_SwapRequests_OneActivePerShift").IsUnique()
                .HasFilter("\"Status\" IN ('Pending', 'Accepted')");
        });

        builder.Entity<AuditEntry>(audit =>
        {
            audit.Property(a => a.Action).HasMaxLength(50);
            audit.Property(a => a.EntityType).HasMaxLength(50);
            audit.Property(a => a.Details).HasColumnType("jsonb");
            audit.HasIndex(a => new { a.TeamId, a.CreatedAt, a.Id }).IsDescending(false, true, true);
            audit.HasOne<Team>().WithMany().HasForeignKey(a => a.TeamId).OnDelete(DeleteBehavior.Restrict);
            audit.HasOne<Employee>().WithMany().HasForeignKey(a => a.ActorId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<DemoState>().Property(d => d.Id).ValueGeneratedNever();
    }
}

public static class Limits
{
    public const int Comment = 500;
}
