using System.Text.Json;

namespace ForeverSky.Api.Assistant;

public record ResultTable(string Name, IReadOnlyList<string> Columns, IReadOnlyList<Dictionary<string, JsonElement>> Rows);

public static class ResultTables
{
    public static List<ResultTable> Flatten(string id, JsonElement result)
    {
        var tables = new List<ResultTable>();
        if (result.ValueKind == JsonValueKind.Array) tables.Add(Table(id, result));
        else if (result.ValueKind == JsonValueKind.Object)
        {
            var scalars = new Dictionary<string, JsonElement>();
            foreach (var p in result.EnumerateObject())
            {
                if (p.Value.ValueKind == JsonValueKind.Array && p.Value.EnumerateArray().All(e => e.ValueKind == JsonValueKind.Object))
                    tables.Add(Table($"{id}.{p.Name}", p.Value));
                else
                    AddFlat(scalars, p.Name, p.Value);
            }
            if (scalars.Count > 0) tables.Insert(0, new ResultTable(id, [.. scalars.Keys], [scalars]));
        }
        return tables;
    }

    public static string Describe(IReadOnlyList<ResultTable> tables, int maxChars)
    {
        var parts = new List<string>();
        foreach (var t in tables)
        {
            var rows = JsonSerializer.Serialize(t.Rows);
            var shown = rows.Length <= maxChars / Math.Max(1, tables.Count)
                ? rows
                : JsonSerializer.Serialize(t.Rows.Take(5)) + $" (showing 5 of {t.Rows.Count} rows)";
            parts.Add($"Table {t.Name} ({t.Rows.Count} rows, columns: {string.Join(", ", t.Columns)}): {shown}");
        }
        return string.Join("\n", parts);
    }

    private static ResultTable Table(string name, JsonElement array)
    {
        var rows = array.EnumerateArray().Select(item =>
        {
            var row = new Dictionary<string, JsonElement>();
            if (item.ValueKind == JsonValueKind.Object)
                foreach (var p in item.EnumerateObject()) AddFlat(row, p.Name, p.Value);
            else row["value"] = item;
            return row;
        }).ToList();
        return new ResultTable(name, [.. rows.SelectMany(r => r.Keys).Distinct()], rows);
    }

    private static void AddFlat(Dictionary<string, JsonElement> row, string key, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
            foreach (var p in value.EnumerateObject()) AddFlat(row, $"{key}.{p.Name}", p.Value);
        else if (value.ValueKind != JsonValueKind.Array)
            row[key] = value;
    }
}
