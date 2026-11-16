using System.Security.Cryptography;

namespace CraftStore.Web.Services.Orders;

/// <summary>
/// Order Confirmation Codes: random (never sequential, which would be enumerable - ADR 0007), upper-case, drawn from
/// an alphabet without look-alikes (no 0/O, 1/I) so they are easy to read out over the phone.
/// </summary>
public static class OrderConfirmationCode
{
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public const int Length = 10;

    public static string Generate() => RandomNumberGenerator.GetString(Alphabet, Length);
}
