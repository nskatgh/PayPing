namespace UpiMonitor.Parsers;

public static class EmailAddress
{
    public static string? Domain(string? from)
    {
        if (string.IsNullOrWhiteSpace(from))
        {
            return null;
        }

        var start = from.LastIndexOf('@');
        if (start < 0 || start == from.Length - 1)
        {
            return null;
        }

        var domain = from[(start + 1)..].Trim().TrimEnd('>');
        return string.IsNullOrWhiteSpace(domain) ? null : domain.ToLowerInvariant();
    }

    public static bool DomainMatches(string? from, IEnumerable<string> allowedDomains)
    {
        var domain = Domain(from);
        if (domain is null)
        {
            return false;
        }

        foreach (var allowed in allowedDomains)
        {
            if (domain.Equals(allowed, StringComparison.OrdinalIgnoreCase)
                || domain.EndsWith("." + allowed, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
