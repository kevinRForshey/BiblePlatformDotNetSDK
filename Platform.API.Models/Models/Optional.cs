namespace Platform.API.Models;

/// <summary>
/// A value that is either <em>unset</em> or explicitly set — possibly to <see langword="null"/>.
/// Used by partial-update (PATCH) requests, where leaving a field out ("keep its current value")
/// and setting it to <see langword="null"/> ("clear it") mean different things.
/// </summary>
/// <typeparam name="T">The value's type.</typeparam>
/// <remarks>
/// Assign a value directly — <c>Title = "New title"</c> or <c>Title = null</c> — thanks to the
/// implicit conversion; leave the property alone (its <see langword="default"/>) to keep it unset.
/// </remarks>
public readonly record struct Optional<T>
{
    private readonly T _value;

    /// <summary>Initializes a set <see cref="Optional{T}"/> holding <paramref name="value"/>.</summary>
    /// <param name="value">The value, which may be <see langword="null"/>.</param>
    public Optional(T value)
    {
        _value = value;
        HasValue = true;
    }

    /// <summary>Gets an unset <see cref="Optional{T}"/> (the same as <see langword="default"/>).</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1000:Do not declare static members on generic types",
        Justification = "Factory-style member of a generic value type, like Nullable<T>; changing it would break the public API.")]
    public static Optional<T> Unset => default;

    /// <summary>Gets a value indicating whether a value (possibly <see langword="null"/>) was set.</summary>
    public bool HasValue { get; }

    /// <summary>Gets the value that was set.</summary>
    /// <exception cref="InvalidOperationException">Thrown when no value was set.</exception>
    public T Value => HasValue ? _value : throw new InvalidOperationException("No value was set.");

    /// <summary>Wraps <paramref name="value"/> as a set <see cref="Optional{T}"/>.</summary>
    /// <param name="value">The value, which may be <see langword="null"/>.</param>
    public static implicit operator Optional<T>(T value) => new(value);

    /// <inheritdoc />
    public override string ToString() => HasValue ? $"{_value}" : "(unset)";
}
