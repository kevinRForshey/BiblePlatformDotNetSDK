using System.Collections.Generic;

namespace Platform.API.Logging;

/// <summary>
/// A log argument that joins a list only when the message is actually written. Source-generated
/// <c>LoggerMessage</c> methods format collections as JSON arrays, so this keeps the readable
/// "a, b" form without paying for <see cref="string.Join(string, IEnumerable{string})"/> when the
/// log level is disabled.
/// </summary>
internal readonly struct JoinedLogValue(IEnumerable<string> values, string separator = ", ")
{
    public override string ToString() => string.Join(separator, values);
}
