using Microsoft.Extensions.Options;
using Offero.Application.Notifications;
using Offero.Infrastructure.Accounts;
using Offero.Infrastructure.Jobs;
using Offero.Infrastructure.Notifications;

namespace Offero.Api.IntegrationTests;

/// <summary>Pure unit tests (no Docker) for tokens, e-mail texts and Berlin time arithmetic.</summary>
public class NotificationUnitTests
{
    private static NotificationSecrets Secrets(string key = "unit-test-signing-key-0123456789abcdef") =>
        new(Options.Create(new NotificationOptions { TokenSigningKey = key }));

    [Fact]
    public void Unsubscribe_token_round_trips_and_rejects_tampering()
    {
        var secrets = Secrets();
        var userId = Guid.NewGuid();
        var token = secrets.CreateUnsubscribeToken(userId);

        secrets.TryReadUnsubscribeToken(token, out var read).ShouldBeTrue();
        read.ShouldBe(userId);

        var tampered = Secrets().CreateUnsubscribeToken(Guid.NewGuid()).Split('.')[0] + "." + token.Split('.')[1];
        secrets.TryReadUnsubscribeToken(tampered, out _).ShouldBeFalse();
        Secrets("another-signing-key-0123456789abcdef!!").TryReadUnsubscribeToken(token, out _).ShouldBeFalse();
        secrets.TryReadUnsubscribeToken("not-a-token", out _).ShouldBeFalse();
        secrets.TryReadUnsubscribeToken("", out _).ShouldBeFalse();
    }

    [Fact]
    public void Ip_hash_never_contains_the_ip()
    {
        var hash = Secrets().HashIp("203.0.113.7")!;
        hash.Length.ShouldBe(64);
        hash.ShouldNotContain("203");
        Secrets().HashIp(null).ShouldBeNull();
    }

    [Fact]
    public void One_time_tokens_are_random_and_only_the_hash_is_kept()
    {
        var (a, hashA) = NotificationSecrets.NewOneTimeToken();
        var (b, _) = NotificationSecrets.NewOneTimeToken();
        a.ShouldNotBe(b);
        NotificationSecrets.HashOneTimeToken(a).ShouldBe(hashA);
        hashA.ShouldNotContain(a);
    }

    [Fact]
    public void Alert_email_encodes_content_and_has_settings_and_unsubscribe_links()
    {
        var sale = new AlertSaleView(Guid.NewGuid(), "Sale <b>50 %</b> & mehr", "Nordlicht", 20, 50, null,
            new DateTimeOffset(2027, 1, 15, 22, 59, 0, TimeSpan.Zero), EndingSoon: false, IsSample: true, "https://offero.example/sales/1");

        var mail = EmailComposer.Alerts("de", "Offero", [sale], "https://offero.example/account#alerts", "https://offero.example/unsubscribe?token=x");

        mail.Subject.ShouldBe("Neuer Sale: Sale <b>50 %</b> & mehr");
        mail.Html.ShouldContain("Sale &lt;b&gt;50 %&lt;/b&gt; &amp; mehr");
        mail.Html.ShouldNotContain("<b>50");
        mail.Html.ShouldContain("20–50 %");
        mail.Html.ShouldContain("15.01.2027, 23:59 Uhr"); // Berlin time
        mail.Html.ShouldContain("Beispieldaten");
        mail.Text.ShouldContain("https://offero.example/unsubscribe?token=x");
        mail.Text.ShouldContain("https://offero.example/account#alerts");
    }

    [Fact]
    public void Ending_soon_only_mails_say_so_in_english_too()
    {
        var sale = new AlertSaleView(Guid.NewGuid(), "Winter sale", "Nordlicht", null, 30, null, DateTimeOffset.UtcNow.AddHours(5),
            EndingSoon: true, IsSample: false, "https://offero.example/sales/1");
        var mail = EmailComposer.Alerts("en", "Offero", [sale, sale with { Id = Guid.NewGuid(), Title = "Spring sale" }], "s", "u");
        mail.Subject.ShouldBe("2 sales are ending soon");
        mail.Text.ShouldContain("up to 30 %");
    }

    [Fact]
    public void Account_emails_exist_in_both_languages()
    {
        EmailComposer.ConfirmEmail("de", "Offero", "https://x/confirm").Subject.ShouldContain("bestätige");
        EmailComposer.ConfirmEmail("en", "Offero", "https://x/confirm").Subject.ShouldContain("confirm");
        EmailComposer.AlertsOptIn("en", "Offero", "https://x/optin").Text.ShouldContain("https://x/optin");
        EmailComposer.ResetPassword("de", "Offero", "https://x/reset").Html.ShouldContain("https://x/reset");
    }

    [Theory]
    [InlineData("2027-01-15", 8, "2027-01-15T07:00:00Z")]  // CET (UTC+1)
    [InlineData("2027-07-15", 8, "2027-07-15T06:00:00Z")]  // CEST (UTC+2)
    [InlineData("2027-03-28", 0, "2027-03-27T23:00:00Z")]  // the night clocks change
    public void Berlin_hours_are_converted_with_daylight_saving(string date, int hour, string expectedUtc) =>
        OutboxDispatchJob.AtBerlinTime(DateTime.Parse(date), hour).ShouldBe(DateTimeOffset.Parse(expectedUtc));

    [Fact]
    public void Start_of_the_Berlin_day_is_midnight_local()
    {
        var lateEvening = new DateTimeOffset(2027, 1, 15, 23, 30, 0, TimeSpan.Zero); // 00:30 on the 16th in Berlin
        OutboxDispatchJob.StartOfBerlinDay(lateEvening).ShouldBe(new DateTimeOffset(2027, 1, 15, 23, 0, 0, TimeSpan.Zero));
    }

    [Theory]
    [InlineData("kim@example.com", "k•••m@example.com")]
    [InlineData("al@example.com", "a•••@example.com")]
    [InlineData("broken", "•••")]
    public void Emails_are_masked_on_the_unsubscribe_page(string email, string masked) =>
        UnsubscribeService.Mask(email).ShouldBe(masked);
}
