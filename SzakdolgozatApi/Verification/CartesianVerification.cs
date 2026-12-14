using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

internal static class CartesianVerification
{
    public static void VerifyPlans(StarSchemaService service)
    {
        var scatter = new StarQueryRequestDto("sebessegmeres", ChartType: "scatter", Scatter: new("sebesseghatar", "mertSebesseg"));
        var plan = service.BuildQuery(scatter);
        if (!plan.Sql.Contains("COUNT_BIG(*)") || !plan.Sql.Contains("GROUP BY f.Sebesseghatar, f.MertSebesseg")
            || plan.Sql.Contains("JOIN") || !plan.Sql.Contains("TOP (20001)"))
            throw new Exception("Scatter must count fact observations per exact XY pair without joins");
        foreach (var invalid in new[] {
            scatter with { Scatter = null }, scatter with { Scatter = new("gyorshajtas", "mertSebesseg") },
            scatter with { Scatter = new("mertSebesseg; DROP TABLE X", "mertSebesseg") },
            scatter with { XAxis = new("helyszin", "varmegye") }, scatter with { Measure = new("meresekSzama") },
            new StarQueryRequestDto("sebessegmeres", new("helyszin", "varmegye"), ChartType: "line"),
        })
        {
            try { service.BuildQuery(invalid); }
            catch (Exception) { continue; }
            throw new Exception("Invalid Cartesian query accepted");
        }
        var filtered = service.BuildQuery(scatter with { Filters = [
            new("fact", "mertSebesseg", "lt", JsonSerializer.SerializeToElement(100), "x"),
            new("fact", "sebesseghatar", "gt", JsonSerializer.SerializeToElement(30), "y")], FilterLogic = "or" });
        if (filtered.Parameters?.Count != 2 || filtered.Sql.Contains(" OR "))
            throw new Exception("Scatter groups must be AND-ed even though both use the fact table");
        if (service.BuildQuery(new("sebessegmeres", new("datum", "datum"), ChartType: "line")).ChartType != "line")
            throw new Exception("Date-based line query rejected");
        Console.WriteLine("PASS: Line/scatter validation, numeric whitelist, grouped filters and observation semantics");
        var grouped = new StarQueryRequestDto("sebessegmeres", new("helyszin", "varmegye"), ChartType: "scatter",
            Scatter: new(XMeasure: new("meresekSzama", "count"), YMeasure: new("mertSebesseg", "avg")));
        var groupPlan = service.BuildQuery(grouped);
        if (groupPlan.ScatterMetadata?.GroupBy.ColumnId != "varmegye" || !groupPlan.Sql.Contains("SELECT DISTINCT")
            || !groupPlan.Sql.Contains("COUNT_BIG(*) AS XValue") || !groupPlan.Sql.Contains("AVG(CAST(YMeasureValue"))
            throw new Exception("Grouped scatter needs two aggregates over deduplicated fact/group pairs");
        foreach (var invalid in new[] {
            grouped with { XAxis = null },
            grouped with { Scatter = new(XMeasure: new("meresekSzama", "count")) },
            grouped with { Scatter = new(XMeasure: new("mertSebesseg", "COUNT(*)"), YMeasure: new("mertSebesseg", "avg")) },
        })
        {
            try { service.BuildQuery(invalid); }
            catch (Exception) { continue; }
            throw new Exception("Invalid grouped scatter query accepted");
        }
        Console.WriteLine("PASS: Grouped scatter grouping and both aggregate whitelists");
    }

