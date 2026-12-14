using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
var configuration = new ConfigurationBuilder().SetBasePath(root)
    .AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json", optional: true)
    .AddEnvironmentVariables().Build();
var service = new StarSchemaService(configuration);
if (args.Contains("--profile-map"))
{
    await MapVerification.ProfileAsync(configuration);
    return;
}
MapVerification.VerifyPlans(service);
CartesianVerification.VerifyPlans(service);
var county = new ColumnSelectionDto("helyszin", "varmegye");
var device = new ColumnSelectionDto("meresieszkoz", "tipus");
var drone = new ColumnSelectionDto("dron", "azonosito");
var vehicle = new ColumnSelectionDto("jarmu", "marka");
var cases = new (string Name, StarQueryRequestDto Request, string Baseline)[]
{
    ("County + device count", new("sebessegmeres", county, device), """
        SELECT h.Varmegye, e.EszkozTipus, COUNT_BIG(*)
        FROM dbo.FactSebessegmeres f
        INNER JOIN dbo.DimHelyszin h ON h.HelyszinID = f.HelyszinID
        INNER JOIN dbo.DimMeresiEszkoz e ON e.EszkozID = f.EszkozID
        GROUP BY h.Varmegye, e.EszkozTipus ORDER BY h.Varmegye, e.EszkozTipus
        """),
    ("County count", new("sebessegmeres", county), """
        SELECT h.Varmegye, NULL, COUNT_BIG(*) FROM dbo.FactSebessegmeres f
        INNER JOIN dbo.DimHelyszin h ON h.HelyszinID = f.HelyszinID
        GROUP BY h.Varmegye ORDER BY h.Varmegye
        """),
    ("County average speeding excess", new("sebessegmeres", county,
        Measure: new("sebessegtullepes", "avg")), """
        SELECT h.Varmegye, NULL, AVG(CAST(f.Sebessegtullepes AS decimal(28,6)))
        FROM dbo.FactSebessegmeres f
        INNER JOIN dbo.DimHelyszin h ON h.HelyszinID = f.HelyszinID
        GROUP BY h.Varmegye ORDER BY h.Varmegye
        """),
    ("Drone + vehicle count", new("dronmeres", drone, vehicle), """
        SELECT dr.ForrasDronID, j.Marka, COUNT_BIG(DISTINCT f.DronMeresID)
        FROM dbo.FactDronMeres f
        INNER JOIN dbo.DimDron dr ON dr.DronID = f.DronID
        INNER JOIN dbo.BridgeDronMeresJarmu b ON b.DronMeresID = f.DronMeresID
        INNER JOIN dbo.DimJarmu j ON j.JarmuID = b.JarmuID
        GROUP BY dr.ForrasDronID, j.Marka ORDER BY dr.ForrasDronID, j.Marka
        """),
    ("Filtered county: related road type and speeding flag", new("sebessegmeres", county,
        Filters: [new("helyszin", "uttipus", "eq", JsonSerializer.SerializeToElement("autópálya")),
            new("fact", "gyorshajtas", "eq", JsonSerializer.SerializeToElement(true))]), """
        SELECT h.Varmegye, NULL, COUNT_BIG(*) FROM dbo.FactSebessegmeres f
        INNER JOIN dbo.DimHelyszin h ON h.HelyszinID = f.HelyszinID
        WHERE h.Uttipus = N'autópálya' AND f.Gyorshajtas = 1
        GROUP BY h.Varmegye ORDER BY h.Varmegye
        """),
    ("Filter groups always use AND, even with legacy OR logic", new("sebessegmeres", county,
        Filters: [new("helyszin", "uttipus", "eq", JsonSerializer.SerializeToElement("autópálya")),
            new("fact", "gyorshajtas", "eq", JsonSerializer.SerializeToElement(true))], FilterLogic: "or"), """
        SELECT h.Varmegye, NULL, COUNT_BIG(*) FROM dbo.FactSebessegmeres f
        INNER JOIN dbo.DimHelyszin h ON h.HelyszinID = f.HelyszinID
        WHERE h.Uttipus = N'autópálya' AND f.Gyorshajtas = 1
        GROUP BY h.Varmegye ORDER BY h.Varmegye
        """),
    ("County A OR county B, AND measured speed below 100", new("sebessegmeres", county,
        Filters: [new("helyszin", "varmegye", "eq", JsonSerializer.SerializeToElement("Baranya"), "x"),
            new("helyszin", "varmegye", "eq", JsonSerializer.SerializeToElement("Jász-Nagykun-Szolnok"), "x"),
            new("fact", "mertSebesseg", "lt", JsonSerializer.SerializeToElement(100), "y")],
        FilterGroupLogic: new() { ["x"] = "or", ["y"] = "and" }), """
        SELECT h.Varmegye, NULL, COUNT_BIG(*) FROM dbo.FactSebessegmeres f
        INNER JOIN dbo.DimHelyszin h ON h.HelyszinID = f.HelyszinID
        WHERE (h.Varmegye = N'Baranya' OR h.Varmegye = N'Jász-Nagykun-Szolnok') AND f.MertSebesseg < 100
        GROUP BY h.Varmegye ORDER BY h.Varmegye
        """),
    ("OR combines whole ranges, not individual bounds", new("sebessegmeres", county,
        Filters: [new("fact", "mertSebesseg", "between", JsonSerializer.SerializeToElement(new { from = 90, to = 100 })),
            new("fact", "mertSebesseg", "between", JsonSerializer.SerializeToElement(new { from = 150, to = 160 }))], FilterLogic: "or"), """
        SELECT h.Varmegye, NULL, COUNT_BIG(*) FROM dbo.FactSebessegmeres f
        INNER JOIN dbo.DimHelyszin h ON h.HelyszinID = f.HelyszinID
        WHERE (f.MertSebesseg >= 90 AND f.MertSebesseg <= 100) OR (f.MertSebesseg >= 150 AND f.MertSebesseg <= 160)
        GROUP BY h.Varmegye ORDER BY h.Varmegye
        """),
    ("Filtered county: numeric and full calendar date ranges", new("sebessegmeres", county,
        Measure: new("mertSebesseg", "max"),
        Filters: [new("fact", "mertSebesseg", "between", JsonSerializer.SerializeToElement(new { from = 90, to = 200 })),
            new("fact", "meresDatuma", "between", JsonSerializer.SerializeToElement(new { from = "2024-01-01", to = "2025-12-31" }))]), """
        SELECT h.Varmegye, NULL, MAX(f.MertSebesseg) FROM dbo.FactSebessegmeres f
        INNER JOIN dbo.DimHelyszin h ON h.HelyszinID = f.HelyszinID
        WHERE f.MertSebesseg >= 90 AND f.MertSebesseg <= 200
            AND f.MeresDatuma >= '20240101' AND f.MeresDatuma < '20260101'
        GROUP BY h.Varmegye ORDER BY h.Varmegye
        """),
    ("Filtered drone bridge", new("dronmeres", drone, vehicle,
        Filters: [new("jarmu", "marka", "eq", JsonSerializer.SerializeToElement("Ford"))]), """
        SELECT dr.ForrasDronID, j.Marka, COUNT_BIG(DISTINCT f.DronMeresID)
        FROM dbo.FactDronMeres f
        INNER JOIN dbo.DimDron dr ON dr.DronID = f.DronID
        INNER JOIN dbo.BridgeDronMeresJarmu b ON b.DronMeresID = f.DronMeresID
        INNER JOIN dbo.DimJarmu j ON j.JarmuID = b.JarmuID
        WHERE j.Marka = N'Ford'
        GROUP BY dr.ForrasDronID, j.Marka ORDER BY dr.ForrasDronID, j.Marka
        """)
};
void Check(bool condition, string name)
{
    if (!condition) throw new Exception("FAIL: " + name);
    Console.WriteLine("PASS: " + name);
}
void Reject(StarQueryRequestDto request, string name)
{
    try { service.BuildQuery(request); }
    catch (Exception) { Console.WriteLine("PASS: " + name); return; }
    throw new Exception("FAIL: " + name);
}
foreach (var test in cases)
{
    var plan = service.BuildQuery(test.Request);
    Check(plan.Sql.Contains("GROUP BY") && plan.Sql.Contains("SELECT DISTINCT") &&
        !plan.Sql.Contains("TOP (5000)"), test.Name + " SQL compilation");
}
var sameDimension = service.BuildQuery(new("sebessegmeres", county, new("helyszin", "telepules")));
var pie = new StarQueryRequestDto("sebessegmeres", device, ChartType: "pie");
Check(service.BuildQuery(pie).ChartType == "pie", "Pie measurement distribution accepted");
Check(service.BuildQuery(pie with { ChartType = "PIE" }).ChartType == "pie", "Chart type normalisation");
Check(service.BuildQuery(new("sebessegmeres", county)).ChartType == "bar", "Legacy request defaults to bar");
Reject(pie with { ChartType = "histogram" }, "Unsupported chart type rejected");
Reject(pie with { ChartType = null! }, "Null chart type rejected");
Reject(pie with { YAxis = county }, "Two-dimensional pie rejected");
Reject(pie with { Measure = new("sebessegtullepes", "avg") }, "Pie average rejected");
Reject(new("dronmeres", vehicle, ChartType: "pie"), "Overlapping bridge categories rejected for pie");
Check(service.GetSchema().Single(f => f.Id == "dronmeres").Dimensions
    .Single(d => d.Id == "jarmu").IsMultiValued, "Bridge multiplicity exposed in metadata");
