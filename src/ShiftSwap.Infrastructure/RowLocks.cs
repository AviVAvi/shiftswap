using Microsoft.EntityFrameworkCore;
using ShiftSwap.Domain.Entities;

namespace ShiftSwap.Infrastructure;

/// <summary>
/// Row locks that make "check the rules, then save" safe when two people act at once.
///
/// Every write that can change a schedule takes locks in the same order: employees, then shifts, then
/// requests, each sorted by id. Two transactions that need the same rows therefore queue up and can't
/// deadlock. Under READ COMMITTED, everything read after the lock sees what the previous holder saved.
///
/// The lock is FOR NO KEY UPDATE rather than FOR UPDATE. Inserting an audit entry takes a KEY SHARE lock
/// on the manager's own employee row through the foreign key. That conflicts with FOR UPDATE and could
/// deadlock with a second approval that involves that manager, but it doesn't conflict with NO KEY UPDATE.
/// </summary>
public sealed class RowLocks(AppDbContext db)
{
    public async Task<IReadOnlyDictionary<int, Employee>> EmployeesAsync(IEnumerable<int> ids, CancellationToken ct)
    {
        RequireTransaction();
        var wanted = ids.Distinct().ToArray();
        return await db.Employees
            .FromSql($"""SELECT * FROM "Employees" WHERE "Id" = ANY({wanted}) ORDER BY "Id" FOR NO KEY UPDATE""")
            .ToDictionaryAsync(e => e.Id, ct);
    }

    /// <summary>Includes deleted shifts, so callers can tell "gone" from "never existed".</summary>
    public async Task<IReadOnlyDictionary<int, Shift>> ShiftsAsync(IEnumerable<int> ids, CancellationToken ct)
    {
        RequireTransaction();
        var wanted = ids.Distinct().ToArray();
        return await db.Shifts
            .FromSql($"""SELECT * FROM "Shifts" WHERE "Id" = ANY({wanted}) ORDER BY "Id" FOR NO KEY UPDATE""")
            .IgnoreQueryFilters()
            .ToDictionaryAsync(s => s.Id, ct);
    }

    public async Task<LeaveRequest> LeaveAsync(int id, CancellationToken ct)
    {
        RequireTransaction();
        return (await db.LeaveRequests
            .FromSql($"""SELECT * FROM "LeaveRequests" WHERE "Id" = {id} FOR NO KEY UPDATE""")
            .ToListAsync(ct)).Single();
    }

    public async Task<SwapRequest> SwapAsync(int id, CancellationToken ct)
    {
        RequireTransaction();
        return (await db.SwapRequests
            .FromSql($"""SELECT * FROM "SwapRequests" WHERE "Id" = {id} FOR NO KEY UPDATE""")
            .ToListAsync(ct)).Single();
    }

    /// <summary>Every open swap that involves one of the shifts, plus <paramref name="swapId"/> whatever its status.</summary>
    public async Task<IReadOnlyList<SwapRequest>> SwapsTouchingAsync(int[] shiftIds, int? swapId, CancellationToken ct)
    {
        RequireTransaction();
        return await db.SwapRequests
            .FromSql($"""
                SELECT * FROM "SwapRequests"
                WHERE "Id" = {swapId}
                   OR ("Status" IN ('Pending', 'Accepted')
                       AND ("OfferedShiftId" = ANY({shiftIds}) OR "ReturnShiftId" = ANY({shiftIds})))
                ORDER BY "Id" FOR NO KEY UPDATE
                """)
            .ToListAsync(ct);
    }

    private void RequireTransaction()
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Row locks only last as long as a transaction. Start one first.");
    }
}
