using System.Collections;
using System.Globalization;
using System.Numerics;

namespace SampSharp.Entities.Extensions.Inspector;

/// <summary>
/// Converts values to and from the text on the page.
/// </summary>
internal static class ValueFormatter
{
    private const int MaxItems = 20;
    private const int MaxLength = 200;

    public static string Format(object? value)
    {
        var result = Format(value, true);
        return result.Length > MaxLength ? result[..MaxLength] + "…" : result;
    }

    public static bool CanParse(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;

        return type == typeof(string) || type == typeof(bool) || type == typeof(int) || type == typeof(long) ||
               type == typeof(float) || type == typeof(double) || type == typeof(byte) || type == typeof(TimeSpan) ||
               type == typeof(Vector2) || type == typeof(Vector3) || type == typeof(Vector4) || type.IsEnum;
    }

    public static object? Parse(string value, Type type)
    {
        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            if (value is "" or "null")
            {
                return null;
            }

            type = underlying;
        }

        if (type == typeof(string))
        {
            return value;
        }

        if (type.IsEnum)
        {
            return Enum.Parse(type, value, true);
        }

        if (type == typeof(TimeSpan))
        {
            return TimeSpan.Parse(value, CultureInfo.InvariantCulture);
        }

        if (type == typeof(Vector2))
        {
            var v = ParseVector(value, 2);
            return new Vector2(v[0], v[1]);
        }

        if (type == typeof(Vector3))
        {
            var v = ParseVector(value, 3);
            return new Vector3(v[0], v[1], v[2]);
        }

        if (type == typeof(Vector4))
        {
            var v = ParseVector(value, 4);
            return new Vector4(v[0], v[1], v[2], v[3]);
        }

        return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
    }

    private static float[] ParseVector(string value, int length)
    {
        var parts = value.Trim().Trim('<', '>').Split(',', StringSplitOptions.TrimEntries);

        return parts.Length == length
            ? parts.Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray()
            : throw new FormatException($"Expected {length} numbers separated by commas.");
    }

    private static string Format(object? value, bool expand)
    {
        return value switch
        {
            null => "null",
            string s => s,
            Component c => c.GetType().Name,
            EntityId id => id.IsEmpty ? "(empty)" : "entity",
            IEnumerable items when expand => FormatItems(items),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? ""
        };
    }

    private static string FormatItems(IEnumerable items)
    {
        var list = items.Cast<object?>().Take(MaxItems + 1).Select(x => Format(x, false)).ToList();

        if (list.Count > MaxItems)
        {
            list[MaxItems] = "…";
        }

        return $"[{string.Join(", ", list)}]";
    }
}
