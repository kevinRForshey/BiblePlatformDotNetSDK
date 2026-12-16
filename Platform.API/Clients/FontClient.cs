using Microsoft.Extensions.Logging;

using Platform.API.Exceptions;
using Platform.API.Http;
using Platform.API.Models;

namespace Platform.API.Clients;

/// <summary>
/// Default implementation of <see cref="IFontClient"/>.
/// </summary>
internal sealed partial class FontClient(HttpClient httpClient, ILogger<FontClient> logger) : IFontClient
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<Font>> GetFontsAsync(CancellationToken cancellationToken = default)
    {
        LogFetchingFontFamilies(logger);

        var result = await ApiRequestHelper.GetJsonAsync<FontsResponse>(httpClient, "/v1/fonts", logger, cancellationToken)
            .ConfigureAwait(false);

        var fonts = result?.Data ?? [];
        LogFetchedFontFamilyCount(logger, fonts.Count);
        return fonts;
    }

    /// <inheritdoc />
    public async Task<Font> GetFontAsync(int fontId, CancellationToken cancellationToken = default)
    {
        if (fontId <= 0)
            throw new ArgumentOutOfRangeException(nameof(fontId), fontId, "Font id must be greater than zero.");

        LogFetchingFont(logger, fontId);

        var result = await ApiRequestHelper.GetJsonAsync<Font>(httpClient, $"/v1/fonts/{fontId}", logger, cancellationToken)
            .ConfigureAwait(false);

        var font = result ?? throw new BibleEmptyResponseException(
            $"Font {fontId} was not found or returned an empty response.");

        LogFetchedFont(logger, fontId, font.Family);
        return font;
    }

    /// <inheritdoc />
    public async Task<string> GetStylesheetAsync(int fontId, CancellationToken cancellationToken = default)
    {
        if (fontId <= 0)
            throw new ArgumentOutOfRangeException(nameof(fontId), fontId, "Font id must be greater than zero.");

        var url = $"/v1/fonts/{fontId}/stylesheet";
        LogFetchingStylesheetFont(logger, fontId);

        using var response = await httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
        await ApiRequestHelper.EnsureSuccessAsync(response, url, logger, cancellationToken).ConfigureAwait(false);

        var css = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        LogFetchedStylesheetFontChars(logger, fontId, css.Length);
        return css;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching font families.")]
    private static partial void LogFetchingFontFamilies(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched {Count} font famil(y/ies) from API.")]
    private static partial void LogFetchedFontFamilyCount(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching font {FontId}.")]
    private static partial void LogFetchingFont(ILogger logger, int fontId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched font {FontId} ({Family}).")]
    private static partial void LogFetchedFont(ILogger logger, int fontId, string family);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetching stylesheet for font {FontId}.")]
    private static partial void LogFetchingStylesheetFont(ILogger logger, int fontId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Fetched stylesheet for font {FontId} ({Length} chars).")]
    private static partial void LogFetchedStylesheetFontChars(ILogger logger, int fontId, int length);
}
