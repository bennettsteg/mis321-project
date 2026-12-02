namespace CraftStore.Web.Services.Orders;

/// <summary>
/// Simulated payment, no gateway or charge: a card is "accepted" if well-formed (Luhn checksum, unexpired). Only the
/// last four digits are kept.
/// Test card: 4242 4242 4242 4242, any future expiry, any 3-digit code.
/// </summary>
public static class DemoCard
{
    /// <summary>The card number with spaces and dashes removed, as shoppers often type them.</summary>
    public static string Digits(string cardNumber) =>
        new(cardNumber.Where(c => c is not (' ' or '-')).ToArray());

    /// <summary>13-19 digits passing the Luhn checksum used by real card numbers.</summary>
    public static bool IsValidNumber(string cardNumber)
    {
        var digits = Digits(cardNumber);
        if (digits.Length is < 13 or > 19 || !digits.All(char.IsAsciiDigit))
            return false;

        // Luhn: from the right, double every second digit (minus 9 if two digits) and sum; valid sums end in 0.
        // Catches most typos, like a wrong or swapped digit.
        var sum = 0;
        for (var i = 0; i < digits.Length; i++)
        {
            var digit = digits[digits.Length - 1 - i] - '0';
            if (i % 2 == 1)
            {
                digit *= 2;
                if (digit > 9)
                    digit -= 9;
            }
            sum += digit;
        }
        return sum % 10 == 0;
    }

    /// <summary>Valid through the last day of the expiry month: "10/26" works all of October 2026.</summary>
    public static bool IsExpired(string mmYy, DateTimeOffset now)
    {
        var parts = mmYy.Split('/', StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !int.TryParse(parts[0], out var month) || !int.TryParse(parts[1], out var year)
            || month is < 1 or > 12)
            return true;

        var expiryMonth = new DateOnly(2000 + year, month, 1);
        var thisMonth = new DateOnly(now.UtcDateTime.Year, now.UtcDateTime.Month, 1);
        return expiryMonth < thisMonth;
    }

    public static string Last4(string cardNumber) => Digits(cardNumber)[^4..];
}
