using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;

namespace Business.Helpers;

/// <summary>Turns message codes into text in the caller's language, from the Translates table.</summary>
public partial class TranslationService(
    AppDbContext db,
    HybridCache cache,
    ILanguageHelper languageHelper,
    ILogger<TranslationService> logger)
{
    /// <summary>Falls back to the code as words ("AccountNotFound" → "Account not found"). Never throws.</summary>
    public async Task<Func<string, string>> GetTranslatorAsync(CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, string> texts;
        try
        {
            var language = languageHelper.GetAcceptLanguageWithDefaultRules();
            texts = await cache.GetOrCreateAsync(Key(language), async token => await db.Translates
                    .Where(x => x.Language == language)
                    .ToDictionaryAsync(x => x.Code, x => x.Value, token),
                cancellationToken: cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // This runs while an error response is written; the database may be the very thing that failed.
            logger.LogWarning(e, "Translations could not be loaded.");
            texts = new Dictionary<string, string>();
        }

        return code => texts.TryGetValue(code, out var text) ? text : Humanize(code);
    }

    /// <summary>Call after changing a translation in <paramref name="languages"/>.</summary>
    public async Task InvalidateAsync(CancellationToken cancellationToken, params string[] languages) =>
        await cache.RemoveAsync(languages.Select(Key), cancellationToken);

    private static string Key(string language) => $"translates:{language}";

    private static string Humanize(string code) =>
        CodePattern().IsMatch(code) ? code[0] + WordStart().Replace(code[1..], m => " " + m.Value.ToLowerInvariant()) : code;

    [GeneratedRegex("^[A-Z][A-Za-z0-9]+$")]
    private static partial Regex CodePattern();

    [GeneratedRegex("[A-Z]")]
    private static partial Regex WordStart();
}
