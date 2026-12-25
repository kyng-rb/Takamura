using Azure.Storage.Blobs;
using Takamura.Application.Features.BillImages;
using Testcontainers.Azurite;

namespace Takamura.Application.Tests;

/// <summary>A throwaway Blob Storage for the whole test run (DEC-026), like <see cref="SqlServerFixture"/>. Never the local development one.</summary>
public sealed class AzuriteFixture : IAsyncLifetime
{
    private readonly AzuriteContainer _container = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:latest").Build();

    public string ConnectionString => _container.GetConnectionString();

    /// <summary>A container of its own, so one test's cleanup never deletes another test's files.</summary>
    public BlobContainerClient NewContainer() => new(ConnectionString, $"test-{Guid.NewGuid():N}");

    public BillImageStore NewStore() => new(NewContainer());

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}
