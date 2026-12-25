using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.BillImages;
using Takamura.Application.Features.BillImages.Create;
using Takamura.Application.Features.BillImages.Delete;
using Takamura.Application.Features.BillImages.Retrieve;

namespace Takamura.API.Features.BillImages;

/// <summary>UC-045: images are added under their bill, and shown and removed by their own id (DEC-019).</summary>
public static class BillImagesEndpoints
{
    // Room for the form around the file, so an image just over the limit still gets the service's message.
    private const long MaxRequestSize = CreateBillImageService.MaxSize + (1024 * 1024);

    public static IEndpointRouteBuilder MapBillImages(this IEndpointRouteBuilder api)
    {
        // No antiforgery token: the caller proves who they are with a bearer token, which a browser never sends on its own.
        api.MapGroup("bills/{billId:int}/images").WithTags("BillImages")
            .MapPost(string.Empty, async (int billId, IFormFile? file, CreateBillImageService service, CancellationToken cancellationToken) =>
                (await service.Handle(new CreateBillImageInput(billId, await Bytes(file, cancellationToken)), cancellationToken))
                    .ToCreated(image => $"/api/bill-images/{image.Id}"))
            .WithName("CreateBillImage")
            .WithSummary("Add an image of the receipt to a bill")
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestSize))
            .Produces<BillImageSummary>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesBudgetProblems();

        var images = api.MapGroup("bill-images").WithTags("BillImages");
        images.MapGet("{imageId:int}", async (int imageId, HttpResponse response, RetrieveBillImageService service, CancellationToken cancellationToken) =>
            {
                var image = await service.Handle(new RetrieveBillImageInput(imageId), cancellationToken);
                response.Headers.XContentTypeOptions = "nosniff";
                response.Headers.CacheControl = "private";
                return image.IsSuccess ? Results.Bytes(image.Value.Content, image.Value.ContentType) : image.ToHttp();
            })
            .WithName("RetrieveBillImage")
            .WithSummary("Get an image of a bill")
            .Produces<byte[]>(StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp")
            .ProducesProblem(StatusCodes.Status404NotFound);
        images.MapDelete("{imageId:int}", async (int imageId, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, DeleteBillImageService service, CancellationToken cancellationToken) =>
                (await service.Handle(new DeleteBillImageInput(imageId, ifMatch), cancellationToken)).ToHttp())
            .WithName("DeleteBillImage")
            .WithSummary("Remove an image from its bill")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();
        return api;
    }

    private static async Task<byte[]?> Bytes(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return null;
        }

        using var content = new MemoryStream();
        await file.CopyToAsync(content, cancellationToken);
        return content.ToArray();
    }
}