Check(sameDimension.Sql.Split("INNER JOIN dbo.DimHelyszin").Length == 2, "Join deduplication");
Reject(new("dbo.FactSebessegmeres", county), "Raw table name rejected");
Reject(new("sebessegmeres", new("helyszin", "Varmegye; DROP TABLE x")), "SQL column fragment rejected");
Reject(new("sebessegmeres", drone), "Fact-specific dimension validation");
Reject(new("sebessegmeres", county, Measure: new("mertSebesseg", "sum")), "Disallowed aggregation rejected");
Reject(new("sebessegmeres", county, Measure: new("meresekSzama", "COUNT(*)")), "SQL aggregation fragment rejected");
Reject(new("sebessegmeres", null!), "Missing axis rejected");
var filtered = service.BuildQuery(new("sebessegmeres", county, Filters: [new("helyszin", "uttipus", "eq",
    JsonSerializer.SerializeToElement("Autópálya' OR 1=1 --")), new("fact", "gyorshajtas", "eq", JsonSerializer.SerializeToElement(true))]));
Check(filtered.Parameters?.Count == 2 && !filtered.Sql.Contains("Autópálya")
    && filtered.Sql.Contains("h.Uttipus = @Filter0") && filtered.Sql.Contains("@Filter1"), "Filters are parameterised before aggregation");
