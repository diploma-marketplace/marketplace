using FutureShopBackend.Application.Exceptions;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FutureShopBackend.Application.Validation;

/// <summary>
/// Strict security guard that blocks real bank card data (PAN, CVV/CVC, expiry dates, cardholder fields, track data)
/// from entering or being persisted by the sandbox payment module.
/// </summary>
public static partial class SandboxPaymentGuard
{
    public const string RealCardDataErrorCode = "REAL_CARD_DATA_FORBIDDEN";
    public const string InvalidSandboxTokenErrorCode = "INVALID_SANDBOX_TOKEN";

    public const string RealCardDataErrorMessage =
        "Real bank card details are strictly prohibited. This platform only supports sandbox test payments without card data.";

    private static readonly HashSet<string> ForbiddenFieldNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "card",
        "cardnumber",
        "cardnum",
        "cardno",
        "pan",
        "primaryaccountnumber",
        "creditcard",
        "creditcardnumber",
        "debitcard",
        "debitcardnumber",
        "bankcard",
        "bankcardnumber",
        "carddetails",
        "cardinfo",
        "carddata",
        "paymentcard",
        "cvv",
        "cvc",
        "cvv2",
        "cvc2",
        "cid",
        "csc",
        "securitycode",
        "cardsecuritycode",
        "cardcode",
        "expiry",
        "expirydate",
        "expiration",
        "expirationdate",
        "expmonth",
        "expyear",
        "expirymonth",
        "expiryyear",
        "cardexpiry",
        "cardexpiration",
        "cardholder",
        "cardholdername",
        "holdername",
        "nameoncard",
        "track1",
        "track2",
        "trackdata",
        "magstripe",
        "pin",
        "pinblock",
        "cardpin",
        "iban",
        "bankaccount",
        "bankaccountnumber",
        "accountnumber",
        "routingnumber"
    };

    /// <summary>
    /// Recursively inspects a JSON payment payload and rejects any forbidden bank-card field name
    /// or value resembling a real payment card number, expiry date, or CVV.
    /// Never includes raw submitted values in exception messages.
    /// </summary>
    public static void ValidateJsonPayload(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (IsForbiddenFieldName(property.Name))
                    {
                        throw new BadRequestException(RealCardDataErrorMessage, RealCardDataErrorCode);
                    }

                    ValidateJsonPayload(property.Value);
                }
                break;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    ValidateJsonPayload(item);
                }
                break;

            case JsonValueKind.String:
                var stringValue = element.GetString();
                if (!string.IsNullOrWhiteSpace(stringValue) &&
                    (LooksLikeBankCardNumber(stringValue) || LooksLikeCardExpiry(stringValue)))
                {
                    throw new BadRequestException(RealCardDataErrorMessage, RealCardDataErrorCode);
                }
                break;

            case JsonValueKind.Number:
                var rawNumber = element.GetRawText();
                if (rawNumber.Length >= 13 && LooksLikeBankCardNumber(rawNumber))
                {
                    throw new BadRequestException(RealCardDataErrorMessage, RealCardDataErrorCode);
                }
                break;
        }
    }

    /// <summary>
    /// Validates and normalizes an optional sandbox payment token.
    /// Rejects any value resembling bank card data and requires the explicit "sbx_" sandbox token prefix.
    /// </summary>
    public static string? ValidateAndNormalizeSandboxToken(string? sandboxToken)
    {
        if (string.IsNullOrWhiteSpace(sandboxToken))
        {
            return null;
        }

        var trimmed = sandboxToken.Trim();

        // Block PANs, formatted card numbers, expiry dates, and standalone 3-4 digit CVV-like codes first.
        if (LooksLikeBankCardNumber(trimmed) ||
            LooksLikeCardExpiry(trimmed) ||
            StandaloneCvvRegex().IsMatch(trimmed))
        {
            throw new BadRequestException(RealCardDataErrorMessage, RealCardDataErrorCode);
        }

        if (!AllowedSandboxTokenRegex().IsMatch(trimmed))
        {
            throw new BadRequestException(
                "SandboxToken must be an opaque sandbox token starting with 'sbx_' (e.g. 'sbx_tok_approve'). Real card data is not permitted.",
                InvalidSandboxTokenErrorCode);
        }

        return trimmed;
    }

    /// <summary>
    /// Checks whether a JSON property name represents a forbidden bank card or banking credential field.
    /// </summary>
    public static bool IsForbiddenFieldName(string? propertyName)
    {
        if (string.IsNullOrWhiteSpace(propertyName))
        {
            return false;
        }

        var normalized = new StringBuilder(propertyName.Length);
        foreach (var ch in propertyName)
        {
            if (char.IsLetterOrDigit(ch))
            {
                normalized.Append(char.ToLowerInvariant(ch));
            }
        }

        return ForbiddenFieldNames.Contains(normalized.ToString());
    }

    /// <summary>
    /// Detects 13-19 digit sequences (optionally separated by spaces, dashes, or dots) that pass the Luhn algorithm
    /// or match known payment card network BIN prefixes.
    /// </summary>
    public static bool LooksLikeBankCardNumber(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        foreach (Match match in CardCandidateRegex().Matches(value))
        {
            var digits = ExtractDigits(match.Value);
            if (digits.Length is < 13 or > 19)
            {
                continue;
            }

            if (PassesLuhn(digits) || MatchesKnownCardNetworkPrefix(digits))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Detects bank card expiry date patterns such as "12/28" or "05/2029".
    /// </summary>
    public static bool LooksLikeCardExpiry(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return CardExpiryRegex().IsMatch(value);
    }

    /// <summary>
    /// Verifies a digit-only string using the ISO/IEC 7812 Luhn checksum algorithm.
    /// </summary>
    public static bool PassesLuhn(string digits)
    {
        if (string.IsNullOrEmpty(digits) || digits.Length is < 13 or > 19)
        {
            return false;
        }

        var sum = 0;
        var doubleNext = false;

        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var ch = digits[i];
            if (ch is < '0' or > '9')
            {
                return false;
            }

            var digit = ch - '0';
            if (doubleNext)
            {
                digit *= 2;
                if (digit > 9)
                {
                    digit -= 9;
                }
            }

            sum += digit;
            doubleNext = !doubleNext;
        }

        return sum % 10 == 0;
    }

    private static bool MatchesKnownCardNetworkPrefix(string digits)
    {
        if (digits.Length < 13)
        {
            return false;
        }

        // Visa (4...)
        if (digits[0] == '4')
        {
            return true;
        }

        var prefix2 = int.Parse(digits[..2]);
        var prefix4 = int.Parse(digits[..4]);

        // Mastercard (51-55, 2221-2720), Amex (34, 37), Diners (36, 38), UnionPay (62), Discover (65, 6011), Maestro (50, 56-69), JCB (3528-3589), Mir (2200-2204)
        return prefix2 is (>= 51 and <= 55) or 34 or 37 or 36 or 38 or 62 or 65 or 50 or (>= 56 and <= 69)
            || prefix4 is (>= 2221 and <= 2720) or 6011 or (>= 3528 and <= 3589) or (>= 2200 and <= 2204);
    }

    private static string ExtractDigits(string input)
    {
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (ch is >= '0' and <= '9')
            {
                sb.Append(ch);
            }
        }

        return sb.ToString();
    }

    [GeneratedRegex(@"(?<!\d)(?:\d[\s\-\.]*){13,19}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex CardCandidateRegex();

    [GeneratedRegex(@"(?<!\d)(?:0[1-9]|1[0-2])\s*/\s*(?:\d{2}|\d{4})(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex CardExpiryRegex();

    [GeneratedRegex(@"^\d{3,4}$", RegexOptions.CultureInvariant)]
    private static partial Regex StandaloneCvvRegex();

    [GeneratedRegex(@"^sbx_[a-zA-Z0-9_-]{4,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex AllowedSandboxTokenRegex();
}
