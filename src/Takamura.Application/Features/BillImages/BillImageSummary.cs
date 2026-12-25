using Takamura.Application.Common;

namespace Takamura.Application.Features.BillImages;

/// <summary>What a client needs to show an image and to remove it (C10); the picture itself has its own address.</summary>
public sealed record BillImageSummary(int Id, int Position, string ContentType, int Size, string RowVersion) : IVersioned;
