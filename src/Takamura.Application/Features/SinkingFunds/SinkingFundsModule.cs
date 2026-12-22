using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.SinkingFunds.CloseCycle;
using Takamura.Application.Features.SinkingFunds.DeleteTarget;
using Takamura.Application.Features.SinkingFunds.RetrieveProgress;
using Takamura.Application.Features.SinkingFunds.RetrieveTarget;
using Takamura.Application.Features.SinkingFunds.SetTarget;

namespace Takamura.Application.Features.SinkingFunds;

public static class SinkingFundsModule
{
    public static IServiceCollection AddSinkingFunds(this IServiceCollection services)
    {
        services.AddScoped<SetTargetService>();
        services.AddScoped<RetrieveTargetService>();
        services.AddScoped<DeleteTargetService>();
        services.AddScoped<CloseCycleService>();
        services.AddScoped<RetrieveProgressService>();
        return services;
    }
}
