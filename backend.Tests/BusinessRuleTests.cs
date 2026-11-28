using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Customers.Services;
using ShopManagement.Api.Features.Notifications.Services;
using ShopManagement.Api.Features.Receivables.Services;
using ShopManagement.Api.Features.Shared.Settings;

namespace ShopManagement.Api.Tests;

public class BusinessRuleTests
{
    [Fact]
    public async Task Scheduled_jobs_stop_cleanly_when_cancelled()
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var jobs = new TestScheduledJobs(
            services.GetRequiredService<IServiceScopeFactory>(),
            services.GetRequiredService<ILogger<ScheduledJobs>>());
        using var stopping = new CancellationTokenSource();
        stopping.Cancel();
        var execution = jobs.ExecuteForTestAsync(stopping.Token);
        await execution;

        Assert.True(execution.IsCompletedSuccessfully);
    }

    private sealed class TestScheduledJobs(
        IServiceScopeFactory scopes,
        ILogger<ScheduledJobs> logger) : ScheduledJobs(scopes, logger)
    {
        public Task ExecuteForTestAsync(CancellationToken stoppingToken) => base.ExecuteAsync(stoppingToken);
    }

    [Theory]
    [InlineData("2026-11-14 18:00", "2026-11-14")] // exactly Saturday 18:00
    [InlineData("2026-11-14 17:59", "2026-11-07")] // just before → previous Saturday
    [InlineData("2026-11-16 09:00", "2026-11-14")] // Monday after
    public void Weekly_alert_week_end(string localNow, string expected)
    {
        var settings = new WeeklyAlertSettings { Day = DayOfWeek.Saturday, Hour = 18 };
        Assert.Equal(DateOnly.Parse(expected), WeeklyAlertService.LastScheduledWeekEnd(settings, DateTime.Parse(localNow)));
    }

    [Theory]
    [InlineData("077 123 4567", "0771234567")]
    [InlineData("+94 77 123 4567", "0771234567")]
    [InlineData("771234567", "0771234567")]
    public void Mobile_numbers_are_normalised(string input, string expected) =>
        Assert.Equal(expected, CustomerService.NormalizeMobile(input));

    [Fact]
    public void Vehicle_numbers_are_normalised() =>
        Assert.Equal("WP-CAB-1234", CustomerService.NormalizeVehicle("wp cab 1234"));

    [Fact]
    public void Credit_balance_and_status_follow_payments_returns_and_write_offs()
    {
        var credit = new CreditSale { CreditAmount = 10000, Balance = 10000 };
        credit.PaidAmount = 4000;
        ReceivablesService.Recalculate(credit);
        Assert.Equal(6000, credit.Balance);
        Assert.Equal(CreditStatus.PartiallyPaid, credit.Status);

        credit.ReturnCredit = 6000;
        ReceivablesService.Recalculate(credit);
        Assert.Equal(0, credit.Balance);
        Assert.Equal(CreditStatus.Paid, credit.Status);
    }
}
