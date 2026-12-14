using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System.Text.Json;

internal static class MapVerification
{
    public static void VerifyPlans(StarSchemaService service)
    {
        var request = new StarQueryRequestDto("sebessegmeres", ChartType: "map");
        var plan = service.BuildQuery(request with { Map = new("county", "Pest' OR 1=1--") });
        if (plan.Sql.Contains("Pest'") || plan.Geography!.Parameters[0].Value.ToString() != "Pest' OR 1=1--")
            throw new Exception("Map scope must be parameterised");
        foreach (var invalid in new[] {
            request with { Map = new("rawSql") },
            request with { XAxis = new("helyszin", "varmegye") },
            request with { Map = new("point", Settlement: "A") },
            request with { Map = new("county", "Pest", "A") },
            request with { Measure = new("mertSebesseg", "sum") }
        })
        {
            try { service.BuildQuery(invalid); }
            catch (ArgumentException) { continue; }
            throw new Exception("Invalid map request accepted");
        }
        Console.WriteLine("PASS: Map levels, scope validation, parameterisation and measure whitelist");
        var filters = new List<QueryFilterDto> {
            new("helyszin", "uttipus", "eq", JsonSerializer.SerializeToElement("autópálya")),
            new("fact", "gyorshajtas", "eq", JsonSerializer.SerializeToElement(true)) };
        var filtered = service.BuildQuery(request with { Filters = filters });
        if (filtered.Parameters?.Count != 2 || filtered.Sql.Contains("autópálya")
            || filtered.Sql.Split("JOIN dbo.DimHelyszin").Length != 2)
            throw new Exception("Map filters must be parameterised without duplicate location joins");
        var pie = service.BuildQuery(new("sebessegmeres", new("helyszin", "varmegye"), Filters: filters, ChartType: "pie"));
        if (pie.Parameters?.Count != 2) throw new Exception("Pie filters missing");
        Console.WriteLine("PASS: Pie and map filter parameters; map joins not duplicated");
    }

