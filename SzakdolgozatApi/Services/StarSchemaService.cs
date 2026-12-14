using Microsoft.Data.SqlClient;

public sealed record StarQueryPlan(string Sql, FactDefinition Fact, QueryColumnDto? XAxis,
    QueryColumnDto? YAxis, QueryMeasureDto Measure, string ChartType, MapQueryPlan? Geography = null,
    List<SqlParameter>? Parameters = null, ScatterResultMetadataDto? ScatterMetadata = null);

public sealed partial class StarSchemaService(IConfiguration configuration)
{
    public List<FactDto> GetSchema() => StarSchemaRegistry.Facts.Values.Select(f => new FactDto(
        f.Id, f.DisplayName,
        f.Dimensions.Values.Select(d => new DimensionDto(d.Id, d.DisplayName,
            d.Columns.Values.Select(c => new DimensionColumnDto(c.Id, c.DisplayName, c.DataType, FilterOperators(c.DataType))).ToList(),
            d.IsMultiValued)).ToList(),
        f.Measures.Values.Select(m => new MeasureDto(m.Id, m.DisplayName, m.DataType,
            m.AllowedAggregations, m.DefaultAggregation)).ToList(),
        f.Geography is null ? [] : MapLevels.ToList(),
        FactFilterFields(f).Values.Select(c => new DimensionColumnDto(c.Id, c.DisplayName, c.DataType, FilterOperators(c.DataType))).ToList(),
        f.Geography?.FilterDimensionId)).ToList();

    public StarQueryPlan BuildQuery(StarQueryRequestDto request)
    {
        var chartType = request.ChartType?.ToLowerInvariant();
        if (chartType is not ("bar" or "line" or "scatter" or "pie" or "map"))
            throw new ArgumentException("Ismeretlen diagramtípus. Engedélyezett: bar, line, scatter, pie, map.");
        if (chartType == "pie" && request.YAxis is not null)
            throw new ArgumentException("A kördiagram egyetlen dimenzió szerinti megoszlást támogat.");
        var fact = StarSchemaRegistry.Facts[request.FactId];
        if (chartType == "map") return BuildMapQuery(request, fact);
        if (chartType == "scatter") return BuildScatterQuery(request, fact);
        var joins = new List<string>();
        (ColumnDefinition Column, QueryColumnDto Metadata) Resolve(ColumnSelectionDto? selection)
        {
            var dimension = fact.Dimensions[selection!.DimensionId];
            var column = dimension.Columns[selection.ColumnId];
            if (chartType == "pie" && dimension.IsMultiValued)
                throw new ArgumentException("Ez a dimenzió egy mérést több csoportba sorolhat, ezért kördiagramhoz nem használható.");
            if (!joins.Contains(dimension.JoinSql)) joins.Add(dimension.JoinSql);
            return (column, new(dimension.Id, dimension.DisplayName, column.Id, column.DisplayName, column.DataType));
        }
        var x = Resolve(request.XAxis);
        if (chartType == "line" && x.Column.DataType is not ("number" or "date"))
            throw new ArgumentException("Vonaldiagramhoz szám- vagy dátumtengely szükséges.");
        (ColumnDefinition Column, QueryColumnDto Metadata)? y =
            request.YAxis is null ? null : Resolve(request.YAxis);
        var (measure, aggregation) = ResolveMeasure(fact, request.Measure);
        var filters = CompileFilters(request, fact, joins);
        if (chartType == "pie" && (measure.Id != "meresekSzama" || aggregation != "count"))
            throw new ArgumentException("A kördiagram jelenleg a mérések számának megoszlását támogatja (count).");

        var aggregateSql = AggregateSql(aggregation);
        var yExpression = y?.Column.SqlExpression ?? "CAST(NULL AS nvarchar(1))";
        var grouping = y is null ? "XValue" : "XValue, YValue";

        var sql = $"""
            WITH MeasurementGroups AS (
                SELECT DISTINCT {fact.PrimaryKeyExpression} AS FactKey,
                    {x.Column.SqlExpression} AS XValue,
                    {yExpression} AS YValue,
                    {measure.SqlExpression} AS MeasureValue
                FROM {fact.TableName} AS f
                {string.Join(Environment.NewLine, joins)}
                {filters.Where}
            )
            SELECT XValue, {(y is null ? "CAST(NULL AS nvarchar(1))" : "YValue")} AS YValue,
                {aggregateSql} AS Value
            FROM MeasurementGroups
            GROUP BY {grouping}
            ORDER BY {grouping};
            """;
        return new(sql, fact, x.Metadata, y?.Metadata,
            new(measure.Id, measure.DisplayName, measure.DataType, aggregation), chartType, Parameters: filters.Parameters);
    }

    private static (MeasureDefinition Measure, string Aggregation) ResolveMeasure(
        FactDefinition fact, MeasureSelectionDto? selection)
    {
        var measure = fact.Measures[selection?.MeasureId ?? "meresekSzama"];
        var aggregation = (selection?.Aggregation ?? measure.DefaultAggregation).ToLowerInvariant();
        if (!measure.AllowedAggregations.Contains(aggregation))
            throw new ArgumentException("A kiválasztott aggregáció nem engedélyezett ehhez a mérőszámhoz.");
        return (measure, aggregation);
    }

    private static string AggregateSql(string aggregation) => aggregation switch
        {
            "count" => "COUNT_BIG(*)",
            "avg" => "AVG(CAST(MeasureValue AS decimal(28, 6)))",
            "min" => "MIN(MeasureValue)",
            "max" => "MAX(MeasureValue)",
            "sum" => "SUM(CAST(MeasureValue AS decimal(28, 6)))",
            _ => throw new ArgumentException("Ismeretlen aggregáció.")
        };

    public async Task<StarQueryResultDto> ExecuteQueryAsync(StarQueryRequestDto request)
    {
        var plan = BuildQuery(request);
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(plan.Sql, connection);
        if (plan.Parameters is not null) command.Parameters.AddRange(plan.Parameters.ToArray());
        if (plan.Geography is not null) command.Parameters.AddRange(plan.Geography.Parameters.ToArray());
        await using var reader = await command.ExecuteReaderAsync();
        if (plan.Geography is not null) return await ReadMapResultAsync(plan, reader);
        var rows = new List<QueryRowDto>();
        while (await reader.ReadAsync())
        {
            rows.Add(new(reader.IsDBNull(0) ? null : reader.GetValue(0),
                reader.IsDBNull(1) ? null : reader.GetValue(1),
                reader.IsDBNull(2) ? null : Convert.ToDecimal(reader.GetValue(2)),
                plan.ScatterMetadata is null || reader.IsDBNull(3) ? null : reader.GetValue(3)));
            if (plan.ChartType == "scatter" && rows.Count > MaximumScatterPoints)
                throw new ArgumentException("Túl sok különböző pont. Szűkítsd a szűrésekkel a pontdiagram adatait.");
        }
        return new(plan.Fact.Id, plan.Fact.DisplayName, plan.XAxis, plan.YAxis, plan.Measure, rows, plan.ChartType,
            Scatter: plan.ScatterMetadata);
    }
}
