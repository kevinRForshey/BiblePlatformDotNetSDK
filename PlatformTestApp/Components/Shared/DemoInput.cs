namespace PlatformTestApp.Components.Shared;

/// <summary>Parsing helpers for the demo pages' free-text filter inputs.</summary>
internal static class DemoInput
{
    /// <summary>Splits a comma-separated input into trimmed, non-empty values, or <see langword="null"/> if there are none.</summary>
    public static IReadOnlyList<string>? CommaList(string? input)
    {
        var values = (input ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return values.Length == 0 ? null : values;
    }

    /// <summary>Parses a comma-separated list of integers, or <see langword="null"/> if there are none.</summary>
    /// <exception cref="ArgumentException">A value isn't an integer.</exception>
    public static IReadOnlyList<int>? IntList(string? input)
        => CommaList(input)?.Select(v => int.TryParse(v, out var n)
            ? n
            : throw new ArgumentException($"'{v}' is not a number.")).ToList();

    /// <summary>Returns <see langword="null"/> for blank input, otherwise the trimmed value.</summary>
    public static string? OrNull(string? input) => string.IsNullOrWhiteSpace(input) ? null : input.Trim();
}
