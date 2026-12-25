using Takamura.API.Common;
using Takamura.Application.Features.BillImages.Clean;

namespace Takamura.API.Features.BillImages;

/// <summary>DEC-026: the cleanup of the files nobody can need any more, once a day.</summary>
public sealed class BillImagesWorker(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<BillImagesWorker> logger)
    : PeriodicWorker("BillImages", TimeSpan.FromDays(1), configuration, logger)
{
    protected override async Task<int> Run(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<CleanBillImagesService>().Handle(cancellationToken);
    }
}
