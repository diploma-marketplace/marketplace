using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace FutureShopBackend.Api.Filters;

/// <summary>
/// Resource filter applied to sandbox payment endpoints that inspects incoming JSON payloads before model binding
/// and immediately rejects any forbidden bank-card fields or real card numbers without logging sensitive data.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RejectRealCardDataAttribute : Attribute, IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (request.ContentLength is > 0 || request.Body.CanRead)
        {
            request.EnableBuffering();
            request.Body.Position = 0;

            using var reader = new StreamReader(request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            var rawBody = await reader.ReadToEndAsync(context.HttpContext.RequestAborted);
            request.Body.Position = 0;

            if (!string.IsNullOrWhiteSpace(rawBody))
            {
                try
                {
                    using var doc = JsonDocument.Parse(rawBody);
                    SandboxPaymentGuard.ValidateJsonPayload(doc.RootElement);
                }
                catch (BadRequestException ex) when (ex.Code == SandboxPaymentGuard.RealCardDataErrorCode)
                {
                    var logger = context.HttpContext.RequestServices?
                        .GetService<ILogger<RejectRealCardDataAttribute>>();
                    var sanitizedPath = (request.Path.Value ?? string.Empty)
                        .Replace("\r", string.Empty)
                        .Replace("\n", string.Empty);
                    // Log only the route and rejection code; never log the rejected body or card values.
                    logger?.LogWarning(
                        "Rejected payment request to {Path} due to prohibited bank card data ({ErrorCode}).",
                        sanitizedPath,
                        ex.Code);

                    context.Result = new BadRequestObjectResult(new ApiErrorResponse
                    {
                        Status = StatusCodes.Status400BadRequest,
                        Code = ex.Code,
                        Message = ex.Message,
                        TraceId = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier,
                        Timestamp = DateTimeOffset.UtcNow
                    });
                    return;
                }
                catch (JsonException)
                {
                    // Let ASP.NET Core model binding return the standard 400 VALIDATION_ERROR for malformed JSON.
                }
            }
        }

        await next();
    }
}
