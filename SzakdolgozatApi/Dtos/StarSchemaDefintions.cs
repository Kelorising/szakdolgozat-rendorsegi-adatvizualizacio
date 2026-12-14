public sealed record ColumnDefinition(
    string Id,
    string DisplayName,
    string DataType,
    string SqlExpression
);

public sealed record DimensionDefinition(
    string Id,
    string DisplayName,
    string JoinSql,
    Dictionary<string, ColumnDefinition> Columns,
    bool IsMultiValued = false
);

public sealed record FactDefinition(
    string Id,
    string DisplayName,
    string TableName,
    Dictionary<string, DimensionDefinition> Dimensions,
    string PrimaryKeyExpression,
    Dictionary<string, MeasureDefinition> Measures,
    GeographyDefinition? Geography = null
);
public sealed record MeasureDefinition(string Id, string DisplayName, string DataType,
    string SqlExpression, string[] AllowedAggregations, string DefaultAggregation);

public sealed record GeographyDefinition(string Latitude, string Longitude, string JoinSql,
    string County, string Settlement, string FilterDimensionId = "helyszin");
