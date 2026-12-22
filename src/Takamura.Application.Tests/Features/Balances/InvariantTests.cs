using Takamura.Application.Common;
using Takamura.Application.Features.Balances;

namespace Takamura.Application.Tests.Features.Balances;

// NFR-TEST-04 on random data with fixed seeds (Stryker needs the same data on every run).
public sealed class InvariantTests
{
    private static readonly YearMonth First = new(2027, 1);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void Conservation_holds_and_the_checked_pool_is_never_negative(int seed)
    {
        var random = new Random(seed);
        var pool = PoolLedger.Empty;
        var envelopes = EnvelopeLedger.Empty;
        var (inOut, spent, leftToAssign) = (0m, 0m, 0m);
        var month = First;
        for (var i = 0; i < 12; i++, month = month.Next())
        {
            var entry = Cents(random, -300, 2000);
            if (entry != 0 && pool.WithEntry(month, entry).EnsureNeverNegative().IsSuccess)
            {
                pool = pool.WithEntry(month, entry);
                inOut += entry;
            }

            // A month takes what it can (C14) and assigns part of it: never more (Rule 1).
            var monthBudget = Math.Min(Cents(random, 0, 1500), pool.CanRaiseBy(month));
            pool = pool.WithMonthBudget(month, monthBudget);
            var allocated = 0m;
            for (var envelope = 1; envelope <= 3; envelope++)
            {
                var amount = Math.Min(Cents(random, 0, 600), monthBudget - allocated);
                var bill = Cents(random, 0, 500);
                envelopes = envelopes.WithAssigned(envelope, month, amount).WithSpent(envelope, month, bill);
                allocated += amount;
                spent += bill;
            }

            leftToAssign += monthBudget - allocated;
            var inEnvelopes = envelopes.SubCategories.Sum(s => envelopes.Month(s, month).Available);

            Assert.True(pool.EnsureNeverNegative().IsSuccess);
            Assert.InRange(monthBudget - allocated, 0, monthBudget);
            Assert.Equal(inOut - spent, pool.Statement(month).Balance + leftToAssign + inEnvelopes);
        }
    }

    private static decimal Cents(Random random, int min, int max) => random.Next(min * 100, max * 100) / 100m;
}
