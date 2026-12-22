using Takamura.API.Features.PoolEntries.Change;
using Takamura.API.Features.PoolEntries.Create;
using Takamura.API.Features.PoolEntries.Delete;
using Takamura.API.Features.PoolEntries.List;
using Takamura.API.Features.PoolEntries.Retrieve;

namespace Takamura.API.Features.PoolEntries;

public static class PoolEntriesEndpoints
{
    /// <summary>The list under its budget, an entry by its own id (DEC-019).</summary>
    public static IEndpointRouteBuilder MapPoolEntries(this IEndpointRouteBuilder api)
    {
        var budgetPoolEntries = api.MapGroup("budgets/{budgetId:int}/pool-entries").WithTags("Pool entries");
        CreatePoolEntryEndpoint.Map(budgetPoolEntries);
        ListPoolEntriesEndpoint.Map(budgetPoolEntries);

        var poolEntries = api.MapGroup("pool-entries").WithTags("Pool entries");
        RetrievePoolEntryEndpoint.Map(poolEntries);
        ChangePoolEntryEndpoint.Map(poolEntries);
        DeletePoolEntryEndpoint.Map(poolEntries);
        return api;
    }
}
