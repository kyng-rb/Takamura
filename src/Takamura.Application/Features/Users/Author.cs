namespace Takamura.Application.Features.Users;

/// <summary>Who recorded a row (C7), as lists show it.</summary>
public sealed record Author(int UserId, string DisplayName);
