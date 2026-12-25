using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.BillImages.Clean;
using Takamura.Application.Features.BillImages.Create;
using Takamura.Application.Features.BillImages.Delete;
using Takamura.Application.Features.BillImages.Retrieve;

namespace Takamura.Application.Features.BillImages;

public static class BillImagesModule
{
    public const string ConnectionStringName = "TakamuraImages";

    private const string Container = "bill-images";

    /// <summary>The images and where their files live. Fails at startup when the connection string is missing, like the database's.</summary>
    public static IServiceCollection AddBillImages(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException($"ConnectionStrings:{ConnectionStringName} is required");
        }

        services.AddSingleton(new BillImageStore(new BlobContainerClient(connectionString, Container)));
        services.AddScoped<CreateBillImageService>();
        services.AddScoped<RetrieveBillImageService>();
        services.AddScoped<DeleteBillImageService>();
        services.AddScoped<CleanBillImagesService>();
        return services;
    }
}
