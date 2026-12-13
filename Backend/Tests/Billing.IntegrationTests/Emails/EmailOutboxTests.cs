using Billing.Application.Config;
using Billing.Application.Emails;
using Billing.Core.Domain.Entities.Emails;
using Billing.Infrastructure.Emails;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Billing.IntegrationTests.Emails;

[Collection(ApiCollection.Name)]
public class EmailOutboxTests : IAsyncLifetime
{
    private static readonly TimeSpan MailTimeout = TimeSpan.FromSeconds(15);

    private readonly BillingApiFactory _factory;

    public EmailOutboxTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    // The database is shared by the whole collection: start every test with an empty outbox,
    // so the processor only sees the emails this test queued.
    public async Task InitializeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages.ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Queue_IsSavedOnlyWithTheCallersSaveChanges()
    {
        var toEmail = NewAddress();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        scope.ServiceProvider.GetRequiredService<IEmailOutbox>().Queue(NewEmail(toEmail));
        Assert.Equal(0, await CountRowsAsync(toEmail));

        await context.SaveChangesAsync();
        var row = await FindRowAsync(toEmail);
        Assert.Equal(EmailOutboxStatus.Pending, row.Status);
        Assert.Equal(0, row.Attempts);
    }

    [Fact]
    public async Task Processor_DeliversToTheSmtpServer_AndMarksTheEmailSent()
    {
        var toEmail = NewAddress();
        await QueueAsync(NewEmail(toEmail, subject: "Welcome to Billing"));

        using (var scope = _factory.Services.CreateScope())
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>().ProcessDueAsync(default));

        var received = await _factory.Mailpit.WaitForMessageToAsync(toEmail, MailTimeout);
        Assert.NotNull(received);
        Assert.Equal("Welcome to Billing", received.Subject);
        Assert.Equal(TestSettings.SenderEmail, received.FromAddress);
        Assert.Contains("Hello from the tests", received.Html);

        var row = await FindRowAsync(toEmail);
        Assert.Equal(EmailOutboxStatus.Sent, row.Status);
        Assert.Equal(1, row.Attempts);
        Assert.NotNull(row.SentAt);
        Assert.Null(row.LastError);
    }

    [Fact]
    public async Task Processor_RetriesAFailingEmail_ThenGivesUpAfterMaxAttempts()
    {
        var toEmail = NewAddress();
        await QueueAsync(NewEmail(toEmail));
        var sender = new FailingSender();
        var options = new EmailOutboxConfig { MaxAttempts = 3, RetryBaseDelaySeconds = 0, BatchSize = 1 };

        await ProcessWithAsync(sender, options);
        var afterFirst = await FindRowAsync(toEmail);
        Assert.Equal(EmailOutboxStatus.Pending, afterFirst.Status);
        Assert.Equal(1, afterFirst.Attempts);
        Assert.Equal(FailingSender.Error, afterFirst.LastError);

        await ProcessWithAsync(sender, options);
        await ProcessWithAsync(sender, options);
        var afterThird = await FindRowAsync(toEmail);
        Assert.Equal(EmailOutboxStatus.Failed, afterThird.Status);
        Assert.Equal(3, afterThird.Attempts);
        Assert.Null(afterThird.SentAt);

        // A failed email is never picked up again.
        Assert.Equal(0, await ProcessWithAsync(sender, options));
        Assert.Equal(3, sender.Calls);
    }

    [Fact]
    public async Task Processor_WaitsForTheRetryDelay_BeforeTryingAgain()
    {
        var toEmail = NewAddress();
        await QueueAsync(NewEmail(toEmail));
        var sender = new FailingSender();
        var options = new EmailOutboxConfig { MaxAttempts = 3, RetryBaseDelaySeconds = 3600 };

        Assert.Equal(1, await ProcessWithAsync(sender, options));
        Assert.Equal(0, await ProcessWithAsync(sender, options));

        var row = await FindRowAsync(toEmail);
        Assert.Equal(1, row.Attempts);
        Assert.True(row.NextAttemptAt > DateTime.UtcNow.AddMinutes(55), $"NextAttemptAt was {row.NextAttemptAt:O}");
    }

    [Fact]
    public async Task SmtpSender_ReturnsAFailure_WhenTheServerCannotBeReached()
    {
        var sender = new SmtpEmailSender(Options.Create(new EmailConfiguration
        {
            SMTPServer = "127.0.0.1",
            SMTPPort = 1,
            EnableSSL = false,
            FromEmail = TestSettings.SenderEmail
        }));

        var result = await sender.SendAsync(NewEmail(NewAddress()), default);

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public async Task Worker_DeliversQueuedEmails_InTheBackground()
    {
        var toEmail = NewAddress();
        // Registered after the factory's own in-memory settings, so these win.
        await using var host = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["EmailOutbox:Enabled"] = "true",
                ["EmailOutbox:PollIntervalSeconds"] = "1"
            })));

        using (var scope = host.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<IEmailOutbox>().Queue(NewEmail(toEmail));
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().SaveChangesAsync();
        }

        Assert.NotNull(await _factory.Mailpit.WaitForMessageToAsync(toEmail, MailTimeout));
        var deadline = DateTime.UtcNow + MailTimeout;
        EmailOutboxMessage row;
        do row = await FindRowAsync(toEmail);
        while (row.Status != EmailOutboxStatus.Sent && DateTime.UtcNow < deadline && await Delay());
        Assert.Equal(EmailOutboxStatus.Sent, row.Status);
    }

    private static async Task<bool> Delay()
    {
        await Task.Delay(200);
        return true;
    }

    private static string NewAddress() => $"user-{Guid.NewGuid():N}@tests.local";

    private static EmailMessage NewEmail(string toEmail, string subject = "Test email") =>
        new(toEmail, "Test User", subject, "<!DOCTYPE html><html><body><p>Hello from the tests</p></body></html>");

    private async Task QueueAsync(EmailMessage email)
    {
        using var scope = _factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<IEmailOutbox>().Queue(email);
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().SaveChangesAsync();
    }

    private async Task<int> ProcessWithAsync(IEmailSender sender, EmailOutboxConfig options)
    {
        using var scope = _factory.Services.CreateScope();
        var processor = new EmailOutboxProcessor(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            sender,
            scope.ServiceProvider.GetRequiredService<IInvoicePdfRenderer>(),
            Options.Create(options),
            NullLogger<EmailOutboxProcessor>.Instance);
        return await processor.ProcessDueAsync(default);
    }

    private async Task<int> CountRowsAsync(string toEmail)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages
            .CountAsync(message => message.ToEmail == toEmail);
    }

    private async Task<EmailOutboxMessage> FindRowAsync(string toEmail)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages
            .AsNoTracking()
            .SingleAsync(message => message.ToEmail == toEmail);
    }

    private sealed class FailingSender : IEmailSender
    {
        public const string Error = "SmtpCommandException: mailbox unavailable";

        public int Calls { get; private set; }

        public Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(EmailSendResult.Failed(Error));
        }
    }
}
