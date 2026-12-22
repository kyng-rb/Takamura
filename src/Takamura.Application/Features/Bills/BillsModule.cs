using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Bills.Create;
using Takamura.Application.Features.Bills.List;
using Takamura.Application.Features.Bills.ListMerchants;
using Takamura.Application.Features.Bills.Retrieve;

namespace Takamura.Application.Features.Bills;

public static class BillsModule
{
    public static IServiceCollection AddBills(this IServiceCollection services)
    {
        services.AddScoped<CreateBillService>();
        services.AddScoped<RetrieveBillService>();
        services.AddScoped<ListBillsService>();
        services.AddScoped<ListMerchantsService>();
        return services;
    }
}
