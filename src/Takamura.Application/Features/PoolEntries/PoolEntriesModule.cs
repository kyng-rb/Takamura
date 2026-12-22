using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.PoolEntries.Change;
using Takamura.Application.Features.PoolEntries.Create;
using Takamura.Application.Features.PoolEntries.Delete;
using Takamura.Application.Features.PoolEntries.List;
using Takamura.Application.Features.PoolEntries.Retrieve;

namespace Takamura.Application.Features.PoolEntries;

public static class PoolEntriesModule
{
    public static IServiceCollection AddPoolEntries(this IServiceCollection services)
    {
        services.AddScoped<CreatePoolEntryService>();
        services.AddScoped<ListPoolEntriesService>();
        services.AddScoped<RetrievePoolEntryService>();
        services.AddScoped<ChangePoolEntryService>();
        services.AddScoped<DeletePoolEntryService>();
        return services;
    }
}
