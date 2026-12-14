public sealed record DimensionColumnDto(
    string Id,
    string DisplayName,
    string DataType,
    string[]? FilterOperators = null
);

public sealed record DimensionDto(
    string Id,
    string DisplayName,
    List<DimensionColumnDto> Columns,
    bool IsMultiValued = false
);

public sealed record FactDto(
    string Id,
    string DisplayName,
    List<DimensionDto> Dimensions,
    List<MeasureDto> Measures,
    List<MapLevelDto>? MapLevels = null,
    List<DimensionColumnDto>? FilterFields = null,
    string? MapFilterDimensionId = null
);

public sealed record ColumnSelectionDto(
    string DimensionId,
    string ColumnId
);

public sealed record StarQueryRequestDto(
    string FactId,
    ColumnSelectionDto? XAxis = null,
    ColumnSelectionDto? YAxis = null,
    MeasureSelectionDto? Measure = null,
    List<QueryFilterDto>? Filters = null,
    string ChartType = "bar",
    MapSelectionDto? Map = null,
    string FilterLogic = "and",
    Dictionary<string, string>? FilterGroupLogic = null,
    ScatterSelectionDto? Scatter = null
);

public sealed record QueryColumnDto(
    string DimensionId,
    string DimensionDisplayName,
    string ColumnId,
    string DisplayName,
    string DataType
);

public sealed record QueryRowDto(
    object? X,
    object? Y,
    decimal? Value,
    object? Group = null
);

public sealed record StarQueryResultDto(
    string FactId,
    string FactDisplayName,
    QueryColumnDto? XAxis,
    QueryColumnDto? YAxis,
    QueryMeasureDto Measure,
    List<QueryRowDto> Rows,
    string ChartType = "bar",
    MapResultDto? Map = null,
    ScatterResultMetadataDto? Scatter = null
);
public sealed record MeasureDto(string Id, string DisplayName, string DataType,
    string[] AllowedAggregations, string DefaultAggregation);
public sealed record MeasureSelectionDto(string MeasureId, string? Aggregation = null);
public sealed record ScatterSelectionDto(string? XColumnId = null, string? YColumnId = null,
    MeasureSelectionDto? XMeasure = null, MeasureSelectionDto? YMeasure = null);
public sealed record ScatterResultMetadataDto(QueryColumnDto GroupBy, QueryMeasureDto XMeasure, QueryMeasureDto YMeasure);
public sealed record QueryMeasureDto(string Id, string DisplayName, string DataType, string Aggregation);

public sealed record QueryFilterDto(string DimensionId, string ColumnId, string Operator,
    System.Text.Json.JsonElement Value, string? Group = null);

public sealed record MapLevelDto(string Id, string DisplayName, string? ParentId, string GeometryType);
public sealed record MapSelectionDto(string LevelId = "county", string? County = null, string? Settlement = null);
public sealed record MapRowDto(string? County, string? Settlement, decimal? Latitude, decimal? Longitude,
    decimal? Value, long MeasurementCount);
public sealed record MapResultDto(string LevelId, string? County, string? Settlement, List<MapRowDto> Rows,
    long TotalMeasurements, long ExcludedMeasurements, long WithoutCoordinates);
