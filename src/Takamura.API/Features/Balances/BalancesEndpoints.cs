using Takamura.API.Common;
using Takamura.Application.Features.Balances.CashBalance;
using Takamura.Application.Features.Balances.Monthly;
using Takamura.Application.Features.Balances.Retrieve;
using Takamura.Application.Features.Balances.YearToDate;

namespace Takamura.API.Features.Balances;

/// <summary>UC-031, UC-032, UC-044, UC-039: balances under their budget (DEC-019).</summary>
public static class BalancesEndpoints
{
    public static IEndpointRouteBuilder MapBalances(this IEndpointRouteBuilder api)
    {
        api.MapGroup("budgets/{budgetId:int}/balances").WithTags("Balances")
            .MapGet(string.Empty, async (int budgetId, RetrieveBalancesService service, CancellationToken cancellationToken, int? year = null, int? month = null, bool overspentOnly = false) =>
                (await service.Handle(new RetrieveBalancesInput(budgetId, year, month, overspentOnly), cancellationToken)).ToHttp())
            .WithName("RetrieveBalances")
            .WithSummary("Get every envelope's carried in, assigned, spent and available by month")
            .Produces<BalanceReport>()
            .ProducesBudgetProblems();
        api.MapGroup("budgets/{budgetId:int}/year-to-date").WithTags("Balances")
            .MapGet(string.Empty, async (int budgetId, RetrieveYearToDateService service, CancellationToken cancellationToken, int? year = null, int? throughMonth = null) =>
                (await service.Handle(new RetrieveYearToDateInput(budgetId, year, throughMonth), cancellationToken)).ToHttp())
            .WithName("RetrieveYearToDate")
            .WithSummary("Get what each envelope got and spent from January through a month")
            .Produces<YearToDateReport>()
            .ProducesBudgetProblems();
        api.MapGroup("budgets/{budgetId:int}/cash-balance").WithTags("Balances")
            .MapGet(string.Empty, async (int budgetId, RetrieveCashBalanceService service, CancellationToken cancellationToken, int? year = null, int? month = null) =>
                (await service.Handle(new RetrieveCashBalanceInput(budgetId, year, month), cancellationToken)).ToHttp())
            .WithName("RetrieveCashBalance")
            .WithSummary("Get the money that should be in the account and where it sits in the plan")
            .Produces<CashBalance>()
            .ProducesBudgetProblems();
        api.MapGroup("budgets/{budgetId:int}/monthly-spending").WithTags("Balances")
            .MapGet(
                string.Empty,
                async (int budgetId, RetrieveMonthlySpendingService service, CancellationToken cancellationToken, int? fromYear = null, int? fromMonth = null, int? toYear = null, int? toMonth = null, string? groupBy = null) =>
                    (await service.Handle(new RetrieveMonthlySpendingInput(budgetId, fromYear, fromMonth, toYear, toMonth, groupBy), cancellationToken)).ToHttp())
            .WithName("RetrieveMonthlySpending")
            .WithSummary("Compare assigned and spent per category, subcategory or type over up to 24 months")
            .Produces<MonthlySpending>()
            .ProducesBudgetProblems();
        return api;
    }
}
