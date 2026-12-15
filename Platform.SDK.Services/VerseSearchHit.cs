using BiblePlatform.UsfmReferences;
using Platform.API.Models;

namespace Platform.SDK.Services
{
    /// <summary>One verse matched by <see cref="ISearchService.SearchVersesAsync"/>, with its text resolved.</summary>
    /// <param name="PassageId">The matched reference exactly as the API returned it (USFM, e.g. <c>JHN.3.16</c>).</param>
    /// <param name="Reference">
    /// <paramref name="PassageId"/> parsed into a typed <see cref="BiblePlatform.UsfmReferences.Reference"/>, or
    /// <see langword="null"/> if it isn't a reference the parser understands (its text is then not fetched).
    /// </param>
    /// <param name="Passage">
    /// The verse's passage (human-readable reference and plain-text content), or <see langword="null"/> if the
    /// reference couldn't be parsed or the API wouldn't return it (e.g. not available in this version).
    /// </param>
    public sealed record VerseSearchHit(string PassageId, Reference? Reference, Passage? Passage);
}