Check(filtered.Sql.Split("INNER JOIN dbo.DimHelyszin").Length == 2, "Filter joins deduplicated");
Reject(new("sebessegmeres", county, FilterLogic: "OR 1=1 --"), "Raw filter logic rejected even without filters");
Reject(new("sebessegmeres", county, FilterLogic: null!), "Null filter logic rejected");
Reject(new("sebessegmeres", county, FilterGroupLogic: new() { ["x"] = "or 1=1" }), "Raw group logic rejected");
Reject(new("sebessegmeres", county, Filters: [new("fact", "mertSebesseg", "lt", JsonSerializer.SerializeToElement(100), "x")]), "Filter assigned to wrong group rejected");
var orRange = service.BuildQuery(new("sebessegmeres", county, FilterLogic: "OR", Filters: [
    new("fact", "mertSebesseg", "between", JsonSerializer.SerializeToElement(new { from = 90, to = 100 })),
    new("fact", "gyorshajtas", "eq", JsonSerializer.SerializeToElement(true))]));
Check(orRange.Sql.Contains("(f.MertSebesseg >= @Filter0 AND f.MertSebesseg <= @Filter1) OR (CAST(f.Gyorshajtas AS bigint) = @Filter2)"),
    "OR logic normalised and ranges kept together");
foreach (var op in new[] { "eq", "lt", "gt" })
    Check(service.BuildQuery(new("sebessegmeres", county, Filters: [new("fact", "mertSebesseg", op,
        JsonSerializer.SerializeToElement(90))])).Parameters?.Count == 1, "Numeric filter " + op);
var range = service.BuildQuery(new("sebessegmeres", county, Filters: [new("fact", "meresDatuma", "between",
    JsonSerializer.SerializeToElement(new { from = "2024-01-01", to = "2024-12-31" }))]));
Check(range.Sql.Contains("CAST(f.MeresDatuma AS date) <= @Filter1"), "Date range includes full last day");
Reject(new("sebessegmeres", county, Filters: [new("fact", "mertSebesseg", "between",
    JsonSerializer.SerializeToElement(new { from = 100, to = 50 }))]), "Reversed range rejected");
