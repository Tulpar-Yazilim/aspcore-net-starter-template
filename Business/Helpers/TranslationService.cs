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
            texts = await LoadAsync(languageHelper.GetAcceptLanguageWithDefaultRules(), cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // This runs while an error response is written; the database may be the very thing that failed.
            logger.LogWarning(e, "Translations could not be loaded.");
            texts = new Dictionary<string, string>();
        }

        return code => texts.TryGetValue(code, out var text) ? text : Humanize(code);
    }

    /// <summary>One text in a given language, e.g. for a mail; the fallback when the table has none.</summary>
    public async Task<string> GetTextAsync(string code, string language, string fallback,
        CancellationToken cancellationToken) =>
        (await LoadAsync(language, cancellationToken)).GetValueOrDefault(code, fallback);

    private async Task<Dictionary<string, string>> LoadAsync(string language, CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(Key(language), async token => await db.Translates
                .Where(x => x.Language == language)
                .ToDictionaryAsync(x => x.Code, x => x.Value, token),
            cancellationToken: cancellationToken);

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
