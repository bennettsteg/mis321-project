using System.Text.RegularExpressions;
using CraftStore.Web.Services.Orders;

namespace CraftStore.Tests;

/// <summary>The simulated card checks and the Order Confirmation Code format.</summary>
public class DemoCardTests
{
    private static readonly DateTimeOffset Oct2026 = new(2026, 10, 15, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("4242424242424242")]
    [InlineData("4242 4242 4242 4242")]
    [InlineData("4242-4242-4242-4242")]
    [InlineData("5555555555554444")]
    [InlineData("378282246310005")]     // 15-digit
    public void ValidNumbers_PassTheLuhnCheck(string number) =>
        Assert.True(DemoCard.IsValidNumber(number));

    [Theory]
    [InlineData("4242424242424241")]    // last digit wrong
    [InlineData("4242424242424224")]    // two digits swapped
    [InlineData("424242424242")]        // too short
    [InlineData("42424242424242424242")] // too long
    [InlineData("4242abcd42424242")]
    [InlineData("")]
    public void InvalidNumbers_AreRejected(string number) =>
        Assert.False(DemoCard.IsValidNumber(number));

    [Theory]
    [InlineData("10/26", false)]   // this month: still good
    [InlineData("11/26", false)]
    [InlineData("01/30", false)]
    [InlineData("09/26", true)]    // last month
    [InlineData("12/25", true)]
    [InlineData(" 10 / 26 ", false)]
    public void Expiry_IsGoodThroughTheEndOfItsMonth(string expiry, bool expired) =>
        Assert.Equal(expired, DemoCard.IsExpired(expiry, Oct2026));

    [Fact]
    public void Last4_IgnoresSpaces() =>
        Assert.Equal("4444", DemoCard.Last4("5555 5555 5555 4444"));

    [Fact]
    public void ConfirmationCodes_HaveThePrefixAndOnlyEasyToReadCharacters()
    {
        var codes = Enumerable.Range(0, 200).Select(_ => OrderConfirmationCode.New()).ToList();

        Assert.All(codes, c => Assert.Matches(new Regex("^CS-[2-9A-HJKMNP-Z]{8}$"), c));
        Assert.Equal(codes.Count, codes.Distinct().Count());
    }
}
