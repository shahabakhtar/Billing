using System.Globalization;
using System.Text.Json;

namespace Billing.Application.Specifications;

public static class FilterValueUtil
{
    public static bool TryTakeRaw(Dictionary<string, object> filters, string key, string altKey, out object? raw)
    {
        raw = null;
        var found = false;
        if (TryGet(filters, key, out var matchedKey, out raw))
        {
            filters.Remove(matchedKey);
            found = true;
        }

        if (!string.Equals(key, altKey, StringComparison.OrdinalIgnoreCase)
            && TryGet(filters, altKey, out matchedKey, out var altRaw))
        {
            filters.Remove(matchedKey);
            if (!found)
                raw = altRaw;
            found = true;
        }

        return found;
    }

    public static string? ToStringValue(object? raw)
    {
        if (raw == null)
            return null;

        if (raw is JsonElement element)
        {
            return element.ValueKind switch
            {
                JsonValueKind.String => element.GetString(),
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                _ => element.GetRawText()
            };
        }

        var text = Convert.ToString(raw, CultureInfo.InvariantCulture);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    public static bool TryParseGuid(object? raw, out Guid id)
    {
        if (raw is Guid guid)
        {
            id = guid;
            return true;
        }

        return Guid.TryParse(ToStringValue(raw), out id);
    }

    public static bool TryParseBool(object? raw, out bool value)
    {
        if (raw is bool boolean)
        {
            value = boolean;
            return true;
        }

        if (raw is JsonElement element && element.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            value = element.GetBoolean();
            return true;
        }

        var text = ToStringValue(raw);
        if (bool.TryParse(text, out value))
            return true;
        if (text == "1")
        {
            value = true;
            return true;
        }
        if (text == "0")
        {
            value = false;
            return true;
        }

        value = false;
        return false;
    }

    public static bool TryParseEnum<TEnum>(object? raw, out TEnum parsed) where TEnum : struct, Enum
    {
        if (raw is TEnum value)
        {
            parsed = value;
            return true;
        }

        if (raw is JsonElement element && element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var number))
        {
            parsed = (TEnum)Enum.ToObject(typeof(TEnum), number);
            return Enum.IsDefined(parsed);
        }

        return Enum.TryParse(ToStringValue(raw), true, out parsed);
    }

    public static bool TryParseDate(object? raw, out DateOnly parsed)
    {
        parsed = default;
        var text = ToStringValue(raw);
        return text != null && DateOnly.TryParse(text.Length > 10 ? text[..10] : text, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed);
    }

    public static bool TryParseDecimal(object? raw, out decimal parsed)
    {
        switch (raw)
        {
            case decimal number:
                parsed = number;
                return true;
            case int number:
                parsed = number;
                return true;
            case long number:
                parsed = number;
                return true;
            case double number:
                parsed = (decimal)number;
                return true;
            case float number:
                parsed = (decimal)number;
                return true;
            case JsonElement element when element.ValueKind == JsonValueKind.Number:
                return element.TryGetDecimal(out parsed);
        }

        return decimal.TryParse(ToStringValue(raw), NumberStyles.Number, CultureInfo.InvariantCulture, out parsed);
    }

    public static List<Guid> ParseGuidList(object? raw)
    {
        var ids = new List<Guid>();
        foreach (var item in Enumerate(raw))
        {
            if (TryParseGuid(item, out var id) && id != Guid.Empty)
                ids.Add(id);
        }

        return ids;
    }

    public static List<string> ParseStringList(object? raw)
        => Enumerate(raw).Select(ToStringValue).Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value!.Trim()).ToList();

    public static List<TEnum> ParseEnumList<TEnum>(object? raw) where TEnum : struct, Enum
    {
        var values = new List<TEnum>();
        foreach (var item in Enumerate(raw))
        {
            if (TryParseEnum(item, out TEnum parsed))
                values.Add(parsed);
        }

        return values;
    }

    private static bool TryGet(Dictionary<string, object> filters, string key, out string matchedKey, out object? raw)
    {
        if (filters.TryGetValue(key, out raw))
        {
            matchedKey = key;
            return true;
        }

        foreach (var pair in filters)
        {
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                matchedKey = pair.Key;
                raw = pair.Value;
                return true;
            }
        }

        matchedKey = string.Empty;
        raw = null;
        return false;
    }

    private static IEnumerable<object?> Enumerate(object? raw)
    {
        if (raw == null)
            yield break;

        if (raw is JsonElement element && element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                yield return item;
            yield break;
        }

        // A JSON string ("Locked, Invited") is split like a plain one.
        if (raw is JsonElement { ValueKind: JsonValueKind.String } jsonText)
            raw = jsonText.GetString();

        if (raw is string text)
        {
            foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                yield return part;
            yield break;
        }

        if (raw is System.Collections.IEnumerable items)
        {
            foreach (var item in items)
                yield return item;
            yield break;
        }

        yield return raw;
    }
}
