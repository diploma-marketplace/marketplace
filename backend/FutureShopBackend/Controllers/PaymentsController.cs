using FutureShopBackend.Application.DTO.Commerce;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FutureShopBackend.Api.Controllers;

/// <summary>
/// Stripe invoice payment endpoints for orders. No real bank card data is accepted or stored.
/// </summary>
[ApiController]
[Route("api/payments")]
[Authorize(Roles = "User, Company, Admin")]
[Produces("application/json")]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
public class PaymentsController(IPaymentService paymentService) : ControllerBase
{
    /// <summary>
    /// Creates a Stripe invoice for an order and returns its hosted payment URL (rejects real bank card numbers).
    /// </summary>
    [HttpPost("/api/payment/test-checkout")]
    [ProducesResponseType(typeof(PaymentDetailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentDetailsResponse>> TestCheckout(
        [FromBody] TestCheckoutRequest request,
        CancellationToken cancellationToken)
    {
        var payment = await paymentService.ProcessTestCheckoutAsync(request, cancellationToken);
        return Ok(payment);
    }

    /// <summary>
    /// Creates a Stripe invoice payment session for an order.
    /// </summary>
    [HttpPost("checkout")]
    [ProducesResponseType(typeof(PaymentDetailsResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentDetailsResponse>> InitiateTestPayment(
        [FromBody] InitiateTestPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var payment = await paymentService.InitiateTestPaymentAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetPaymentByOrderId), new { orderId = payment.OrderId }, payment);
    }

    /// <summary>
    /// Verifies with Stripe whether the invoice was paid and transitions the order to Paid when confirmed.
    /// </summary>
    [HttpPost("{paymentId:int}/confirm")]
    [ProducesResponseType(typeof(PaymentDetailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentDetailsResponse>> ConfirmTestPayment(
        int paymentId,
        [FromBody] ConfirmTestPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var payment = await paymentService.ConfirmTestPaymentAsync(paymentId, request, cancellationToken);
        return Ok(payment);
    }

    /// <summary>
    /// Voids an open Stripe invoice and marks the payment transaction as failed/cancelled.
    /// </summary>
    [HttpPost("{paymentId:int}/cancel")]
    [ProducesResponseType(typeof(PaymentDetailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentDetailsResponse>> CancelPayment(
        int paymentId,
        CancellationToken cancellationToken)
    {
        var payment = await paymentService.CancelPaymentAsync(paymentId, cancellationToken);
        return Ok(payment);
    }

    /// <summary>
    /// Retrieves payment status for an order, automatically syncing pending Stripe invoices.
    /// </summary>
    [HttpGet("order/{orderId:int}")]
    [ProducesResponseType(typeof(PaymentDetailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentDetailsResponse>> GetPaymentByOrderId(
        int orderId,
        CancellationToken cancellationToken)
    {
        var payment = await paymentService.GetPaymentByOrderIdAsync(orderId, cancellationToken);
        return Ok(payment);
    }

    /// <summary>
    /// Receives verified Stripe webhook events (e.g. invoice.paid, invoice.payment_failed, invoice.voided).
    /// Reads the raw request body verbatim as required by Stripe signature verification.
    /// </summary>
    [HttpPost("webhook")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> StripeWebhook(CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(HttpContext.Request.Body);
        var payload = await reader.ReadToEndAsync(cancellationToken);
        var signatureHeader = Request.Headers["Stripe-Signature"].ToString();

        await paymentService.HandleWebhookAsync(payload, signatureHeader, cancellationToken);
        return Ok();
    }
}