    public static async Task VerifyDatabaseAsync(StarSchemaService service, IConfiguration configuration)
    {
        await using var connection = new SqlConnection(configuration.GetConnectionString("DefaultConnection"));
        await connection.OpenAsync();
        foreach (var (fact, selection, baseline) in new[] {
            ("sebessegmeres", new ScatterSelectionDto("sebesseghatar", "mertSebesseg"), """
                SELECT Sebesseghatar, MertSebesseg, COUNT_BIG(*) FROM dbo.FactSebessegmeres
                WHERE Sebesseghatar IS NOT NULL AND MertSebesseg IS NOT NULL
                GROUP BY Sebesseghatar, MertSebesseg ORDER BY Sebesseghatar, MertSebesseg
                """),
            ("dronmeres", new ScatterSelectionDto("helyszinMerete", "erintettJarmuvekSzama"), """
                SELECT HelyszinMereteM2, ErintettJarmuvekSzama, COUNT_BIG(*) FROM dbo.FactDronMeres
                WHERE HelyszinMereteM2 IS NOT NULL AND ErintettJarmuvekSzama IS NOT NULL
                GROUP BY HelyszinMereteM2, ErintettJarmuvekSzama ORDER BY HelyszinMereteM2, ErintettJarmuvekSzama
                """),
        })
        {
            var actual = await service.ExecuteQueryAsync(new(fact, ChartType: "scatter", Scatter: selection));
            await using var command = new SqlCommand(baseline, connection);
            await using var reader = await command.ExecuteReaderAsync();
            var expected = new List<QueryRowDto>();
            while (await reader.ReadAsync()) expected.Add(new(reader.GetValue(0), reader.GetValue(1), Convert.ToDecimal(reader.GetValue(2))));
            if (!actual.Rows.SequenceEqual(expected)) throw new Exception("Scatter differs from baseline: " + fact);
            Console.WriteLine($"PASS: {fact} scatter exact XY pairs and measurement counts match baseline ({actual.Rows.Count} points)");
        }
        var lineRequest = new StarQueryRequestDto("sebessegmeres", new("datum", "datum"),
            Measure: new("mertSebesseg", "avg"), ChartType: "line");
        var line = await service.ExecuteQueryAsync(lineRequest);
        var bar = await service.ExecuteQueryAsync(lineRequest with { ChartType = "bar" });
        if (!line.Rows.SequenceEqual(bar.Rows)) throw new Exception("Line aggregation differs from bar");
        Console.WriteLine("PASS: Line uses original grouped aggregates in chronological order");

        foreach (var (factId, group, yMeasure) in new[] {
            ("sebessegmeres", new ColumnSelectionDto("helyszin", "varmegye"), new MeasureSelectionDto("mertSebesseg", "avg")),
            ("sebessegmeres", new ColumnSelectionDto("helyszin", "telepules"), new MeasureSelectionDto("sebessegtullepes", "max")),
            ("dronmeres", new ColumnSelectionDto("jarmu", "marka"), new MeasureSelectionDto("helyszinMerete", "avg")),
        })
        {
            var filters = factId == "sebessegmeres"
                ? new List<QueryFilterDto> { new("fact", "mertSebesseg", "lt", JsonSerializer.SerializeToElement(100), "y") } : [];
            var request = new StarQueryRequestDto(factId, group, Filters: filters, ChartType: "scatter",
                Scatter: new(XMeasure: new("meresekSzama", "count"), YMeasure: yMeasure));
            var scatter = await service.ExecuteQueryAsync(request);
            var counts = await service.ExecuteQueryAsync(new(factId, group, Filters: filters));
            var values = await service.ExecuteQueryAsync(new(factId, group, Measure: yMeasure, Filters: filters));
            if (scatter.Scatter?.GroupBy.ColumnId != group.ColumnId || scatter.Rows.Count != values.Rows.Count(row => row.Value is not null))
                throw new Exception("Grouped scatter metadata or group count differs");
            foreach (var point in scatter.Rows)
            {
                var count = counts.Rows.Single(row => Equals(row.X, point.Group)).Value;
                var value = values.Rows.Single(row => Equals(row.X, point.Group)).Value;
                if (Convert.ToDecimal(point.X) != count || Convert.ToDecimal(point.Y) != value || point.Value != count)
                    throw new Exception("Grouped scatter aggregates differ: " + factId);
            }
            Console.WriteLine($"PASS: Grouped {factId}/{group.ColumnId} scatter matches both independent aggregates ({scatter.Rows.Count} groups)");
        }

        const string groupedFixture = """
            DECLARE @Facts TABLE(DronMeresID bigint, HelyszinMereteM2 int, ErintettJarmuvekSzama int);
            DECLARE @Bridge TABLE(DronMeresID bigint, JarmuID int);
            DECLARE @Vehicles TABLE(JarmuID int, Marka nvarchar(50));
            INSERT @Facts VALUES(1,100,2),(2,200,1),(3,100,2),(4,NULL,5);
            INSERT @Bridge VALUES(1,1),(1,2),(2,1),(3,1),(4,3);
            INSERT @Vehicles VALUES(1,N'A'),(2,N'A'),(3,N'B'),(4,N'Unused');
            """;
        var groupedPlan = service.BuildQuery(new("dronmeres", new("jarmu", "marka"), ChartType: "scatter",
            Scatter: new(XMeasure: new("erintettJarmuvekSzama", "sum"), YMeasure: new("helyszinMerete", "avg"))));
        await using (var command = new SqlCommand(groupedFixture + groupedPlan.Sql.Replace("dbo.FactDronMeres", "@Facts")
            .Replace("dbo.BridgeDronMeresJarmu", "@Bridge").Replace("dbo.DimJarmu", "@Vehicles"), connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync() || Convert.ToDecimal(reader.GetValue(0)) != 5m
                || Convert.ToDecimal(reader.GetValue(1)) != 133.333333m || reader.GetInt64(2) != 3 || reader.GetString(3) != "A"
                || await reader.ReadAsync())
                throw new Exception("Grouped scatter bridge fixture failed");
        }
        Console.WriteLine("PASS: Grouped scatter bridge fixture: SUM and AVG preserved, unknown aggregates and unused inventory excluded");

        var fixturePlan = service.BuildQuery(new("sebessegmeres", ChartType: "scatter", Scatter: new("sebesseghatar", "mertSebesseg"),
            Filters: [new("fact", "mertSebesseg", "lt", JsonSerializer.SerializeToElement(100), "x"),
                new("fact", "sebesseghatar", "gt", JsonSerializer.SerializeToElement(0), "y")], FilterLogic: "or"));
        const string fixture = """
            DECLARE @Facts TABLE (Sebesseghatar smallint, MertSebesseg smallint);
            INSERT @Facts VALUES (50,80),(50,80),(50,120),(0,80),(50,NULL),(NULL,80),(50,0),(50,-5);
            """;
        await using var fixtureCommand = new SqlCommand(fixture + fixturePlan.Sql.Replace("dbo.FactSebessegmeres", "@Facts"), connection);
        fixtureCommand.Parameters.AddRange(fixturePlan.Parameters!.ToArray());
        await using var fixtureReader = await fixtureCommand.ExecuteReaderAsync();
        var points = new List<(int X, int Y, long Count)>();
        while (await fixtureReader.ReadAsync()) points.Add((Convert.ToInt32(fixtureReader.GetValue(0)), Convert.ToInt32(fixtureReader.GetValue(1)), fixtureReader.GetInt64(2)));
        if (!points.SequenceEqual(new[] { (50, -5, 1L), (50, 0, 1L), (50, 80, 2L) }))
            throw new Exception("Scatter fixture lost duplicates, missing values, zero/negative observations or group AND semantics");
        Console.WriteLine("PASS: Scatter fixture: duplicate frequency, missing pairs, zero/negative values, filter groups");
    }
}
