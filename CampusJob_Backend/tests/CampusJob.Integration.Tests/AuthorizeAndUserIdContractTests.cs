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

        var transactionsMethod = typeof(RecruitersController).GetMethod(nameof(RecruitersController.GetTransactions));
        Assert.NotNull(transactionsMethod);
        var transactionTemplates = transactionsMethod!.GetCustomAttributes<HttpGetAttribute>().Select(a => a.Template).ToList();
        Assert.Contains("me/transactions", transactionTemplates);
    }

    [Fact]
    public void PackagesController_ShouldProtectPurchaseWithRecruiterRole()
    {
        var purchaseMethod = typeof(PackagesController).GetMethod(nameof(PackagesController.PurchasePackage));
        Assert.NotNull(purchaseMethod);
        var authAttr = purchaseMethod!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authAttr);
        Assert.Equal("RECRUITER", authAttr!.Roles);

        var purchaseByIdMethod = typeof(PackagesController).GetMethod(nameof(PackagesController.PurchasePackageById));
        Assert.NotNull(purchaseByIdMethod);
        var authByIdAttr = purchaseByIdMethod!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authByIdAttr);
        Assert.Equal("RECRUITER", authByIdAttr!.Roles);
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

        var simulateMethod = typeof(PaymentsController).GetMethod(nameof(PaymentsController.SimulatePaymentSuccess));
        Assert.NotNull(simulateMethod);
        var simulateAuth = simulateMethod!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(simulateAuth);
        Assert.Equal("ADMIN", simulateAuth!.Roles);
    }

    [Fact]
    public void ManagerPackagesController_ShouldRestrictToManagerAndAdmin()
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
        var authAttr = typeof(UsersController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authAttr);
        Assert.Equal("ADMIN", authAttr!.Roles);
    }
}
