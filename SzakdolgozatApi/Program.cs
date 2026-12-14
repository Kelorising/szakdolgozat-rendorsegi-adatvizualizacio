using Microsoft.Data.SqlClient;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<StarSchemaService>();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy
            .WithOrigins("http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(new
    {
        error = "A kérés feldolgozása nem sikerült. Próbáld újra később."
    });
}));
app.UseCors("Frontend");

app.MapGet("/api/schema", (
    StarSchemaService starSchemaService) =>
{
    return Results.Ok(
        starSchemaService.GetSchema());
});

app.MapPost("/api/query", async (
    StarQueryRequestDto request,
    StarSchemaService starSchemaService) =>
{
    return Results.Ok(await starSchemaService.ExecuteQueryAsync(request));
});

app.MapGet("/api/filter-values", async (string factId, string dimensionId, string columnId,
    string? search, StarSchemaService service) =>
{
    return Results.Ok(await service.GetFilterValuesAsync(factId, dimensionId, columnId, search));
});

app.MapGet("/api/statisztikak/meresek-szama", async (
    IConfiguration configuration) =>
{
    string? connectionString =
        configuration.GetConnectionString("DefaultConnection");

    await using var connection =
        new SqlConnection(connectionString);

    await connection.OpenAsync();

    const string sql =
        "SELECT COUNT_BIG(*) FROM dbo.FactSebessegmeres";

    await using var command =
        new SqlCommand(sql, connection);

    long darabszam = Convert.ToInt64(
        await command.ExecuteScalarAsync());

    return Results.Ok(new
    {
        meresekSzama = darabszam
    });
});

app.MapGet("/api/statisztikak/varmegyek", async (
    IConfiguration configuration,
    string? varmegye,
    DateOnly? kezdet,
    DateOnly? veg,
    string? forras) =>
{

    if (kezdet.HasValue && veg.HasValue &&
        kezdet.Value > veg.Value)
    {
        throw new ArgumentException("Fordított dátumtartomány.");
    }

    string? connectionString =
        configuration.GetConnectionString("DefaultConnection");

    await using var connection =
        new SqlConnection(connectionString);

    await connection.OpenAsync();

    const string sql = """
        SELECT
            h.Varmegye,
            COUNT_BIG(*) AS MeresekSzama
        FROM dbo.FactSebessegmeres AS f
        INNER JOIN dbo.DimHelyszin AS h
            ON f.HelyszinID = h.HelyszinID
        WHERE
            (@Varmegye IS NULL OR h.Varmegye = @Varmegye)
            AND (@Kezdet IS NULL OR f.MeresDatuma >= @Kezdet)
            AND (@Veg IS NULL OR f.MeresDatuma < DATEADD(DAY, 1, @Veg))
            AND (@Forras IS NULL OR f.ForrasTipus = @Forras)
        GROUP BY h.Varmegye
        ORDER BY MeresekSzama DESC;
        """;

    await using var command =
        new SqlCommand(sql, connection);

    command.Parameters.Add("@Varmegye",
        System.Data.SqlDbType.NVarChar, 100).Value =
        string.IsNullOrWhiteSpace(varmegye)
            ? DBNull.Value
            : varmegye;

    command.Parameters.Add("@Forras",
        System.Data.SqlDbType.VarChar, 50).Value =
        string.IsNullOrWhiteSpace(forras)
            ? DBNull.Value
            : forras;

    command.Parameters.Add("@Kezdet",
        System.Data.SqlDbType.DateTime2).Value =
        kezdet.HasValue
            ? kezdet.Value.ToDateTime(TimeOnly.MinValue)
            : DBNull.Value;

    command.Parameters.Add("@Veg",
        System.Data.SqlDbType.DateTime2).Value =
        veg.HasValue
            ? veg.Value.ToDateTime(TimeOnly.MinValue)
            : DBNull.Value;

    var eredmenyek = new List<object>();

    await using var reader =
        await command.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        eredmenyek.Add(new
        {
            varmegye = reader.IsDBNull(0)
                ? "Ismeretlen"
                : reader.GetString(0),

            meresekSzama = reader.GetInt64(1)
        });
    }

    return Results.Ok(eredmenyek);
});

app.Run();

