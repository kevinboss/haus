using System.Globalization;
using Haus.HassClient;

namespace Haus.Commands.Zha;

internal static class ZhaMemberParser
{
    private const int IeeeOctetCount = 8;

    public static (IReadOnlyList<ZhaGroupMemberRef> Members, string? Error) ParseAll(
        IEnumerable<string> rawMembers
    )
    {
        var list = new List<ZhaGroupMemberRef>();
        foreach (var raw in rawMembers)
        {
            foreach (
                var token in raw.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            )
            {
                var (member, error) = ParseOne(token);
                if (error is not null)
                    return ([], error);
                list.Add(member!);
            }
        }
        return (list, null);
    }

    public static (ZhaGroupMemberRef? Member, string? Error) ParseOne(string token)
    {
        var trimmed = token.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return (null, "Member cannot be empty.");

        string ieeePart;
        var endpointId = 1;

        var slashIndex = trimmed.IndexOf('/');
        if (slashIndex >= 0)
        {
            ieeePart = trimmed[..slashIndex];
            if (!TryParseEndpoint(trimmed[(slashIndex + 1)..], out endpointId))
                return (
                    null,
                    $"Invalid endpoint ID in '{token}'. Expected <ieee>/<endpoint_id> with a positive integer endpoint."
                );
        }
        else
        {
            var colonParts = trimmed.Split(':');
            if (colonParts.Length == IeeeOctetCount + 1)
            {
                ieeePart = string.Join(':', colonParts[..IeeeOctetCount]);
                if (!TryParseEndpoint(colonParts[IeeeOctetCount], out endpointId))
                    return (
                        null,
                        $"Invalid endpoint ID in '{token}'. Expected <ieee>:<endpoint_id> with a positive integer endpoint."
                    );
            }
            else
            {
                ieeePart = trimmed;
            }
        }

        var (normalizedIeee, ieeeError) = NormalizeIeee(ieeePart);
        if (ieeeError is not null)
            return (null, ieeeError);

        return (new ZhaGroupMemberRef(normalizedIeee!, endpointId), null);
    }

    public static (string? Ieee, string? Error) NormalizeIeee(string raw)
    {
        var trimmed = raw.Trim();
        var parts = trimmed.Split(':', '-');
        if (parts.Length != IeeeOctetCount || parts.Any(p => !IsHexByte(p)))
            return (
                null,
                $"Invalid IEEE address '{raw}'. Expected 8 hex bytes like 00:0d:6f:00:05:7d:2d:34."
            );

        return (string.Join(':', parts.Select(p => p.ToLowerInvariant())), null);
    }

    private static bool TryParseEndpoint(string raw, out int endpointId) =>
        int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out endpointId)
        && endpointId >= 1;

    private static bool IsHexByte(string s) => s.Length == 2 && s.All(Uri.IsHexDigit);
}
