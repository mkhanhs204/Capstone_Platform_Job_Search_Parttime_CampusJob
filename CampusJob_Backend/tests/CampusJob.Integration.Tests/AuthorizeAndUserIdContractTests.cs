using System.Reflection;
using CampusJob.API.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace CampusJob.Integration.Tests;

public class AuthorizeAndUserIdContractTests
{
    [Fact]
    public void RecruitersController_ShouldHaveRecruiterRoleAuthorization()
    {
        var authAttr = typeof(RecruitersController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authAttr);
        Assert.Equal("RECRUITER", authAttr!.Roles);
    }

    [Fact]
    public void RecruitersController_ShouldSupportMeRoutes()
    {
        var quotaMethod = typeof(RecruitersController).GetMethod(nameof(RecruitersController.GetQuota));
        Assert.NotNull(quotaMethod);
        var httpGetTemplates = quotaMethod!.GetCustomAttributes<HttpGetAttribute>().Select(a => a.Template).ToList();
        Assert.Contains("me/quota", httpGetTemplates);

        var historyMethod = typeof(RecruitersController).GetMethod(nameof(RecruitersController.GetQuotaHistory));
        Assert.NotNull(historyMethod);
        var historyTemplates = historyMethod!.GetCustomAttributes<HttpGetAttribute>().Select(a => a.Template).ToList();
        Assert.Contains("me/quota/history", historyTemplates);

        var deductMethod = typeof(RecruitersController).GetMethod(nameof(RecruitersController.DeductQuota));
        Assert.NotNull(deductMethod);
        var deductTemplates = deductMethod!.GetCustomAttributes<HttpPostAttribute>().Select(a => a.Template).ToList();
        Assert.Contains("me/quota/deduct", deductTemplates);
    }

    [Fact]
    public void PackagesController_CatalogShouldBePublic()
    {
        var getPackagesMethod = typeof(PackagesController).GetMethod(nameof(PackagesController.GetPackages));
        Assert.NotNull(getPackagesMethod);
        Assert.NotNull(getPackagesMethod!.GetCustomAttribute<AllowAnonymousAttribute>());

        var getDetailMethod = typeof(PackagesController).GetMethod(nameof(PackagesController.GetPackageDetail));
        Assert.NotNull(getDetailMethod);
        Assert.NotNull(getDetailMethod!.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Fact]
    public void PaymentsController_ShouldProtectCreateCheckoutAndCancel()
    {
        var createCheckoutMethod = typeof(PaymentsController).GetMethod(nameof(PaymentsController.CreateCheckoutSession));
        Assert.NotNull(createCheckoutMethod);
        var authAttr = createCheckoutMethod!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authAttr);
        Assert.Equal("RECRUITER", authAttr!.Roles);

        var cancelMethod = typeof(PaymentsController).GetMethod(nameof(PaymentsController.CancelPayment));
        Assert.NotNull(cancelMethod);
        var cancelAuth = cancelMethod!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(cancelAuth);
        Assert.Equal("RECRUITER,ADMIN", cancelAuth!.Roles);
    }

    [Fact]
    public void ManagerPackagesController_ShouldRestrictToManagerAndAd()
    {
        var authAttr = typeof(ManagerPackagesController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authAttr);
        Assert.Equal("MANAGER,ADMIN", authAttr!.Roles);
    }

    [Fact]
    public void ManagerTransactionsController_ShouldRestrictToManagerAndAdmin()
    {
        var authAttr = typeof(ManagerTransactionsController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authAttr);
        Assert.Equal("MANAGER,ADMIN", authAttr!.Roles);
    }

    [Fact]
    public void UsersController_ShouldRestrictToAdmin()
    {
        var classAuthAttr = typeof(UsersController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(classAuthAttr);

        foreach (var adminOnlyMethod in new[]
        {
            nameof(UsersController.GetAccounts),
            nameof(UsersController.CreateAccount),
            nameof(UsersController.GetAccountDetail)
        })
        {
            var method = typeof(UsersController).GetMethod(adminOnlyMethod);
            Assert.NotNull(method);
            var authAttr = method!.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(authAttr);
            Assert.Equal("ADMIN", authAttr!.Roles);
        }

        var statusMethod = typeof(UsersController).GetMethod(nameof(UsersController.UpdateAccountStatus));
        Assert.NotNull(statusMethod);
        var statusAuthAttr = statusMethod!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(statusAuthAttr);
        Assert.Equal("ADMIN,MANAGER", statusAuthAttr!.Roles);
    }
}
