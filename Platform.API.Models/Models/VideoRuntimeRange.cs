namespace Platform.API.Models;

/// <summary>
/// A runtime filter for video listings, in whole seconds. Serializes to the API's
/// <c>runtime_ranges[]</c> wire format: <c>MIN-MAX</c> (max exclusive) or <c>MIN-</c> (open-ended).
/// </summary>
/// <remarks>
/// Modeled as a type rather than a raw string so malformed ranges — which the API rejects with
/// 400 — can't be constructed in the first place.
/// </remarks>
public readonly record struct VideoRuntimeRange
{
    /// <summary>
    /// Initializes a new <see cref="VideoRuntimeRange"/>.
    /// </summary>
    /// <param name="minSeconds">The inclusive lower bound, in whole seconds. Must be zero or greater.</param>
    /// <param name="maxSeconds">
    /// The exclusive upper bound, in whole seconds, or <see langword="null"/> for no upper bound.
    /// Must be greater than <paramref name="minSeconds"/> when supplied.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">A bound is out of range.</exception>
    public VideoRuntimeRange(int minSeconds, int? maxSeconds = null)
    {
        if (minSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(minSeconds), minSeconds, "Minimum runtime cannot be negative.");

        if (maxSeconds <= minSeconds)
            throw new ArgumentOutOfRangeException(nameof(maxSeconds), maxSeconds, "Maximum runtime must be greater than the minimum.");

        MinSeconds = minSeconds;
        MaxSeconds = maxSeconds;
    }

    /// <summary>Gets the inclusive lower bound, in whole seconds.</summary>
    public int MinSeconds { get; }

    /// <summary>Gets the exclusive upper bound, in whole seconds, or <see langword="null"/> if open-ended.</summary>
    public int? MaxSeconds { get; }

    /// <summary>Returns the range in the API's wire format (<c>MIN-MAX</c> or <c>MIN-</c>).</summary>
    /// <returns>The wire-format string.</returns>
    public override string ToString()
        => MaxSeconds is { } max ? $"{MinSeconds}-{max}" : $"{MinSeconds}-";
}