    public static async Task VerifyDatabaseAsync(StarSchemaService service, IConfiguration configuration)
    {
        var filters = new List<QueryFilterDto> {
            new("helyszin", "uttipus", "eq", JsonSerializer.SerializeToElement("autópálya")),
            new("fact", "gyorshajtas", "eq", JsonSerializer.SerializeToElement(true)) };
        var filteredBar = await service.ExecuteQueryAsync(new("sebessegmeres", new("helyszin", "varmegye"), Filters: filters));
        var filteredPie = await service.ExecuteQueryAsync(new("sebessegmeres", new("helyszin", "varmegye"), Filters: filters, ChartType: "pie"));
        var filteredMap = await service.ExecuteQueryAsync(new("sebessegmeres", Filters: filters, ChartType: "map"));
        if (!filteredBar.Rows.SequenceEqual(filteredPie.Rows) || filteredMap.Map!.Rows.Any(row =>
            filteredBar.Rows.Single(b => Equals(b.X, row.County)).Value != row.Value)
            || filteredMap.Map.Rows.Count != filteredBar.Rows.Count)
            throw new Exception("Filtered bar, pie and map aggregates differ");
        var filteredSettlements = await service.ExecuteQueryAsync(new("sebessegmeres", Filters: filters, ChartType: "map", Map: new("settlement")));
        var filteredCounty = filteredSettlements.Map!.Rows.First().County!;
        var filteredChildren = await service.ExecuteQueryAsync(new("sebessegmeres", Filters: filters, ChartType: "map", Map: new("settlement", filteredCounty)));
        var filteredSettlement = filteredChildren.Map!.Rows.First().Settlement!;
        var filteredPoints = await service.ExecuteQueryAsync(new("sebessegmeres", Filters: filters, ChartType: "map", Map: new("point", filteredCounty, filteredSettlement)));
        foreach (var result in new[] { filteredMap, filteredChildren, filteredPoints })
            if (result.Map!.Rows.Sum(row => row.MeasurementCount) + result.Map.ExcludedMeasurements != result.Map.TotalMeasurements)
                throw new Exception("Filtered map diagnostics do not reconcile");
        Console.WriteLine("PASS: Filtered pie/map match bar; filtered drill-down and diagnostics reconcile");
        var orBar = await service.ExecuteQueryAsync(new("sebessegmeres", new("helyszin", "varmegye"), Filters: filters, FilterLogic: "or"));
        var orPie = await service.ExecuteQueryAsync(new("sebessegmeres", new("helyszin", "varmegye"), Filters: filters, FilterLogic: "or", ChartType: "pie"));
        var orMap = await service.ExecuteQueryAsync(new("sebessegmeres", Filters: filters, FilterLogic: "or", ChartType: "map", Map: new("county", filteredCounty)));
        if (!orBar.Rows.SequenceEqual(orPie.Rows) || orMap.Map!.Rows.Count != 1
            || orMap.Map.Rows[0].County != filteredCounty
            || orMap.Map.Rows[0].Value != orBar.Rows.Single(row => Equals(row.X, filteredCounty)).Value)
            throw new Exception("OR filters bypass map scope or differ across chart types");
        Console.WriteLine("PASS: OR filters match bar/pie and stay inside selected map scope");
        foreach (var (measure, aggregation) in new[] { ("meresekSzama", "count"), ("sebessegtullepes", "avg"), ("sebessegtullepes", "max") })
        {
            var selection = new MeasureSelectionDto(measure, aggregation);
            var map = await service.ExecuteQueryAsync(new("sebessegmeres", Measure: selection, ChartType: "map"));
            var bars = await service.ExecuteQueryAsync(new("sebessegmeres", new("helyszin", "varmegye"), Measure: selection));
            if (map.Map!.Rows.Count != bars.Rows.Count || map.Map.Rows.Any(row =>
                bars.Rows.Single(b => Equals(b.X, row.County)).Value != row.Value))
                throw new Exception("County map differs from independent grouped chart query");
            Console.WriteLine($"PASS: County map {aggregation} matches direct fact grouping ({map.Map.Rows.Count} counties)");
        }
        var root = await service.ExecuteQueryAsync(new("sebessegmeres", ChartType: "map"));
        var county = root.Map!.Rows.First().County!;
        var children = await service.ExecuteQueryAsync(new("sebessegmeres", ChartType: "map", Map: new("settlement", county)));
        var settlement = children.Map!.Rows.First().Settlement!;
        var points = await service.ExecuteQueryAsync(new("sebessegmeres", ChartType: "map", Map: new("point", county, settlement)));
        if (children.Map.Rows.Sum(r => r.MeasurementCount) + children.Map.ExcludedMeasurements != children.Map.TotalMeasurements ||
            points.Map!.Rows.Sum(r => r.MeasurementCount) + points.Map.ExcludedMeasurements != points.Map.TotalMeasurements)
            throw new Exception("Map hierarchy counts do not reconcile");
        Console.WriteLine("PASS: County → settlement → point parameterised drill-down and measurement accounting");
        var drone = await service.ExecuteQueryAsync(new("dronmeres", ChartType: "map"));
        if (drone.Map!.Rows.Sum(r => r.MeasurementCount) + drone.Map.ExcludedMeasurements != drone.Map.TotalMeasurements)
            throw new Exception("Drone map count mismatch");
        Console.WriteLine("PASS: Drone geography counts facts without vehicle bridge multiplication");

        const string fixture = """
            DECLARE @Facts TABLE(HelyszinID int, Latitude decimal(18,7), Longitude decimal(18,7), Sebessegtullepes int);
            DECLARE @Locations TABLE(HelyszinID int, Varmegye nvarchar(100), Telepules nvarchar(100));
            INSERT @Locations VALUES (1,N'Pest',N'A'),(2,N'Pest',N'B'),(3,N'Unused',N'Unused');
            INSERT @Facts VALUES (1,47,19,10),(1,47,19,10),(1,48,20,100),(2,NULL,NULL,0),(NULL,100,19,500);
            """;
        await using var connection = new SqlConnection(configuration.GetConnectionString("DefaultConnection"));
        await connection.OpenAsync();
        foreach (var (level, operation, expected, included) in new[] {
            ("county", "avg", 30m, 4L), ("county", "max", 100m, 4L),
            ("settlement", "avg", 40m, 3L), ("point", "avg", 10m, 2L)
        })
        {
            var plan = service.BuildQuery(new("sebessegmeres", Measure: new("sebessegtullepes", operation),
                ChartType: "map", Map: new(level)));
            var sql = fixture + plan.Sql.Replace("dbo.FactSebessegmeres", "@Facts").Replace("dbo.DimHelyszin", "@Locations");
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.AddRange(plan.Geography!.Parameters.ToArray());
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync() || Convert.ToDecimal(reader.GetValue(4)) != expected || reader.GetInt64(5) != included)
                throw new Exception($"Map fixture failed: {level} {operation}");
            if (reader.GetString(0) != "Pest") throw new Exception("Unused location was included");
            while (await reader.ReadAsync()) { }
            await reader.NextResultAsync();
            await reader.ReadAsync();
            if (reader.GetInt64(0) != 5 || reader.GetInt64(1) != 2) throw new Exception("Missing coordinate accounting failed");

            while (await reader.NextResultAsync()) { }
            Console.WriteLine($"PASS: {level} {operation} fixture: fact-level aggregate, missing location/GPS and unused dimensions");
        }
        foreach (var level in new[] { "county", "settlement", "point" })
        {
            var plan = service.BuildQuery(new("sebessegmeres", Measure: new("sebessegtullepes", "max"),
                Filters: [new("fact", "sebessegtullepes", "gt", JsonSerializer.SerializeToElement(10))],
                ChartType: "map", Map: new(level)));
            var sql = fixture + plan.Sql.Replace("dbo.FactSebessegmeres", "@Facts").Replace("dbo.DimHelyszin", "@Locations");
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.AddRange(plan.Geography!.Parameters.ToArray());
            command.Parameters.AddRange(plan.Parameters!.ToArray());
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync() || Convert.ToDecimal(reader.GetValue(4)) != 100 || reader.GetInt64(5) != 1)
                throw new Exception("Filtered fixture grouping failed: " + level);
            while (await reader.ReadAsync()) { }
            await reader.NextResultAsync();
            await reader.ReadAsync();
            if (reader.GetInt64(0) != 2 || reader.GetInt64(1) != 1)
                throw new Exception("Filtered fixture diagnostics include unfiltered measurements: " + level);
            while (await reader.NextResultAsync()) { }
            Console.WriteLine("PASS: Filtered " + level + " fixture: aggregates and missing-location/GPS diagnostics");
        }
    }

    public static async Task ProfileAsync(IConfiguration configuration)
    {
        await using var connection = new SqlConnection(configuration.GetConnectionString("DefaultConnection"));
        await connection.OpenAsync();
        foreach (var fact in StarSchemaRegistry.Facts.Values)
        {

            var sql = $"""
                SELECT COUNT_BIG(*) Total,
                  COUNT_BIG(CASE WHEN Latitude BETWEEN -90 AND 90 AND Longitude BETWEEN -180 AND 180
                    AND NOT (Latitude = 0 AND Longitude = 0) THEN 1 END) ValidCoordinates,
                  MIN(Latitude), MAX(Latitude), MIN(Longitude), MAX(Longitude)
                FROM {fact.TableName};
                SELECT COUNT_BIG(*) FROM (
                  SELECT DISTINCT Latitude, Longitude FROM {fact.TableName}
                  WHERE Latitude IS NOT NULL AND Longitude IS NOT NULL
                ) p;
                SELECT h.Varmegye, COUNT_BIG(*) FROM {fact.TableName} f
                LEFT JOIN dbo.DimHelyszin h ON h.HelyszinID = f.HelyszinID
                GROUP BY h.Varmegye ORDER BY h.Varmegye;
                """;
            await using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
            await using var reader = await command.ExecuteReaderAsync();
            Console.WriteLine(fact.Id);
            do
            {
                while (await reader.ReadAsync())
                    Console.WriteLine(string.Join(" | ", Enumerable.Range(0, reader.FieldCount)
                        .Select(i => reader.IsDBNull(i) ? "NULL" : reader.GetValue(i).ToString())));
            } while (await reader.NextResultAsync());
        }
    }
}
