using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Core.Constants;
using Core.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace WebAPI.Errors;

/// <summary>Turns every exception into an <see cref="ApiProblem"/>. Handlers just throw.</summary>
internal sealed partial class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception,
        CancellationToken cancellationToken)
    {
        if (context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest; // nobody is listening
            return true;
        }

        var (status, code) = Map(exception);
        if (status >= 500)
            logger.LogError(exception, "{Method} {Path} failed: {Code}", context.Request.Method,
                context.Request.Path, code);
        else
            logger.LogInformation("{Method} {Path} rejected: {Status} {Code}", context.Request.Method,
                context.Request.Path, status, code);

        await ApiProblem.WriteAsync(context, status, code, FieldErrors(exception));
        return true;
    }

    private static (int Status, string Code) Map(Exception exception) => exception switch
    {
        AppException e => (e.Status, e.Code),
        ValidationException => (400, Messages.ValidationFailed),
        BadHttpRequestException { StatusCode: 413 } => (413, "PayloadTooLarge"),
        BadHttpRequestException e => (e.StatusCode, Messages.MalformedRequest),
        DbUpdateConcurrencyException => (409, Messages.ConcurrencyConflict),
        DbUpdateException { InnerException: PostgresException e } when Constraint(e) is { } mapped => mapped,
        _ when Causes(exception).OfType<DbException>().Any(e => e.IsTransient) => (503, "ServiceUnavailable"),
        // The message may contain internals, so it only goes to the log.
        _ => (500, "InternalServerError")
    };

    private static (int, string)? Constraint(PostgresException e) => e.SqlState switch
    {
        PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ExclusionViolation => (409, Messages.AlreadyExist),
        PostgresErrorCodes.StringDataRightTruncation or PostgresErrorCodes.NumericValueOutOfRange =>
            (400, Messages.ValueTooLarge),
        _ => null
    };

    private static IEnumerable<Exception> Causes(Exception exception)
    {
        for (var e = exception; e != null; e = e.InnerException) yield return e;
    }

    /// <summary>
    /// Validators put a code in WithMessage(...). For rules without one, FluentValidation's own rule name and
    /// text are used.
    /// </summary>
    private static IEnumerable<(string, string, string)> FieldErrors(Exception exception) =>
        (exception as ValidationException)?.Errors.Select(e => MessageCode().IsMatch(e.ErrorMessage)
            ? (e.PropertyName, e.ErrorMessage, (string)null)
            : (e.PropertyName, e.ErrorCode.Replace("Validator", ""), e.ErrorMessage));

    [GeneratedRegex("^[A-Z][A-Za-z0-9]+$")]
    private static partial Regex MessageCode();
}
