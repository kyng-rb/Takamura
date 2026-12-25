using FluentResults;

namespace Takamura.Application.Common;

// Typed errors (C8, DEC-010). Any other error is a validation error.

/// <summary>A resource in the route doesn't exist, or the caller can't see it (404).</summary>
public sealed class NotFoundError(string message) : Error(message);

/// <summary>The caller is a member but their role doesn't allow the action (403).</summary>
public sealed class ForbiddenError(string message) : Error(message);

/// <summary>What was sent is bigger than allowed (413, NFR-SEC-09).</summary>
public sealed class TooLargeError(string message) : Error(message);

/// <summary>The row changed since the caller read it (412, C10).</summary>
public sealed class PreconditionFailedError(string message) : Error(message);

/// <summary>A write on an existing row came without If-Match (428, C10).</summary>
public sealed class PreconditionRequiredError(string message) : Error(message);
