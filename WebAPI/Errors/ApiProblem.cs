using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Business.Helpers;
using Core.Constants;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace WebAPI.Errors;

/// <summary>What went wrong with one field.</summary>
/// <param name="Code">Stable; clients can branch on it.</param>
/// <param name="Message">For people, in the caller's language.</param>
public record FieldError(string Code, string Message);

/// <summary>The body of every error response (RFC 9457, application/problem+json).</summary>
public class ApiProblem : ProblemDetails
{
    /// <summary>Stable; clients can branch on it. Detail is the same for people, in the caller's language.</summary>
    public string Code { get; set; }

    /// <summary>Find the matching log lines with this.</summary>
    public string CorrelationId { get; set; }

    /// <summary>Only for invalid requests: field name → errors.</summary>
    public Dictionary<string, FieldError[]> Errors { get; set; }

    /// <summary>The only place that writes an error response.</summary>
    public static async Task WriteAsync(HttpContext context, int status, string code,
        IEnumerable<(string Field, string Code, string Message)> errors = null)
    {
        var translate = await context.RequestServices.GetRequiredService<TranslationService>()
            .GetTranslatorAsync(context.RequestAborted);

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ApiProblem
        {
            Status = status,
            Title = ReasonPhrases.GetReasonPhrase(status),
            Detail = translate(code),
            Code = code,
            CorrelationId = context.TraceIdentifier,
            Errors = errors?.GroupBy(e => FieldName(e.Field)).ToDictionary(g => g.Key,
                g => g.Select(e => new FieldError(e.Code, e.Message ?? translate(e.Code))).Distinct().ToArray())
        }, options: null, "application/problem+json", context.RequestAborted);
    }

    /// <summary>For responses without a body, such as 401, 404 and 429 from the framework.</summary>
    public static Task WriteAsync(HttpContext context) =>
        WriteAsync(context, context.Response.StatusCode, ((HttpStatusCode)context.Response.StatusCode).ToString());

    private static string FieldName(string path) =>
        string.Join('.', (path ?? "").Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}

/// <summary>Replaces the framework's 400 for a body or parameter that could not be read.</summary>
public class InvalidModelStateResult(ActionContext action) : IActionResult
{
    private const string InvalidValue = "InvalidValue";

    public Task ExecuteResultAsync(ActionContext context)
    {
        var invalid = action.ModelState.Where(x => x.Value!.Errors.Count > 0).ToList();
        // "$.field" keys come from the JSON reader, whose texts name internal types: report only the field.
        var malformed = invalid.Any(x => x.Key is "" or "$" || x.Key.StartsWith("$."));
        var errors = malformed
            ? invalid.Where(x => x.Key.StartsWith("$."))
                .Select(x => (x.Key[2..], InvalidValue, (string)null))
            : invalid.SelectMany(x => x.Value!.Errors.Select(e => (x.Key, InvalidValue, e.ErrorMessage)));

        return ApiProblem.WriteAsync(context.HttpContext, StatusCodes.Status400BadRequest,
            malformed ? Messages.MalformedRequest : Messages.ValidationFailed, errors);
    }
}
