using System.Diagnostics.CodeAnalysis;

namespace GCraft.Core.Profiles;

public sealed class LocalProfileName
{
    private LocalProfileName(string value) => Value = value;

    public string Value { get; }

    public static bool TryCreate(string? value, [NotNullWhen(true)] out LocalProfileName? name)
    {
        name = null;
        if (value is not { Length: >= 3 and <= 16 } ||
            !value.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
            return false;

        name = new LocalProfileName(value);
        return true;
    }
}
