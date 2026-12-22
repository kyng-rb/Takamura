using FluentResults;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.SinkingFunds;
using Takamura.Application.Features.SinkingFunds.RetrieveTarget;
using Takamura.Application.Features.SinkingFunds.SetTarget;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.SinkingFunds;

/// <summary>Casa (Luz) and Ahorro (Seguro del carro, Navidad, Viejo: sinking funds; Viejo archived) in a budget of its own.</summary>
internal sealed record FundScenario(int Me, int Budget, int Luz, int Seguro, int Navidad, int Viejo)
{
    public static async Task<FundScenario> Arrange(SqlServerFixture sql)
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, casa) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular));
        var (_, ahorro) = await TestCategories.Create(
            sql, me, budget, "Ahorro", 2, ("Seguro del carro", SubCategoryType.SinkingFund), ("Navidad", SubCategoryType.SinkingFund), ("Viejo", SubCategoryType.SinkingFund));
        await TestCategories.ArchiveSubCategory(sql, ahorro[2]);
        return new FundScenario(me, budget, casa[0], ahorro[0], ahorro[1], ahorro[2]);
    }

    public static Task<Result<FundTarget>> RetrieveTarget(SqlServerFixture sql, int userId, int subCategoryId) =>
        Run(sql, userId, (db, _, balances) => new RetrieveTargetService(db, balances, Today).Handle(new RetrieveTargetInput(subCategoryId), CancellationToken.None));

    /// <summary>A target set by the owner through UC-034, as the API would.</summary>
    public async Task<FundTarget> Target(SqlServerFixture sql, SetTargetInput input) =>
        (await Run(sql, Me, (db, access, balances) => new SetTargetService(db, access, balances, Today).Handle(input, CancellationToken.None))).Value;
}
