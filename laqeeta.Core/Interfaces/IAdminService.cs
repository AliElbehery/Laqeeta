using Laqeeta.Core.DTOs;

namespace Laqeeta.Core.Interfaces;

public interface IAdminService
{
    Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default);
    Task<AdminEmployeePageDto> GetEmployeesPageAsync(
        string? search, AdminEmployeeCursor? after = null, AdminEmployeeCursor? before = null,
        CancellationToken ct = default);
    Task<ToggleEmployeeResult> ToggleEmployeeActiveAsync(long employeeId, long currentAdminId,
        CancellationToken ct = default);
}
