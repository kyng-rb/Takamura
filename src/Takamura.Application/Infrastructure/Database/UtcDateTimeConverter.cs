using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Takamura.Application.Infrastructure.Database;

/// <summary>Timestamps are stored in UTC and come back marked as UTC (NFR-DATA-09).</summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value,
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