Reject(new("sebessegmeres", county, Filters: [new("helyszin", "varmegye", "contains",
    JsonSerializer.SerializeToElement("Pest"))]), "Substring chart filtering rejected");
Reject(new("sebessegmeres", county, Filters: [new("fact", "unknown", "eq", JsonSerializer.SerializeToElement(1))]), "Unknown filter field rejected");
Reject(new("sebessegmeres", county, Filters: [new("fact", "gyorshajtas", "eq", JsonSerializer.SerializeToElement("true"))]), "Wrong filter type rejected");
Reject(new("sebessegmeres", county, Filters: [new("jarmu", "marka", "eq", JsonSerializer.SerializeToElement("A"))]), "Unselected filter table rejected");
Check(service.BuildQuery(new("dronmeres", drone, vehicle, Filters: [new("jarmu", "rendszam", "eq", JsonSerializer.SerializeToElement("ABC1234"))]))
    .Sql.Contains("SELECT DISTINCT"), "Bridge filtering preserves measurement/group deduplication");
Check(service.GetSchema().Count == 2 && service.GetSchema().All(f =>
    f.Measures.Any(m => m.Id == "meresekSzama") && f.Measures.All(m =>
        m.AllowedAggregations.Contains(m.DefaultAggregation))), "Metadata and default aggregations");

if (!args.Contains("--database")) return;
await CartesianVerification.VerifyDatabaseAsync(service, configuration);
await MapVerification.VerifyDatabaseAsync(service, configuration);
await using var connection = new SqlConnection(configuration.GetConnectionString("DefaultConnection"));
await connection.OpenAsync();
async Task<List<QueryRowDto>> Read(string sql)
{
    await using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
    await using var reader = await command.ExecuteReaderAsync();
    var rows = new List<QueryRowDto>();
    while (await reader.ReadAsync()) rows.Add(new(
        reader.IsDBNull(0) ? null : reader.GetValue(0),
        reader.IsDBNull(1) ? null : reader.GetValue(1),
        reader.IsDBNull(2) ? null : Convert.ToDecimal(reader.GetValue(2))));
    return rows;
}
foreach (var test in cases)
{
    var actual = await service.ExecuteQueryAsync(test.Request);
    var expected = await Read(test.Baseline);
    Check(actual.Rows.SequenceEqual(expected), test.Name + $" database comparison ({actual.Rows.Count} groups)");
}
var pieResult = await service.ExecuteQueryAsync(pie);
var barResult = await service.ExecuteQueryAsync(pie with { ChartType = "bar" });
Check(pieResult.ChartType == "pie" && pieResult.YAxis is null && pieResult.Rows.SequenceEqual(barResult.Rows),
    $"Pie database aggregation matches bar ({pieResult.Rows.Count} groups)");

const string fixture = """
    DECLARE @Facts TABLE (DronMeresID bigint, DronID int, HelyszinMereteM2 int, ErintettJarmuvekSzama int);
    DECLARE @Drones TABLE (DronID int, ForrasDronID int);
    DECLARE @Bridge TABLE (DronMeresID bigint, JarmuID int);
    DECLARE @Vehicles TABLE (JarmuID int, Marka nvarchar(50));
    INSERT @Facts VALUES (1,1,100,2), (2,1,200,1), (3,1,100,2);
    INSERT @Drones VALUES (1,42), (2,99);
    INSERT @Bridge VALUES (1,1), (1,2), (2,1), (3,1);
    INSERT @Vehicles VALUES (1,N'A'), (2,N'A'), (3,N'Unused');
    """;
foreach (var (measure, aggregation, expected) in new[] {
    ("meresekSzama", "count", 3m), ("helyszinMerete", "avg", 133.333333m),
    ("erintettJarmuvekSzama", "sum", 5m) })
{
    var plan = service.BuildQuery(new("dronmeres", drone, vehicle, new(measure, aggregation)));
    var sql = plan.Sql.Replace("dbo.FactDronMeres", "@Facts")
        .Replace("dbo.DimDron", "@Drones").Replace("dbo.BridgeDronMeresJarmu", "@Bridge")
        .Replace("dbo.DimJarmu", "@Vehicles");
    var rows = await Read(fixture + ";" + sql);
    Check(rows.Count == 1 && rows[0].Value == expected, "Bridge fixture " + aggregation + "; unused dimensions excluded");
}
