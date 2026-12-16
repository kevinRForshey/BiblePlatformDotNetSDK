using System.Globalization;
using System.Text;

namespace Platform.API.Http;

/// <summary>
/// Shared validation and URL building for list endpoints that take <c>fields[]</c>,
/// <c>page_token</c>, and <c>page_size</c> (including the <c>page_size=*</c> "return all" form).
/// </summary>
internal sealed class ListQuery
{
    /// <summary>The API's limit on <c>fields[]</c> when <c>page_size=*</c> is used.</summary>
    internal const int MaxFieldsWhenReturningAll = 3;

    private const string QueryParamName = "query";

    private readonly StringBuilder _sb;
    private bool _hasQuery;

    public ListQuery(string path) => _sb = new StringBuilder(path);

    /// <summary>
    /// Validates the paging/field-selection members of a query object. Exceptions name the
    /// <c>query</c> parameter, since the values arrive as properties of a query record.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2208:Instantiate argument exceptions correctly",
        Justification = "The values are properties of the caller's query record, so exceptions name that public parameter.")]
    public static void ValidatePaging(string? pageToken, int? pageSize, bool returnAll, IReadOnlyList<string>? fields)
    {
        if (pageToken is not null && string.IsNullOrWhiteSpace(pageToken))
            throw new ArgumentException("Page token cannot be empty or whitespace.", QueryParamName);

        if (pageSize is <= 0)
            throw new ArgumentOutOfRangeException(QueryParamName, pageSize, "Page size must be greater than zero.");

        if (fields is not null && fields.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Fields cannot contain empty or whitespace values.", QueryParamName);

        if (!returnAll)
            return;

        if (pageSize is not null)
            throw new ArgumentException("A page size cannot be combined with ReturnAll.", QueryParamName);

        if (pageToken is not null)
            throw new ArgumentException("A page token cannot be combined with ReturnAll.", QueryParamName);

        if (fields is null || fields.Count is 0 or > MaxFieldsWhenReturningAll)
            throw new ArgumentException(
                $"ReturnAll requires between 1 and {MaxFieldsWhenReturningAll} fields.", QueryParamName);
    }

    /// <summary>Appends <c>key=value</c> (value URL-escaped) when <paramref name="value"/> is non-null.</summary>
    public ListQuery Add(string key, string? value)
    {
        if (value is not null)
            AppendRaw(key, Uri.EscapeDataString(value));
        return this;
    }

    /// <summary>Appends <c>key=value</c> once per value (values URL-escaped).</summary>
    public ListQuery AddEach(string key, IEnumerable<string>? values)
    {
        if (values is not null)
        {
            foreach (var value in values)
                Add(key, value);
        }

        return this;
    }

    /// <summary>Appends <c>fields[]</c>, <c>page_token</c>, and <c>page_size</c> (or <c>page_size=*</c>), in that order.</summary>
    public ListQuery AddPaging(IReadOnlyList<string>? fields, string? pageToken, int? pageSize, bool returnAll)
    {
        AddEach("fields[]", fields);
        Add("page_token", pageToken);

        if (returnAll)
            AppendRaw("page_size", "*");
        else if (pageSize.HasValue)
            AppendRaw("page_size", pageSize.Value.ToString(CultureInfo.InvariantCulture));

        return this;
    }

    public override string ToString() => _sb.ToString();

    private void AppendRaw(string key, string escapedValue)
    {
        _sb.Append(_hasQuery ? '&' : '?').Append(key).Append('=').Append(escapedValue);
        _hasQuery = true;
    }
}
