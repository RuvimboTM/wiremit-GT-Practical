namespace Wiremit.Transfers.Api.Services;

public static class FeeCalculation
{
    private const decimal FeeRate = 0.03m;
    private const decimal MinimumFee = 2.00m;
    private const decimal MinAmount = 10.00m;
    private const decimal MaxAmount = 1000.00m;

    public static decimal CalculateFee(decimal amount)
    {
        if (amount < MinAmount || amount > MaxAmount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amount),
                $"Amount must be between {MinAmount:0.00} and {MaxAmount:0.00}."
            );
        }

        decimal calculatedFee = amount * FeeRate;
        if (calculatedFee < MinimumFee)
        {
            calculatedFee = MinimumFee;
        }

        return Math.Round(calculatedFee, 2, MidpointRounding.AwayFromZero);
    }
}