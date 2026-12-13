using System.Globalization;
using Billing.Application.Emails;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Billing.Infrastructure.Invoices;

/// <summary>
/// The invoice PDF (A4), built with QuestPDF from what was copied onto the invoice at issue, so it never changes
/// with later edits to the plan, the organization or our company.
/// </summary>
public sealed class InvoicePdfRenderer : IInvoicePdfRenderer
{
    private const string Muted = "#666666";
    private const string Rule = "#dddddd";

    static InvoicePdfRenderer()
    {
        // Free for companies under USD 1M yearly revenue; above that a paid licence is needed (agreed 2026-12-13).
        QuestPDF.Settings.License = LicenseType.Community;
    }

    private readonly AppDbContext _context;

    public InvoicePdfRenderer(AppDbContext context)
    {
        _context = context;
    }

    public async Task<EmailAttachment?> RenderAsync(Guid invoiceId, CancellationToken cancellationToken = default)
    {
        // Also used by the email worker, which has no tenant: the invoice id is the only condition.
        var invoice = await _context.BillingInvoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(item => item.Lines)
            .FirstOrDefaultAsync(item => item.Id == invoiceId, cancellationToken);
        if (invoice == null)
            return null;

        var subscription = await _context.TenantSubscriptions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(item => item.Id == invoice.TenantSubscriptionId && item.TenantId == invoice.TenantId)
            .Select(item => new
            {
                item.TrialEndsAt,
                item.StartedAt,
                Applications = item.PlanApplications.OrderBy(application => application.SortOrder).Select(application => application.Application.Name).ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        var bytes = Render(invoice, subscription?.Applications ?? [], subscription?.TrialEndsAt, subscription?.StartedAt);
        return new EmailAttachment($"{invoice.Number}.pdf", "application/pdf", bytes);
    }

    public static byte[] Render(BillingInvoice invoice, IReadOnlyList<string> applications, DateTime? trialEndsAt, DateTime? startedAt)
    {
        var paid = invoice.Status == InvoiceStatus.Paid;
        var payableUntil = BillingPeriod.LastDay(BillingPeriod.NextStart(invoice.DueOn, invoice.IntervalSnapshot));
        var period = invoice.IntervalSnapshot == BillingInterval.Yearly ? "yearly" : "monthly";

        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(48);
            page.DefaultTextStyle(style => style.FontSize(10).FontColor("#111111"));

            page.Header().PaddingBottom(20).Row(row =>
            {
                row.RelativeItem().Column(seller =>
                {
                    seller.Item().Text(Or(invoice.SellerName, "Billing")).FontSize(14).SemiBold();
                    if (!string.IsNullOrWhiteSpace(invoice.SellerAddress))
                        seller.Item().Text(invoice.SellerAddress).FontColor(Muted);
                    if (!string.IsNullOrWhiteSpace(invoice.SellerEmail))
                        seller.Item().Text(invoice.SellerEmail).FontColor(Muted);
                });
                row.ConstantItem(200).AlignRight().Column(title =>
                {
                    title.Item().AlignRight().Text("INVOICE").FontSize(26).SemiBold().LetterSpacing(0.08f);
                    title.Item().AlignRight().Text(invoice.Number).FontSize(11).SemiBold();
                    title.Item().AlignRight().PaddingTop(6).Border(1.5f).PaddingVertical(2).PaddingHorizontal(8)
                        .Text(StatusLabel(invoice.Status)).FontSize(9).SemiBold().LetterSpacing(0.06f);
                });
            });

            page.Content().Column(content =>
            {
                content.Spacing(18);

                content.Item().BorderTop(1).BorderBottom(1).BorderColor(Rule).PaddingVertical(14).Row(row =>
                {
                    row.RelativeItem(6).Column(payer =>
                    {
                        payer.Item().PaddingBottom(4).Text("BILL TO").FontSize(8).SemiBold().FontColor(Muted);
                        payer.Item().Text(invoice.PayerName).SemiBold();
                        if (!string.IsNullOrWhiteSpace(invoice.PayerAddress))
                            payer.Item().Text(invoice.PayerAddress).FontColor("#444444");
                        if (!string.IsNullOrWhiteSpace(invoice.PayerEmail))
                            payer.Item().Text(invoice.PayerEmail).FontColor("#444444");
                    });
                    row.RelativeItem(5).Column(facts =>
                    {
                        facts.Item().PaddingBottom(4).Text("INVOICE DETAILS").FontSize(8).SemiBold().FontColor(Muted);
                        Fact(facts, "Issued", Date(DateOnly.FromDateTime(invoice.IssuedAt)));
                        if (paid && invoice.PaidAt != null)
                            Fact(facts, "Paid", Date(DateOnly.FromDateTime(invoice.PaidAt.Value)));
                        else
                        {
                            Fact(facts, "Due", Date(invoice.DueOn));
                            Fact(facts, "Payable until", Date(payableUntil));
                        }
                        Fact(facts, "Kind", KindLabel(invoice.Kind));
                        Fact(facts, "Pay with", "Cash or bank transfer");
                    });
                });

                content.Item().Row(row =>
                {
                    Summary(row, "Plan", $"{invoice.PlanNameSnapshot}, {period}");
                    if (applications.Count > 0)
                        Summary(row, "Applications", string.Join(", ", applications));
                    Summary(row, "Region", $"{invoice.RegionCodeSnapshot} ({invoice.Currency})");
                    if (trialEndsAt != null && startedAt != null)
                        Summary(row, "Trial", $"{Date(DateOnly.FromDateTime(startedAt.Value))} – {Date(DateOnly.FromDateTime(trialEndsAt.Value).AddDays(-1))}");
                });

                content.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(6);
                        columns.RelativeColumn(1);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(2);
                    });
                    table.Header(header =>
                    {
                        HeaderCell(header.Cell(), "DESCRIPTION", false);
                        HeaderCell(header.Cell(), "QTY", true);
                        HeaderCell(header.Cell(), "UNIT PRICE", true);
                        HeaderCell(header.Cell(), "AMOUNT", true);
                    });
                    foreach (var line in invoice.Lines.OrderBy(line => line.SortOrder))
                    {
                        table.Cell().BorderBottom(1).BorderColor("#e3e3e3").PaddingVertical(8).Column(cell =>
                        {
                            cell.Item().Text(line.Description);
                            if (line.PeriodStart != null && line.PeriodEnd != null)
                                cell.Item().Text(LinePeriod(line, invoice)).FontSize(8.5f).FontColor(Muted);
                        });
                        BodyCell(table.Cell(), line.Quantity.ToString(CultureInfo.InvariantCulture));
                        BodyCell(table.Cell(), Amount(line.UnitAmount, invoice.Currency));
                        BodyCell(table.Cell(), Amount(line.LineTotal, invoice.Currency));
                    }
                });

                content.Item().AlignRight().Width(220).BorderTop(1.5f).PaddingTop(8).Row(row =>
                {
                    row.RelativeItem().Text("Total").FontSize(12).SemiBold();
                    row.RelativeItem().AlignRight().Text(CurrencyRules.Format(invoice.Total, invoice.Currency)).FontSize(12).SemiBold();
                });

                content.Item().Border(1).BorderColor(Rule).Padding(14).Column(pay =>
                {
                    if (paid)
                    {
                        pay.Item().Text("Paid").SemiBold();
                        pay.Item().Text("Nothing is owed on this invoice.").FontColor("#333333");
                        return;
                    }
                    pay.Item().PaddingBottom(4).Text("How to pay").SemiBold();
                    pay.Item().Text($"Pay by bank transfer or in cash. {ContactText(invoice)} Quote {invoice.Number} as the reference.")
                        .FontColor("#333333");
                });
            });

            page.Footer().BorderTop(1).BorderColor(Rule).PaddingTop(8).Row(row =>
            {
                row.RelativeItem().Text(string.Join(" · ", new[] { invoice.SellerName, invoice.SellerAddress }.Where(value => !string.IsNullOrWhiteSpace(value))))
                    .FontSize(8).FontColor("#777777");
                row.ConstantItem(80).AlignRight().Text(text =>
                {
                    text.DefaultTextStyle(style => style.FontSize(8).FontColor("#777777"));
                    text.Span("Page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            });
        })).GeneratePdf();
    }

    private static string ContactText(BillingInvoice invoice) => string.IsNullOrWhiteSpace(invoice.SellerEmail)
        ? "Contact us to arrange it."
        : $"Contact us at {invoice.SellerEmail} to arrange it.";

    private static string LinePeriod(BillingInvoiceLine line, BillingInvoice invoice)
    {
        var range = $"{Date(line.PeriodStart!.Value)} – {Date(BillingPeriod.LastDay(line.PeriodEnd!.Value))}";
        // An unpaid first invoice's period moves to the payment date (paying ends the trial that day).
        return invoice.Kind == InvoiceKind.First && invoice.Status != InvoiceStatus.Paid
            ? $"{range}, or one {(invoice.IntervalSnapshot == BillingInterval.Yearly ? "year" : "month")} from the day it is paid"
            : range;
    }

    private static void Fact(ColumnDescriptor column, string label, string value)
        => column.Item().Row(row =>
        {
            row.RelativeItem().Text(label).FontColor(Muted);
            row.RelativeItem().AlignRight().Text(value).Medium();
        });

    private static void Summary(RowDescriptor row, string label, string value)
        => row.RelativeItem().PaddingRight(12).Column(column =>
        {
            column.Item().Text(label.ToUpperInvariant()).FontSize(8).SemiBold().FontColor(Muted);
            column.Item().Text(value).SemiBold();
        });

    private static void HeaderCell(IContainer cell, string text, bool right)
    {
        var container = cell.BorderBottom(1.5f).PaddingBottom(6);
        (right ? container.AlignRight() : container).Text(text).FontSize(8).SemiBold().FontColor("#777777");
    }

    private static void BodyCell(IContainer cell, string text)
        => cell.BorderBottom(1).BorderColor("#e3e3e3").PaddingVertical(8).AlignRight().Text(text);

    private static string Amount(decimal amount, Currency currency)
        => CurrencyRules.Round(amount, currency).ToString("N" + CurrencyRules.Decimals(currency), CultureInfo.InvariantCulture);

    private static string Date(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    private static string Or(string value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value;

    private static string StatusLabel(InvoiceStatus status) => status switch
    {
        InvoiceStatus.PartiallyPaid => "PARTIALLY PAID",
        _ => status.ToString().ToUpperInvariant()
    };

    private static string KindLabel(InvoiceKind kind) => kind switch
    {
        InvoiceKind.First => "First invoice",
        InvoiceKind.PlanChange => "Plan change",
        _ => kind.ToString()
    };
}
