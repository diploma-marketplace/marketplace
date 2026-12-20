namespace FutureShopBackend.Application.Validation;

/// <summary>
/// Validates Ukrainian tax identification codes: RNOKPP (10 digits for FOP)
/// and EDRPOU (8 digits for legal entities / companies), including checksum verification.
/// </summary>
public static class TaxCodeValidator
{
    private static readonly int[] RnokppWeights = [-1, 5, 7, 9, 4, 6, 10, 5, 7];

    private static readonly int[] EdrpouWeightsRange1 = [1, 2, 3, 4, 5, 6, 7];
    private static readonly int[] EdrpouWeightsRange1Alt = [3, 4, 5, 6, 7, 8, 9];

    private static readonly int[] EdrpouWeightsRange2 = [7, 1, 2, 3, 4, 5, 6];
    private static readonly int[] EdrpouWeightsRange2Alt = [9, 3, 4, 5, 6, 7, 8];

    /// <summary>
    /// Validates a 10-digit RNOKPP code for sole proprietors (FOP).
    /// </summary>
    public static bool IsValidRnokpp(string? code)
    {
        if (string.IsNullOrEmpty(code) || code.Length != 10 || !code.All(char.IsAsciiDigit))
            return false;

        var sum = 0;
        for (var i = 0; i < 9; i++)
        {
            sum += (code[i] - '0') * RnokppWeights[i];
        }

        var controlDigit = ((sum % 11) + 11) % 11 % 10;
        return controlDigit == code[9] - '0';
    }

    /// <summary>
    /// Validates an 8-digit EDRPOU code for legal entities (companies).
    /// </summary>
    public static bool IsValidEdrpou(string? code)
    {
        if (string.IsNullOrEmpty(code) || code.Length != 8 || !code.All(char.IsAsciiDigit))
            return false;

        var numericValue = int.Parse(code);
        var useMidRange = numericValue is > 30_000_000 and < 60_000_000;

        var weights = useMidRange ? EdrpouWeightsRange2 : EdrpouWeightsRange1;
        var altWeights = useMidRange ? EdrpouWeightsRange2Alt : EdrpouWeightsRange1Alt;

        var sum = 0;
        for (var i = 0; i < 7; i++)
        {
            sum += (code[i] - '0') * weights[i];
        }

        var remainder = sum % 11;
        if (remainder == 10)
        {
            var altSum = 0;
            for (var i = 0; i < 7; i++)
            {
                altSum += (code[i] - '0') * altWeights[i];
            }

            remainder = altSum % 11;
            if (remainder == 10)
                remainder = 0;
        }

        return remainder == code[7] - '0';
    }
}
