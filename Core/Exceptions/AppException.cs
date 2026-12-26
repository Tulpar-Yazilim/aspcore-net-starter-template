using System;
using Core.Constants;

namespace Core.Exceptions;

/// <summary>
/// An expected failure. The subclass fixes the HTTP status; the caller passes a stable code from
/// <see cref="Messages"/>, so a new business rule needs a new code and not a new class.
/// </summary>
public abstract class AppException(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

public class BadRequestException(string code) : AppException(400, code);

/// <summary>The caller is not signed in, or their credentials are wrong.</summary>
public class UnauthorizedException(string code) : AppException(401, code);

/// <summary>The caller is signed in but may not do this.</summary>
public class ForbiddenException(string code = "Forbidden") : AppException(403, code);

public class NotFoundException(string code) : AppException(404, code);

/// <summary>The request is valid but conflicts with the current state, e.g. a duplicate.</summary>
public class ConflictException(string code) : AppException(409, code);

/// <summary>An external service did not do its part.</summary>
public class ServiceUnavailableException(string code = "ServiceUnavailable") : AppException(503, code);
