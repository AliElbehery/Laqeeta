using Laqeeta.Application.Abstractions;
using Laqeeta.Core.DTOs;
using Laqeeta.Core.Interfaces;

namespace Laqeeta.Application.Services;

public sealed class AdminService(IAdminRepository repository) : IAdminService
{
    public Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default)
        => repository.GetDashboardAsync(ct);

    public async Task<AdminEmployeePageDto> GetEmployeesPageAsync(
        string? search, AdminEmployeeCursor? after = null, AdminEmployeeCursor? before = null,
        CancellationToken ct = default)
    {
        if (after.HasValue && before.HasValue)
            throw new ArgumentException("Use either an after or a before cursor.", nameof(before));

        const int pageSize = 10;
        var backwards = before.HasValue;
        var (rows, hasOppositePage) = await repository.GetEmployeesPageAsync(
            search, before ?? after, backwards, pageSize + 1, ct);
        var employees = rows.Take(pageSize).ToArray();
        if (employees.Length == 0)
            return new AdminEmployeePageDto(employees, null, null);

        if (backwards)
            Array.Reverse(employees);

        var hasMore = rows.Count > pageSize;
        var hasNext = backwards ? hasOppositePage : hasMore;
        var hasPrevious = backwards ? hasMore : hasOppositePage;
        var first = employees[0];
        var last = employees[^1];
        return new AdminEmployeePageDto(
            employees,
            hasNext ? new AdminEmployeeCursor(last.FullName, last.UserId) : null,
            hasPrevious ? new AdminEmployeeCursor(first.FullName, first.UserId) : null);
    }

    public async Task<ToggleEmployeeResult> ToggleEmployeeActiveAsync(
        long employeeId, long currentAdminId, CancellationToken ct = default)
    {
        if (employeeId == currentAdminId)
            return ToggleEmployeeResult.CannotChangeOwnAccount;

        var employee = await repository.GetEmployeeForUpdateAsync(employeeId, ct);
        if (employee is null)
            return ToggleEmployeeResult.NotFound;

        employee.IsActive = !employee.IsActive;
        await repository.SaveChangesAsync(ct);

        return ToggleEmployeeResult.Updated;
    }
}
