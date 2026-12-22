using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Allocations.Assign;
using Takamura.Application.Features.Allocations.Copy;
using Takamura.Application.Features.Allocations.Delete;
using Takamura.Application.Features.Allocations.List;
using Takamura.Application.Features.Allocations.Retrieve;

namespace Takamura.Application.Features.Allocations;

public static class AllocationsModule
{
    public static IServiceCollection AddAllocations(this IServiceCollection services)
    {
        services.AddScoped<SetAllocationsService>();
        services.AddScoped<CopyAllocationsService>();
        services.AddScoped<ListAllocationsService>();
        services.AddScoped<RetrieveAllocationService>();
        services.AddScoped<DeleteAllocationService>();
        return services;
    }
}
