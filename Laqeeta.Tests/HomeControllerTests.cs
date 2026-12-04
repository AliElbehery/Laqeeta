using System.Security.Claims;
using Laqeeta.Api.Web.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Laqeeta.Tests;

/// <summary>The landing page is for visitors who are not signed in; everybody else goes straight to their own area.</summary>
public class HomeControllerTests
{
    private static HomeController Visitor(params string[] roles)
    {
        var identity = roles.Length == 0
            ? new ClaimsIdentity()                                                           // not authenticated
            : new ClaimsIdentity(roles.Select(r => new Claim(ClaimTypes.Role, r)), "test");  // authenticated
        return new HomeController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    [Fact]
    public void A_visitor_who_is_not_signed_in_sees_the_landing_page()
        => Assert.IsType<ViewResult>(Visitor().Index());

    [Theory]
    [InlineData("Admin", "Admin")]
    [InlineData("Employee", "Staff")]
    [InlineData("User", "Reports")]
    public void A_signed_in_user_is_sent_to_their_own_area(string role, string expectedController)
    {
        var redirect = Assert.IsType<RedirectToActionResult>(Visitor(role).Index());

        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal(expectedController, redirect.ControllerName);
    }
}
