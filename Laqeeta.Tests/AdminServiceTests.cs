using Laqeeta.Core.DTOs;
using Laqeeta.Core.Enums;
using Laqeeta.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Laqeeta.Tests;

public sealed class AdminServiceTests : IDisposable
{
    private readonly Scenario S = new();
    public void Dispose() => S.Dispose();

    [Fact]
    public async Task GetDashboard_returns_aggregated_counts_for_all_main_entities()
    {
        var report = await S.AddReportAsync();
        var item = await S.AddItemAsync();
        var match = await S.AddMatchAsync(report.ReportId, item.ItemId);
        var (_, _, confirmedMatch) = await S.ConfirmedMatchAsync(S.SaraId);
        await S.AddClaimAsync(confirmedMatch.MatchId, S.SaraId);

        var dashboard = await S.Admin().GetDashboardAsync();

        Assert.Equal(3, dashboard.TotalEmployees);
        Assert.Equal(3, dashboard.ActiveEmployees);
        Assert.Equal(2, dashboard.TotalPassengers);
        Assert.Equal(4, dashboard.TotalStations);
        Assert.Equal(2, dashboard.TotalLostReports);
        Assert.Equal(1, dashboard.OpenLostReports);
        Assert.Equal(2, dashboard.TotalFoundItems);
        Assert.Equal(1, dashboard.ItemsInStorage);
        Assert.Equal(1, dashboard.PendingClaims);
        Assert.Equal(1, dashboard.SuggestedMatches);
    }

    [Fact]
    public async Task GetEmployeesPage_returns_only_employees_in_name_order()
    {
        var page = await S.Admin().GetEmployeesPageAsync(null);

        Assert.Equal(3, page.Employees.Count);
        Assert.Equal(page.Employees.OrderBy(x => x.FullName).Select(x => x.UserId), page.Employees.Select(x => x.UserId));
        Assert.DoesNotContain(page.Employees, x => x.UserId == S.OmarId || x.UserId == S.SaraId);
        Assert.Null(page.PreviousCursor);
        Assert.Null(page.NextCursor);
    }

    [Theory]
    [InlineData("attaba", 1)]
    [InlineData("test.com", 3)]
    [InlineData("Maadi", 1)]
    [InlineData("not-found", 0)]
    public async Task GetEmployeesPage_search_matches_employee_fields_and_station(string search, int expected)
    {
        var page = await S.Admin().GetEmployeesPageAsync(search);
        Assert.Equal(expected, page.Employees.Count);
    }

    [Fact]
    public async Task GetEmployeesPage_empty_search_returns_unfiltered_employees()
    {
        Assert.Equal(3, (await S.Admin().GetEmployeesPageAsync("  ")).Employees.Count);
    }

    [Fact]
    public async Task GetEmployeesPage_moves_in_both_directions_across_tied_names_with_search()
    {
        var employees = Enumerable.Range(1, 25).Select(index => new User
        {
            FullName = index switch
            {
                <= 8 => "Z Employee",
                <= 23 => "A Employee",
                _ => "B Employee"
            },
            Username = $"pagination.{index}",
            Email = $"pagination.{index}@test.com",
            Phone = "01000000000",
            PasswordHash = "test-hash",
            Role = UserRole.Employee,
            StationId = S.SadatId
        }).ToArray();

        await using (var db = S.NewDb())
        {
            db.Users.AddRange(employees);
            await db.SaveChangesAsync();
        }

        var orderedIds = employees.OrderBy(x => x.FullName).ThenBy(x => x.UserId).Select(x => x.UserId).ToArray();
        const string search = " pagination ";
        var first = await S.Admin().GetEmployeesPageAsync(search);
        Assert.Equal(orderedIds[..10], first.Employees.Select(x => x.UserId));
        Assert.Null(first.PreviousCursor);
        Assert.NotNull(first.NextCursor);

        var second = await S.Admin().GetEmployeesPageAsync(search, after: first.NextCursor);
        Assert.Equal(orderedIds[10..20], second.Employees.Select(x => x.UserId));
        Assert.NotNull(second.PreviousCursor);
        Assert.NotNull(second.NextCursor);

        var last = await S.Admin().GetEmployeesPageAsync(search, after: second.NextCursor);
        Assert.Equal(orderedIds[20..], last.Employees.Select(x => x.UserId));
        Assert.NotNull(last.PreviousCursor);
        Assert.Null(last.NextCursor);

        var backToSecond = await S.Admin().GetEmployeesPageAsync(search, before: last.PreviousCursor);
        Assert.Equal(orderedIds[10..20], backToSecond.Employees.Select(x => x.UserId));
        Assert.Equal(second.PreviousCursor, backToSecond.PreviousCursor);
        Assert.Equal(second.NextCursor, backToSecond.NextCursor);

        var backToFirst = await S.Admin().GetEmployeesPageAsync(search, before: second.PreviousCursor);
        Assert.Equal(orderedIds[..10], backToFirst.Employees.Select(x => x.UserId));
        Assert.Null(backToFirst.PreviousCursor);
        Assert.Equal(first.NextCursor, backToFirst.NextCursor);
    }

    [Fact]
    public async Task ToggleEmployeeActive_changes_only_the_target_employee()
    {
        var result = await S.Admin().ToggleEmployeeActiveAsync(S.EmpSadatId, S.OmarId);

        Assert.Equal(ToggleEmployeeResult.Updated, result);
        Assert.False(await S.Read(db => db.Users.Where(x => x.UserId == S.EmpSadatId).Select(x => x.IsActive).SingleAsync()));
        Assert.True(await S.Read(db => db.Users.Where(x => x.UserId == S.EmpAttabaId).Select(x => x.IsActive).SingleAsync()));

        Assert.Equal(ToggleEmployeeResult.Updated,
            await S.Admin().ToggleEmployeeActiveAsync(S.EmpSadatId, S.OmarId));
        Assert.True(await S.Read(db => db.Users.Where(x => x.UserId == S.EmpSadatId).Select(x => x.IsActive).SingleAsync()));
    }

    [Fact]
    public async Task ToggleEmployeeActive_cannot_change_the_current_admin_account()
    {
        Assert.Equal(ToggleEmployeeResult.CannotChangeOwnAccount,
            await S.Admin().ToggleEmployeeActiveAsync(S.EmpSadatId, S.EmpSadatId));
        Assert.True(await S.Read(db => db.Users.Where(x => x.UserId == S.EmpSadatId).Select(x => x.IsActive).SingleAsync()));
    }

    [Fact]
    public async Task ToggleEmployeeActive_returns_not_found_for_missing_or_non_employee_users()
    {
        Assert.Equal(ToggleEmployeeResult.NotFound,
            await S.Admin().ToggleEmployeeActiveAsync(999, S.OmarId));
        Assert.Equal(ToggleEmployeeResult.NotFound,
            await S.Admin().ToggleEmployeeActiveAsync(S.OmarId, S.SaraId));
    }
}