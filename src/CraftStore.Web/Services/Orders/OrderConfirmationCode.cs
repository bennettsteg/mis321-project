using System.Security.Cryptography;

namespace CraftStore.Web.Services.Orders;

/// <summary>
/// Makes Order Confirmation Codes like "CS-7K3P9QXM". The code is the only key a Guest needs to look up an Order, so
/// it comes from a cryptographic random generator (unguessable, unlike an order number). Letters and digits that
/// are easy to confuse (0/O, 1/I/L) are left out so the code is easy to read back over the phone.
/// </summary>
public static class OrderConfirmationCode
{
    public const string Prefix = "CS-";
    public const int RandomLength = 8;
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    public static string New() =>
        Prefix + new string(RandomNumberGenerator.GetItems<char>(Alphabet, RandomLength));

    /// <summary>Whether <paramref name="code"/> (already upper-cased) looks like a code this class makes.</summary>
    public static bool HasValidShape(string? code) =>
        code?.Length == Prefix.Length + RandomLength && code.StartsWith(Prefix, StringComparison.Ordinal) && code[Prefix.Length..].All(Alphabet.Contains);
}
