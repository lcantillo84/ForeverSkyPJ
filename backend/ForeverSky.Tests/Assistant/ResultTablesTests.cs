using System.Text.Json;
using ForeverSky.Api.Assistant;

namespace ForeverSky.Tests.Assistant;

public class ResultTablesTests
{
    [Fact]
    public void Object_becomes_a_scalar_table_plus_one_table_per_list()
    {
        var json = JsonSerializer.SerializeToElement(new { name = "Titan", kpis = new { days = 25 }, daily = new[] { new { date = "Oct 16", cc = 108.3 }, new { date = "Oct 17", cc = 111.2 } } });

        var tables = ResultTables.Flatten("r1", json);

        Assert.Equal(["r1", "r1.daily"], tables.Select(t => t.Name));
        Assert.Equal(["name", "kpis.days"], tables[0].Columns);
        Assert.Equal(2, tables[1].Rows.Count);
    }

    [Fact]
    public void Big_tables_are_described_with_a_sample()
    {
        var rows = Enumerable.Range(1, 200).Select(i => new { day = i, temp = 90.5 }).ToArray();
        var tables = ResultTables.Flatten("r1", JsonSerializer.SerializeToElement(rows));

        var text = ResultTables.Describe(tables, 1000);

        Assert.Contains("showing 5 of 200 rows", text);
        Assert.True(text.Length < 1000);
    }
}
