public sealed partial class StarSchemaService
{
    private const int MaximumScatterPoints = 20000;

    private static StarQueryPlan BuildScatterQuery(StarQueryRequestDto request, FactDefinition fact)
    {
        if (request.Scatter?.XMeasure is not null || request.Scatter?.YMeasure is not null)
            return BuildGroupedScatterQuery(request, fact);
        if (request.XAxis is not null || request.YAxis is not null || request.Map is not null || request.Measure is not null)
            throw new ArgumentException("A pontdiagram két számszerű mérési mezőt használ, csoportosítás és aggregáció nélkül.");
        var selection = request.Scatter ?? throw new ArgumentException("Hiányzó pontdiagram-tengelyek.");
        var x = ResolveFilterField(fact, "fact", selection.XColumnId!);
        var y = ResolveFilterField(fact, "fact", selection.YColumnId!);
        if (x.DataType != "number" || y.DataType != "number")
            throw new ArgumentException("A pontdiagram mindkét tengelyének számszerű mező szükséges.");
        var filters = CompileFilters(request, fact, []);

        var sql = $"""
            SELECT TOP ({MaximumScatterPoints + 1}) {x.SqlExpression} AS XValue,
                {y.SqlExpression} AS YValue, COUNT_BIG(*) AS Value
            FROM {fact.TableName} AS f
            {(filters.Where.Length == 0 ? "WHERE 1 = 1" : filters.Where)}
                AND {x.SqlExpression} IS NOT NULL AND {y.SqlExpression} IS NOT NULL
            GROUP BY {x.SqlExpression}, {y.SqlExpression}
            ORDER BY XValue, YValue;
            """;
        return new(sql, fact, new("fact", fact.DisplayName, x.Id, x.DisplayName, x.DataType),
            new("fact", fact.DisplayName, y.Id, y.DisplayName, y.DataType),
            new("meresekSzama", "Mérések száma az adott pontban", "number", "count"), "scatter", Parameters: filters.Parameters);
    }

    private static StarQueryPlan BuildGroupedScatterQuery(StarQueryRequestDto request, FactDefinition fact)
    {
        if (request.YAxis is not null || request.Map is not null || request.Measure is not null)
            throw new ArgumentException("Az összesített pontdiagram egy csoportosítást és két aggregált mérőszámot használ.");
        var selection = request.Scatter!;
        if (selection.XColumnId is not null || selection.YColumnId is not null || selection.XMeasure is null || selection.YMeasure is null)
            throw new ArgumentException("Mindkét pontdiagram-tengelyhez mérőszám és aggregáció szükséges.");
        var group = request.XAxis!;
        var dimension = fact.Dimensions[group.DimensionId];
        var column = dimension.Columns[group.ColumnId];
        var (xMeasure, xAggregation) = ResolveMeasure(fact, selection.XMeasure);
        var (yMeasure, yAggregation) = ResolveMeasure(fact, selection.YMeasure);
        var joins = new List<string> { dimension.JoinSql };
        var filters = CompileFilters(request, fact, joins);
        var xAggregate = AggregateSql(xAggregation).Replace("MeasureValue", "XMeasureValue");
        var yAggregate = AggregateSql(yAggregation).Replace("MeasureValue", "YMeasureValue");

        var sql = $"""
            WITH MeasurementGroups AS (
                SELECT DISTINCT {fact.PrimaryKeyExpression} AS FactKey,
                    {column.SqlExpression} AS GroupValue,
                    {xMeasure.SqlExpression} AS XMeasureValue, {yMeasure.SqlExpression} AS YMeasureValue
                FROM {fact.TableName} AS f
                {string.Join(Environment.NewLine, joins)}
                {filters.Where}
            ), Aggregates AS (
                SELECT GroupValue, {xAggregate} AS XValue, {yAggregate} AS YValue,
                    COUNT_BIG(*) AS MeasurementCount
                FROM MeasurementGroups GROUP BY GroupValue
            )
            SELECT TOP ({MaximumScatterPoints + 1}) XValue, YValue, MeasurementCount, GroupValue
            FROM Aggregates WHERE XValue IS NOT NULL AND YValue IS NOT NULL
            ORDER BY GroupValue;
            """;
        var x = new QueryMeasureDto(xMeasure.Id, xMeasure.DisplayName, xMeasure.DataType, xAggregation);
        var y = new QueryMeasureDto(yMeasure.Id, yMeasure.DisplayName, yMeasure.DataType, yAggregation);
        var grouping = new QueryColumnDto(dimension.Id, dimension.DisplayName, column.Id, column.DisplayName, column.DataType);
        return new(sql, fact, new("fact", fact.DisplayName, x.Id, x.DisplayName, x.DataType),
            new("fact", fact.DisplayName, y.Id, y.DisplayName, y.DataType),
            new("meresekSzama", "Mérések száma a csoportban", "number", "count"), "scatter",
            Parameters: filters.Parameters, ScatterMetadata: new(grouping, x, y));
    }
}
