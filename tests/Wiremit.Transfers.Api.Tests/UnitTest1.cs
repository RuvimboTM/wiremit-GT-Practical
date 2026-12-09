using Wiremit.Transfers.Api.Services;
using Xunit;

namespace Wiremit.Transfers.Api.Tests;

public class UnitTest1
{
    [Theory]
    [InlineData(10.00, 2.00)]
    [InlineData(50.00, 2.00)]
    [InlineData(66.67, 2.00)]
    [InlineData(100.00, 3.00)]
    [InlineData(1000.00, 30.00)]
    public void CalculateFee_ReturnsExpectedFee_ForValidAmounts(double amount, double expectedFee)
    {
        decimal result = FeeCalculation.CalculateFee((decimal)amount);

        Assert.Equal((decimal)expectedFee, result);
    }

    [Theory]
    [InlineData(9.99)]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(1000.01)]
    public void CalculateFee_ThrowsForOutOfRangeAmount(double amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FeeCalculation.CalculateFee((decimal)amount));
    }
}