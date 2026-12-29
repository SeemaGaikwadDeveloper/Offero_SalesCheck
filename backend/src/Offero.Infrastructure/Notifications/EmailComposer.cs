using System.Globalization;
using System.Net;
using System.Text;

namespace Offero.Infrastructure.Notifications;

public sealed record EmailContent(string Subject, string Html, string Text);

/// <summary>A sale as shown in an alert e-mail.</summary>
public sealed record AlertSaleView(
    Guid Id, string Title, string RetailerName, int? DiscountMinPct, int? DiscountMaxPct, string? DiscountText,
    DateTimeOffset? EndsAt, bool EndingSoon, bool IsSample, string Link);

/// <summary>
/// German and English e-mail texts. Plain C# instead of a template engine: few templates, every
/// dynamic value is HTML-encoded, and there is a text part for every HTML part.
/// </summary>
public static class EmailComposer
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    private static bool De(string locale) => locale != "en";

    public static EmailContent ConfirmEmail(string locale, string brand, string link) => De(locale)
        ? Simple($"Bitte bestätige deine E-Mail-Adresse für {brand}",
            "Willkommen!", $"Bitte bestätige deine E-Mail-Adresse, um dein {brand}-Konto zu aktivieren.",
            "E-Mail-Adresse bestätigen", link,
            "Falls du dich nicht registriert hast, ignoriere diese E-Mail einfach.", brand)
        : Simple($"Please confirm your e-mail address for {brand}",
            "Welcome!", $"Please confirm your e-mail address to activate your {brand} account.",
            "Confirm e-mail address", link,
            "If you did not sign up, simply ignore this e-mail.", brand);

    public static EmailContent ResetPassword(string locale, string brand, string link) => De(locale)
        ? Simple($"Passwort für {brand} zurücksetzen",
            "Neues Passwort", "Über den folgenden Link kannst du ein neues Passwort festlegen. Er ist einen Tag gültig.",
            "Passwort zurücksetzen", link,
            "Falls du das nicht angefordert hast, ignoriere diese E-Mail – dein Passwort bleibt unverändert.", brand)
        : Simple($"Reset your {brand} password",
            "New password", "Use the link below to choose a new password. It is valid for one day.",
            "Reset password", link,
            "If you did not ask for this, ignore this e-mail – your password stays the same.", brand);

    public static EmailContent AlertsOptIn(string locale, string brand, string link) => De(locale)
        ? Simple($"Bestätige deine Sale-Benachrichtigungen von {brand}",
            "Fast geschafft",
            $"Du möchtest per E-Mail erfahren, wenn deine gemerkten Händler, Marken oder Geschäfte einen Sale starten. Bitte bestätige das mit einem Klick. Du kannst dich jederzeit über den Link in jeder Benachrichtigung abmelden.",
            "Benachrichtigungen bestätigen", link,
            "Ohne Bestätigung schicken wir dir keine Benachrichtigungen. Der Link ist 48 Stunden gültig.", brand)
        : Simple($"Confirm your sale alerts from {brand}",
            "Almost done",
            "You asked to be told by e-mail when your saved retailers, brands or stores start a sale. Please confirm with one click. You can unsubscribe at any time with the link in every alert.",
            "Confirm alerts", link,
            "Without confirmation we will not send you alerts. The link is valid for 48 hours.", brand);

    public static EmailContent Alerts(
        string locale, string brand, IReadOnlyList<AlertSaleView> sales, string settingsLink, string unsubscribeLink)
    {
        var de = De(locale);
        var subject = sales.Count == 1
            ? (de ? $"Neuer Sale: {sales[0].Title}" : $"New sale: {sales[0].Title}")
            : (de ? $"{sales.Count} neue Sales bei deinen Favoriten" : $"{sales.Count} new sales from your favourites");
        if (sales.All(s => s.EndingSoon))
        {
            subject = sales.Count == 1
                ? (de ? $"Endet bald: {sales[0].Title}" : $"Ending soon: {sales[0].Title}")
                : (de ? $"{sales.Count} Sales enden bald" : $"{sales.Count} sales are ending soon");
        }

        var html = new StringBuilder();
        var text = new StringBuilder();
        var intro = de ? "Das gibt es Neues bei deinen gemerkten Händlern, Marken und Geschäften:" : "Here is what's new from your saved retailers, brands and stores:";
        html.Append(CultureInfo.InvariantCulture, $"<p style=\"margin:0 0 16px\">{E(intro)}</p>");
        text.AppendLine(intro).AppendLine();

        foreach (var sale in sales)
        {
            var discount = Discount(sale, de);
            var ends = sale.EndsAt is { } end
                ? (de ? $"bis {Format(end, de)}" : $"until {Format(end, de)}")
                : (de ? "solange der Vorrat reicht" : "while stocks last");
            var tag = sale.EndingSoon ? (de ? "Endet bald · " : "Ending soon · ") : string.Empty;
            var sample = sale.IsSample ? (de ? " · Beispieldaten (kein echtes Angebot)" : " · Sample data (not a real offer)") : string.Empty;

            html.Append(CultureInfo.InvariantCulture, $"""
                <div style="border:1px solid #e7e2da;border-radius:12px;padding:14px 16px;margin:0 0 12px">
                  <p style="margin:0;font-size:12px;color:#6b6780">{E(tag + sale.RetailerName + sample)}</p>
                  <p style="margin:4px 0;font-size:16px;font-weight:600"><a href="{A(sale.Link)}" style="color:#1f1b3a">{E(sale.Title)}</a></p>
                  <p style="margin:0;font-size:14px;color:#1f1b3a">{E(discount is null ? ends : discount + " · " + ends)}</p>
                </div>
                """);
            text.AppendLine(CultureInfo.InvariantCulture, $"- {tag}{sale.RetailerName}: {sale.Title}{sample}");
            text.AppendLine(CultureInfo.InvariantCulture, $"  {(discount is null ? ends : discount + " · " + ends)}");
            text.AppendLine(CultureInfo.InvariantCulture, $"  {sale.Link}").AppendLine();
        }

        var why = de
            ? "Du bekommst diese E-Mail, weil du Sale-Benachrichtigungen bestätigt hast."
            : "You receive this e-mail because you confirmed sale alerts.";
        var settings = de ? "Einstellungen ändern" : "Change settings";
        var unsubscribe = de ? "Abmelden" : "Unsubscribe";
        html.Append(CultureInfo.InvariantCulture, $"""
            <p style="margin:24px 0 0;font-size:12px;color:#6b6780">{E(why)}<br>
              <a href="{A(settingsLink)}" style="color:#6b6780">{E(settings)}</a> · <a href="{A(unsubscribeLink)}" style="color:#6b6780">{E(unsubscribe)}</a></p>
            """);
        text.AppendLine(why)
            .AppendLine(CultureInfo.InvariantCulture, $"{settings}: {settingsLink}")
            .AppendLine(CultureInfo.InvariantCulture, $"{unsubscribe}: {unsubscribeLink}");

        return new EmailContent(subject, Layout(brand, html.ToString()), text.ToString());
    }

    internal static string? Discount(AlertSaleView sale, bool de)
    {
        var upTo = de ? "bis zu" : "up to";
        return (sale.DiscountMinPct, sale.DiscountMaxPct) switch
        {
            ({ } min, { } max) when min != max => $"{min}–{max} %",
            (_, { } max) => $"{upTo} {max} %",
            _ => sale.DiscountText,
        };
    }

    internal static string Format(DateTimeOffset value, bool de)
    {
        var local = TimeZoneInfo.ConvertTime(value, Berlin);
        return de
            ? local.ToString("dd.MM.yyyy, HH:mm 'Uhr'", CultureInfo.GetCultureInfo("de-DE"))
            : local.ToString("d MMM yyyy, HH:mm", CultureInfo.GetCultureInfo("en-GB"));
    }

    private static EmailContent Simple(string subject, string heading, string body, string button, string link, string footnote, string brand)
    {
        var html = $"""
            <h1 style="margin:0 0 12px;font-size:22px">{E(heading)}</h1>
            <p style="margin:0 0 20px">{E(body)}</p>
            <p style="margin:0 0 20px"><a href="{A(link)}" style="display:inline-block;background:#1f1b3a;color:#ffffff;text-decoration:none;padding:12px 20px;border-radius:999px;font-weight:600">{E(button)}</a></p>
            <p style="margin:0 0 8px;font-size:12px;color:#6b6780">{E(link)}</p>
            <p style="margin:16px 0 0;font-size:12px;color:#6b6780">{E(footnote)}</p>
            """;
        var text = $"{heading}\n\n{body}\n\n{button}: {link}\n\n{footnote}\n";
        return new EmailContent(subject, Layout(brand, html), text);
    }

    private static string Layout(string brand, string content) => $"""
        <!DOCTYPE html>
        <html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width"></head>
        <body style="margin:0;background:#faf7f2;font-family:Helvetica,Arial,sans-serif;color:#1f1b3a;line-height:1.5">
          <div style="max-width:560px;margin:0 auto;padding:24px 16px">
            <p style="margin:0 0 20px;font-size:22px;font-weight:700">{E(brand.ToLowerInvariant())}<span style="color:#ff5c45">.</span></p>
            <div style="background:#ffffff;border-radius:16px;padding:24px">{content}</div>
          </div>
        </body></html>
        """;

    private static string E(string value) => WebUtility.HtmlEncode(value);

    private static string A(string url) => WebUtility.HtmlEncode(url);
}
