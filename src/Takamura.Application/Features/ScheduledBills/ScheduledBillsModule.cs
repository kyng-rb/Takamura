using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.ScheduledBills.Change;
using Takamura.Application.Features.ScheduledBills.Create;
using Takamura.Application.Features.ScheduledBills.Delete;
using Takamura.Application.Features.ScheduledBills.List;
using Takamura.Application.Features.ScheduledBills.Retrieve;
using Takamura.Application.Features.ScheduledBills.Run;

namespace Takamura.Application.Features.ScheduledBills;

public static class ScheduledBillsModule
{
    /// <summary>UC-030: defining schedules, and the run the API's background service calls.</summary>
    public static IServiceCollection AddScheduledBills(this IServiceCollection services)
    {
        services.AddScoped<CreateScheduledBillService>();
        services.AddScoped<ListScheduledBillsService>();
        services.AddScoped<RetrieveScheduledBillService>();
        services.AddScoped<ChangeScheduledBillService>();
        services.AddScoped<DeleteScheduledBillService>();
        services.AddScoped<ScheduledBillRun>();
        services.AddSingleton<ScheduledBillRunner>();
        return services;
    }
}
