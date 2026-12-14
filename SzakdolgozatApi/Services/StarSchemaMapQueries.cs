using System.Data;
using Microsoft.Data.SqlClient;

public sealed record MapQueryPlan(MapSelectionDto Selection, List<SqlParameter> Parameters);

public sealed partial class StarSchemaService
{
    private const int MaximumMapGroups = 20000;
    private static readonly MapLevelDto[] MapLevels = [
        new("county", "Vármegye – területi színezés", null, "region"),
        new("settlement", "Település – összesített jelölők", "county", "point"),
        new("point", "Mérési pont – azonos koordináták együtt", "settlement", "point")
    ];

    private static StarQueryPlan BuildMapQuery(StarQueryRequestDto request, FactDefinition fact)
    {
        var geography = fact.Geography ?? throw new ArgumentException("Ehhez az adatforráshoz nincs térképes helyadat.");
        if (request.XAxis is not null || request.YAxis is not null)
            throw new ArgumentException("A térkép csoportosítását a map.levelId adja meg, tengelyek helyett.");
        var selection = request.Map ?? new MapSelectionDto();
        if (!MapLevels.Any(level => level.Id == selection.LevelId))
            throw new ArgumentException("Ismeretlen térképes szint.");
        if (selection.Settlement is not null && (selection.County is null || selection.LevelId != "point"))
            throw new ArgumentException("Települési szűkítéshez vármegye és mérési pont szint szükséges.");
        var (measure, aggregation) = ResolveMeasure(fact, request.Measure);
        var filters = CompileFilters(request, fact, []);
        var valid = $"{geography.Latitude} BETWEEN -90 AND 90 AND {geography.Longitude} BETWEEN -180 AND 180 AND NOT ({geography.Latitude} = 0 AND {geography.Longitude} = 0)";
        var county = selection.LevelId == "county";
        var settlement = selection.LevelId == "settlement";
        var grouping = county ? "County" : settlement ? "County, Settlement" : "County, Settlement, Latitude, Longitude";
        var eligibility = county ? "County IS NOT NULL" : settlement
            ? "County IS NOT NULL AND Settlement IS NOT NULL" : "Latitude IS NOT NULL AND Longitude IS NOT NULL";

        var sql = $"""
            SET NOCOUNT ON;
            SELECT {measure.SqlExpression} AS MeasureValue,
                NULLIF(LTRIM(RTRIM({geography.County})), N'') AS County,
                NULLIF(LTRIM(RTRIM({geography.Settlement})), N'') AS Settlement,
                CASE WHEN {valid} THEN {geography.Latitude} END AS Latitude,
                CASE WHEN {valid} THEN {geography.Longitude} END AS Longitude
            INTO #MapMeasurements
            FROM {fact.TableName} AS f
            {geography.JoinSql}
            WHERE (@County IS NULL OR {geography.County} = @County)
              AND (@Settlement IS NULL OR {geography.Settlement} = @Settlement)
              {(filters.Where.Length == 0 ? "" : "AND (" + filters.Where[6..] + ")")};

            SELECT TOP ({MaximumMapGroups + 1}) County,
                {(county ? "CAST(NULL AS nvarchar(100))" : "Settlement")} AS Settlement,
                {(county ? "CAST(NULL AS decimal(18,7))" : settlement ? "AVG(CAST(Latitude AS decimal(18,7)))" : "Latitude")} AS Latitude,
                {(county ? "CAST(NULL AS decimal(18,7))" : settlement ? "AVG(CAST(Longitude AS decimal(18,7)))" : "Longitude")} AS Longitude,
                {AggregateSql(aggregation)} AS Value, COUNT_BIG(*) AS MeasurementCount
            FROM #MapMeasurements
            WHERE {eligibility}
            GROUP BY {grouping}
            {(settlement ? "HAVING COUNT_BIG(Latitude) > 0" : "")}
            ORDER BY {grouping};

            SELECT COUNT_BIG(*) AS TotalMeasurements,
                COUNT_BIG(CASE WHEN Latitude IS NULL THEN 1 END) AS WithoutCoordinates
            FROM #MapMeasurements;
            DROP TABLE #MapMeasurements;
            """;
        return new(sql, fact, null, null,
            new(measure.Id, measure.DisplayName, measure.DataType, aggregation), "map",
            new(selection, [
                new("@County", SqlDbType.NVarChar, -1) { Value = (object?)selection.County ?? DBNull.Value },
                new("@Settlement", SqlDbType.NVarChar, -1) { Value = (object?)selection.Settlement ?? DBNull.Value }
            ]), Parameters: filters.Parameters);
    }

    private static async Task<StarQueryResultDto> ReadMapResultAsync(StarQueryPlan plan, SqlDataReader reader)
    {
        var rows = new List<MapRowDto>();
        while (await reader.ReadAsync())
            rows.Add(new(reader.IsDBNull(0) ? null : reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetDecimal(2),
                reader.IsDBNull(3) ? null : reader.GetDecimal(3),
                reader.IsDBNull(4) ? null : Convert.ToDecimal(reader.GetValue(4)), reader.GetInt64(5)));
        if (rows.Count > MaximumMapGroups)
            throw new ArgumentException("Túl sok térképes csoport. Válassz magasabb szintet vagy szűkíts vármegyére/településre.");
        await reader.NextResultAsync();
        await reader.ReadAsync();
        var total = reader.GetInt64(0);
        var missing = reader.GetInt64(1);
        var selection = plan.Geography!.Selection;
        return new(plan.Fact.Id, plan.Fact.DisplayName, null, null, plan.Measure, [], "map",
            new(selection.LevelId, selection.County, selection.Settlement, rows,
                total, total - rows.Sum(row => row.MeasurementCount), missing));
    }
}
