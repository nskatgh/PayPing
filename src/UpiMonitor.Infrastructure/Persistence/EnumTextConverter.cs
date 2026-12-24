using System.Text;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace UpiMonitor.Infrastructure.Persistence;

internal static class EnumTextConverter
{
    public static ValueConverter<TEnum, string> Create<TEnum>()
        where TEnum : struct, Enum
    {
        return new ValueConverter<TEnum, string>(
            value => ToStore(value),
            value => FromStore<TEnum>(value));
    }

    internal static string ToStore<TEnum>(TEnum value)
        where TEnum : struct, Enum
    {
        var name = value.ToString();
        var builder = new StringBuilder(name.Length + 4);

        for (var index = 0; index < name.Length; index++)
        {
            var character = name[index];
            if (index > 0 && char.IsUpper(character))
            {
                builder.Append('_');
            }

            builder.Append(char.ToLowerInvariant(character));
        }

        return builder.ToString();
    }

    internal static TEnum FromStore<TEnum>(string value)
        where TEnum : struct, Enum
    {
        var compact = value.Replace("_", string.Empty, StringComparison.Ordinal);
        if (Enum.TryParse<TEnum>(compact, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        throw new InvalidOperationException($"Unknown {typeof(TEnum).Name} value '{value}'.");
    }
}
