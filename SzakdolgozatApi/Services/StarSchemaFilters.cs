using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.SqlClient;

public sealed partial class StarSchemaService
{
    private static string[] FilterOperators(string type) => type switch
    {
        "string" or "boolean" => ["eq"],
        "number" => ["eq", "lt", "gt", "between"],
        "date" => ["between"],
        _ => []
    };

    private static Dictionary<string, ColumnDefinition> FactFilterFields(FactDefinition fact)
    {
        var fields = new Dictionary<string, ColumnDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["meresDatuma"] = new("meresDatuma", "Mérés dátuma", "date", "f.MeresDatuma")
        };
        foreach (var measure in fact.Measures.Values.Where(m => m.Id != "meresekSzama"))
        {
            var flag = measure.AllowedAggregations.SequenceEqual(new[] { "sum" });
            fields.Add(measure.Id, new(measure.Id,
                measure.Id switch {
                    "gyorshajtas" => "Gyorshajtás", "ovSzabalytalansag" => "Övszabálytalanság",
                    "pirosLampaSzabalytalansag" => "Piroslámpa-szabálytalanság",
                    "buszsavSzabalytalansag" => "Buszsáv-szabálytalanság",
                    "forgalommalSzemben" => "Forgalommal szemben haladás", _ => measure.DisplayName },
                flag ? "boolean" : "number", measure.SqlExpression));
        }
        if (fact.Id == "sebessegmeres")
        {
            fields.Add("forrasTipus", new("forrasTipus", "Mérőeszköz típusa", "string", "f.ForrasTipus"));
            fields.Add("meresiIrany", new("meresiIrany", "Mérési irány", "string", "f.MeresiIrany"));
            fields.Add("tavolsagKm", new("tavolsagKm", "Távolság (km)", "number", "f.TavolsagKm"));
        }
        return fields;
    }

    private static ColumnDefinition ResolveFilterField(FactDefinition fact, string dimensionId, string columnId)
    {
        var fields = dimensionId == "fact" ? FactFilterFields(fact)
            : fact.Dimensions[dimensionId].Columns;
        return fields[columnId];
    }

    private static (string Where, List<SqlParameter> Parameters) CompileFilters(
        StarQueryRequestDto request, FactDefinition fact, List<string> joins)
    {
        static string Connector(string? logic) => logic?.ToLowerInvariant() switch
        {
            "and" => " AND ", "or" => " OR ",
            _ => throw new ArgumentException("Ismeretlen szűrési kapcsolat. Engedélyezett: and, or.")
        };
        var defaultConnector = Connector(request.FilterLogic);
        var connectors = new Dictionary<string, string> {
            ["x"] = request.FilterGroupLogic?.TryGetValue("x", out var xLogic) == true ? Connector(xLogic) : defaultConnector,
            ["y"] = request.FilterGroupLogic?.TryGetValue("y", out var yLogic) == true ? Connector(yLogic) : defaultConnector,
        };
        if (request.Filters is null || request.Filters.Count == 0) return ("", []);
        if (request.Filters.Count > 20) throw new ArgumentException("Legfeljebb 20 szűrés adható meg.");
        var clauses = new Dictionary<string, List<string>> { ["x"] = [], ["y"] = [] };
        var parameters = new List<SqlParameter>();
        foreach (var filter in request.Filters)
        {
            var field = ResolveFilterField(fact, filter.DimensionId, filter.ColumnId);
            var isMap = string.Equals(request.ChartType, "map", StringComparison.OrdinalIgnoreCase);
            var isScatter = string.Equals(request.ChartType, "scatter", StringComparison.OrdinalIgnoreCase);
            var rawScatter = isScatter && request.Scatter?.XMeasure is null && request.Scatter?.YMeasure is null;
            var belongsToX = rawScatter ? filter.DimensionId == "fact" : isMap
                ? string.Equals(filter.DimensionId, fact.Geography?.FilterDimensionId, StringComparison.OrdinalIgnoreCase)
                : string.Equals(filter.DimensionId, request.XAxis?.DimensionId, StringComparison.OrdinalIgnoreCase);
            var belongsToY = request.YAxis is null ? filter.DimensionId == "fact"
                : string.Equals(filter.DimensionId, request.YAxis.DimensionId, StringComparison.OrdinalIgnoreCase);

            var group = filter.Group ?? (belongsToX ? "x" : "y");
            if (group is not ("x" or "y") || (group == "x" ? !belongsToX : !belongsToY))
                throw new ArgumentException("A szűrőmező nem tartozik a megadott szűrőcsoporthoz.");
            var groupClauses = clauses[group];
            if (!FilterOperators(field.DataType).Contains(filter.Operator))
                throw new ArgumentException("A szűrési művelet nem engedélyezett ehhez a mezőhöz.");

            if (filter.DimensionId != "fact" && !isMap)
            {
                var join = fact.Dimensions[filter.DimensionId].JoinSql;
                if (!joins.Contains(join)) joins.Add(join);
            }
            string Parameter(JsonElement value)
            {
                var name = "@Filter" + parameters.Count;
                SqlParameter parameter;
                switch (field.DataType)
                {
                    case "string":
                        parameter = new(name, SqlDbType.NVarChar, -1) { Value = value.GetString()! };
                        break;
                    case "boolean":
                        parameter = new(name, SqlDbType.Bit) { Value = value.GetBoolean() };
                        break;
                    case "number":
                        var number = value.GetDecimal();

                        if (number <= -10000000000000000000000m || number >= 10000000000000000000000m
                            || decimal.Round(number, 6) != number)
                            throw new ArgumentException("Érvénytelen szám; legfeljebb 6 tizedesjegy adható meg.");
                        parameter = new(name, SqlDbType.Decimal) { Precision = 28, Scale = 6, Value = number };
                        break;
                    case "date":
                        var date = DateOnly.ParseExact(value.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
                        parameter = new(name, SqlDbType.Date) { Value = date.ToDateTime(TimeOnly.MinValue) };
                        break;
                    default: throw new ArgumentException("Nem szűrhető adattípus.");
                }
                parameters.Add(parameter);
                return name;
            }
            if (filter.Operator == "between")
            {
                var hasFrom = filter.Value.TryGetProperty("from", out var from) && from.ValueKind != JsonValueKind.Null;
                var hasTo = filter.Value.TryGetProperty("to", out var to) && to.ValueKind != JsonValueKind.Null;
                if (!hasFrom && !hasTo) throw new ArgumentException("Legalább egy tartományhatár szükséges.");
                var first = parameters.Count;
                var bounds = new List<string>();
                if (hasFrom) bounds.Add($"{field.SqlExpression} >= {Parameter(from)}");
                if (hasTo)
                {
                    var upper = Parameter(to);

                    bounds.Add(field.DataType == "date"
                        ? $"CAST({field.SqlExpression} AS date) <= {upper}"
                        : $"{field.SqlExpression} <= {upper}");
                }
                if (hasFrom && hasTo && ((IComparable)parameters[first].Value).CompareTo(parameters[first + 1].Value) > 0)
                    throw new ArgumentException("A tartomány kezdete nem lehet nagyobb a végénél.");
                groupClauses.Add(string.Join(" AND ", bounds));
            }
            else
            {
                var op = filter.Operator switch { "eq" => "=", "lt" => "<", "gt" => ">", _ => throw new ArgumentException("Ismeretlen művelet.") };
                groupClauses.Add($"{field.SqlExpression} {op} {Parameter(filter.Value)}");
            }
        }
        var groups = clauses.Where(pair => pair.Value.Count > 0).Select(pair =>
            "(" + string.Join(connectors[pair.Key], pair.Value.Select(clause => "(" + clause + ")")) + ")");
        return ("WHERE (" + string.Join(" AND ", groups) + ")", parameters);
    }

    public async Task<object> GetFilterValuesAsync(string factId, string dimensionId, string columnId, string? search)
    {
        var fact = StarSchemaRegistry.Facts[factId];
        var field = ResolveFilterField(fact, dimensionId, columnId);
        if (field.DataType != "string") throw new ArgumentException("Csak szöveges mezőhöz kérhetők ajánlatok.");
        var join = dimensionId == "fact" ? "" : fact.Dimensions[dimensionId].JoinSql;
        var sql = $"""
            SELECT DISTINCT TOP (51) {field.SqlExpression} AS Value
            FROM {fact.TableName} AS f
            {join}
            WHERE {field.SqlExpression} IS NOT NULL AND {field.SqlExpression} LIKE @Search ESCAPE '~'
            ORDER BY Value;
            """;
        var escaped = (search ?? "").Replace("~", "~~").Replace("%", "~%").Replace("_", "~_").Replace("[", "~[");
        await using var connection = new SqlConnection(configuration.GetConnectionString("DefaultConnection"));
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Search", SqlDbType.NVarChar, -1).Value = "%" + escaped + "%";
        var values = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) values.Add(reader.GetString(0));
        return new { values = values.Take(50), hasMore = values.Count > 50 };
    }
}
