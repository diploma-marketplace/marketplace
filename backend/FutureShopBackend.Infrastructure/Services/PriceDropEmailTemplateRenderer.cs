using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Interfaces;
using System.Globalization;
using System.Net;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Renders HTML and plain-text email templates notifying wishlist followers about a product price drop.
/// HTML-encodes user-supplied fields to prevent injection in email clients.
/// </summary>
public sealed class PriceDropEmailTemplateRenderer : IPriceDropEmailTemplateRenderer
{
    public EmailMessage RenderPriceDropEmail(PriceDropEmailModel model)
    {
        var savingsUah = Math.Max(0m, model.OldPriceUah - model.NewPriceUah);
        var discountPercent = model.OldPriceUah > 0
            ? Math.Round(savingsUah / model.OldPriceUah * 100m, 1)
            : 0m;

        var oldPriceFormatted = model.OldPriceUah.ToString("N2", CultureInfo.InvariantCulture);
        var newPriceFormatted = model.NewPriceUah.ToString("N2", CultureInfo.InvariantCulture);
        var savingsFormatted = savingsUah.ToString("N2", CultureInfo.InvariantCulture);
        var discountFormatted = discountPercent.ToString("0.#", CultureInfo.InvariantCulture);

        var recipientName = string.IsNullOrWhiteSpace(model.RecipientName)
            ? "Customer"
            : model.RecipientName.Trim();

        var safeRecipient = WebUtility.HtmlEncode(recipientName);
        var safeTitle = WebUtility.HtmlEncode(model.ProductTitle);
        var safeUrl = WebUtility.HtmlEncode(model.ProductUrl);

        var subject = $"Price drop (-{discountFormatted}%): {model.ProductTitle}";

        var textBody =
            $"Hello {recipientName},\n\n" +
            $"Good news! A product you are tracking in your Future Market wishlist just dropped in price:\n\n" +
            $"Product: {model.ProductTitle}\n" +
            $"Previous price: {oldPriceFormatted} UAH\n" +
            $"New price: {newPriceFormatted} UAH\n" +
            $"You save: {savingsFormatted} UAH (-{discountFormatted}%)\n\n" +
            $"View product: {model.ProductUrl}\n\n" +
            "— Future Market Team";

        var htmlBody = $"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="utf-8" />
              <title>{WebUtility.HtmlEncode(subject)}</title>
            </head>
            <body style="font-family: Arial, sans-serif; color: #1f2937; background-color: #f9fafb; margin: 0; padding: 24px;">
              <div style="max-width: 600px; margin: 0 auto; background-color: #ffffff; border-radius: 8px; padding: 24px; border: 1px solid #e5e7eb;">
                <h2 style="margin-top: 0; color: #111827;">Price Drop Alert</h2>
                <p>Hello {safeRecipient},</p>
                <p>A product you are tracking in your <strong>Future Market</strong> wishlist is now available at a lower price:</p>
                <div style="background-color: #f3f4f6; border-radius: 6px; padding: 16px; margin: 16px 0;">
                  <p style="margin: 0 0 8px 0; font-size: 16px; font-weight: bold; color: #111827;">{safeTitle}</p>
                  <p style="margin: 4px 0;">
                    <span style="text-decoration: line-through; color: #6b7280;">{oldPriceFormatted} UAH</span>
                    &nbsp;&rarr;&nbsp;
                    <strong style="color: #059669; font-size: 18px;">{newPriceFormatted} UAH</strong>
                  </p>
                  <p style="margin: 4px 0 0 0; color: #059669; font-weight: bold;">You save {savingsFormatted} UAH (-{discountFormatted}%)</p>
                </div>
                <p style="margin: 24px 0;">
                  <a href="{safeUrl}" style="display: inline-block; background-color: #2563eb; color: #ffffff; text-decoration: none; padding: 10px 20px; border-radius: 6px; font-weight: bold;">View Product</a>
                </p>
                <p style="font-size: 12px; color: #6b7280; margin-bottom: 0;">You received this email because price-drop tracking is enabled for this item in your Future Market wishlist.</p>
              </div>
            </body>
            </html>
            """;

        return new EmailMessage
        {
            ToEmail = model.RecipientEmail,
            ToName = recipientName,
            Subject = subject,
            HtmlBody = htmlBody,
            TextBody = textBody
        };
    }
}
