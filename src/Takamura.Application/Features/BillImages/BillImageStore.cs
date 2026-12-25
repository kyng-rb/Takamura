using Azure.Storage.Blobs;

namespace Takamura.Application.Features.BillImages;

/// <summary>The files of the bill images, in a private container (DEC-026): Azurite locally, Azure Blob Storage once deployed.</summary>
public sealed class BillImageStore(BlobContainerClient container)
{
    public async Task Save(string key, byte[] content, CancellationToken cancellationToken)
    {
        await container.CreateIfNotExistsAsync(cancellationToken: cancellationToken);
        await container.GetBlobClient(key).UploadAsync(new BinaryData(content), cancellationToken);
    }

    public async Task<byte[]> Read(string key, CancellationToken cancellationToken) =>
        (await container.GetBlobClient(key).DownloadContentAsync(cancellationToken)).Value.Content.ToArray();

    /// <summary>The keys of every file stored before <paramref name="moment"/>.</summary>
    public async Task<List<string>> StoredBefore(DateTimeOffset moment, CancellationToken cancellationToken)
    {
        var keys = new List<string>();
        if (!await container.ExistsAsync(cancellationToken))
        {
            return keys;
        }

        await foreach (var blob in container.GetBlobsAsync(cancellationToken: cancellationToken))
        {
            if (blob.Properties.CreatedOn < moment)
            {
                keys.Add(blob.Name);
            }
        }

        return keys;
    }

    /// <summary>Deleting a file that is already gone is fine: the cleanup can run twice.</summary>
    public Task Delete(string key, CancellationToken cancellationToken) =>
        container.DeleteBlobIfExistsAsync(key, cancellationToken: cancellationToken);
}
