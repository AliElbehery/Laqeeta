using System.Buffers.Text;
using System.Text.Json;
using Laqeeta.Core.DTOs;
using Laqeeta.Core.Interfaces;
using Laqeeta.Api.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Laqeeta.Api.Web.Controllers;

/// <summary>Global administration area. Every action requires the Admin role.</summary>
[Route("admin")]
[Authorize(Policy = "AdminOnly")]
public class AdminController(IAdminService adminService) : AppController
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var dashboard = await adminService.GetDashboardAsync(ct);
        var vm = new AdminDashboardVm
        {
            TotalEmployees = dashboard.TotalEmployees,
            ActiveEmployees = dashboard.ActiveEmployees,
            TotalPassengers = dashboard.TotalPassengers,
            TotalStations = dashboard.TotalStations,
            TotalLostReports = dashboard.TotalLostReports,
            OpenLostReports = dashboard.OpenLostReports,
            TotalFoundItems = dashboard.TotalFoundItems,
            ItemsInStorage = dashboard.ItemsInStorage,
            PendingClaims = dashboard.PendingClaims,
            SuggestedMatches = dashboard.SuggestedMatches
        };

        return View(vm);
    }

    [HttpGet("employees")]
    public async Task<IActionResult> Employees(
        [FromQuery] string? search, [FromQuery] string? after, [FromQuery] string? before, CancellationToken ct)
    {
        if (!TryDecodeCursor(after, Request.Query.ContainsKey(nameof(after)), out var afterCursor) ||
            !TryDecodeCursor(before, Request.Query.ContainsKey(nameof(before)), out var beforeCursor) ||
            (afterCursor.HasValue && beforeCursor.HasValue))
        {
            Error(L.IsRtl ? "رابط الصفحة غير صالح." : "Invalid pagination link.");
            return RedirectToAction(nameof(Employees), new { search });
        }

        var page = await adminService.GetEmployeesPageAsync(search, afterCursor, beforeCursor, ct);
        if (page.Employees.Count == 0 && (afterCursor.HasValue || beforeCursor.HasValue))
            return RedirectToAction(nameof(Employees), new { search });

        var vm = new AdminEmployeesVm
        {
            Search = search,
            After = after,
            Before = before,
            NextCursor = page.NextCursor is { } next ? EncodeCursor(next) : null,
            PreviousCursor = page.PreviousCursor is { } previous ? EncodeCursor(previous) : null,
            Employees = page.Employees.Select(x => new AdminEmployeeRowVm
            {
                UserId = x.UserId,
                FullName = x.FullName,
                Username = x.Username,
                Email = x.Email,
                Phone = x.Phone,
                StationName = x.StationName,
                IsActive = x.IsActive,
                CreatedAt = x.CreatedAt
            }).ToList()
        };

        return View(vm);
    }

    [HttpPost("employees/{id:long}/toggle-active")]
    public async Task<IActionResult> ToggleEmployeeActive(
        long id, [FromQuery] string? search, [FromQuery] string? after, [FromQuery] string? before,
        CancellationToken ct)
    {
        var result = await adminService.ToggleEmployeeActiveAsync(id, UserId, ct);

        switch (result)
        {
            case ToggleEmployeeResult.CannotChangeOwnAccount:
                Error("You cannot deactivate your own account.");
                break;
            case ToggleEmployeeResult.NotFound:
                Error("Employee not found.");
                break;
            case ToggleEmployeeResult.Updated:
                Success("Employee account status updated.");
                break;
        }

        return RedirectToAction(nameof(Employees), new { search, after, before });
    }

    private static string EncodeCursor(AdminEmployeeCursor cursor)
        => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(cursor));

    private static bool TryDecodeCursor(string? value, bool supplied, out AdminEmployeeCursor? cursor)
    {
        cursor = null;
        if (!supplied)
            return true;

        if (value is null || value.Length is 0 or > 2048)
            return false;

        Span<byte> bytes = stackalloc byte[value.Length];
        if (!Base64Url.TryDecodeFromChars(value, bytes, out var written))
            return false;

        try
        {
            var decoded = JsonSerializer.Deserialize<AdminEmployeeCursor>(bytes[..written]);
            if (decoded.UserId <= 0 || decoded.FullName is not { Length: <= 150 })
                return false;

            cursor = decoded;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}