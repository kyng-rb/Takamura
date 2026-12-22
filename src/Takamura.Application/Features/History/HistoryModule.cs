using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.History.Retrieve;

namespace Takamura.Application.Features.History;

public static class HistoryModule
{
    public static IServiceCollection AddHistory(this IServiceCollection services) => services.AddScoped<RetrieveHistoryService>();
}
