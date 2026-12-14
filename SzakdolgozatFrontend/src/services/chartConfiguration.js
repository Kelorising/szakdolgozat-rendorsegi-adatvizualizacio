import { filterScope } from "./filterConfiguration.js";
import { getQueryChartType } from "../config/chartTypes.js";
import { createRadarAxes } from "./radarService.js";
import { lineDimensions, createScatterSelection } from "./cartesianConfiguration.js";

const firstAxis = (dimension) => ({
  dimensionId: dimension?.id ?? "",
  columnId: dimension?.columns[0]?.id ?? "",
});

export function createConfig(fact, chartType = "bar") {
  const isPie = getQueryChartType(chartType) === "pie";
  const dimensions = chartType === "line" ? lineDimensions(fact)
    : fact?.dimensions.filter((dimension) => !isPie || !dimension.isMultiValued) ?? [];
  const measure = isPie
    ? fact?.measures.find((item) => item.allowedAggregations.includes("count"))
    : fact?.measures[0];
  return {
    chartType,
    radarAxes: createRadarAxes(fact),
    scatter: createScatterSelection(fact),
    filters: [],
    filterLogic: "and",
    filterGroupLogic: { x: "and", y: "and" },
    appearance: { barPaletteId: "blue", mapPaletteId: "blue", barColorMode: "single" },
    map: { levelId: fact?.mapLevels?.[0]?.id ?? "county", county: null, settlement: null },
    factId: fact?.id ?? "",
    xAxis: firstAxis(dimensions[0]),
    ySource: "measure",
    yAxis: firstAxis(dimensions[0]),
    measure: {
      measureId: measure?.id ?? "",
      aggregation: isPie ? "count" : measure?.defaultAggregation ?? "",
    },
  };
}

export function changeConfig(config, schema, field, value) {
  if (["barPaletteId", "mapPaletteId", "barColorMode"].includes(field)) {
    return { ...config, appearance: { ...config.appearance, [field]: value } };
  }
  const fact = schema.find((item) => item.id === config.factId);
  if (field === "ySource") return { ...config, ySource: value, filters: (config.filters ?? []).filter(item => item.side !== "y") };
  if (field === "factId") return createConfig(schema.find((item) => item.id === value), config.chartType ?? "bar");
  if (field === "mapLevel") {
    return { ...config, map: { levelId: value,
      county: value === "county" ? null : config.map?.county ?? null,
      settlement: value === "point" ? config.map?.settlement ?? null : null } };
  }
  if (field === "chartType") {
    const retainFilters = next => ({ ...next, filters: (config.filters ?? []).filter(filter => {
      const scope = filterScope(next, fact, filter.side);
      return filter.dimensionId === scope.dimensionId && scope.fields.some(item => item.id === filter.columnId);
    }) });
    if (value === "map") {
      const defaults = createConfig(fact, "map");
      return retainFilters({ ...config, chartType: "map", ySource: "measure", map: defaults.map,
        measure: config.ySource === "dimension" ? defaults.measure : config.measure });
    }
    if (value === "radar") return retainFilters({ ...config, chartType: value, ySource: "measure",
      radarAxes: config.radarAxes?.length ? config.radarAxes : createRadarAxes(fact) });
    if (value === "scatter") return retainFilters({ ...config, chartType: value, ySource: "measure",
      scatter: config.scatter ?? createScatterSelection(fact) });
    if (value === "line") {
      const dimensions = lineDimensions(fact);
      const dimension = dimensions.find(item => item.id === config.xAxis.dimensionId);
      const xAxis = dimension?.columns.some(column => column.id === config.xAxis.columnId)
        ? config.xAxis : firstAxis(dimension ?? dimensions[0]);
      return retainFilters({ ...config, chartType: value, xAxis });
    }
    if (getQueryChartType(value) !== "pie") return retainFilters({ ...config, chartType: value });
    const defaults = createConfig(fact, "pie");
    const dimension = fact.dimensions.find((item) => item.id === config.xAxis.dimensionId);
    return retainFilters({
      ...config, chartType: value, ySource: "measure", measure: defaults.measure,
      xAxis: dimension && !dimension.isMultiValued ? config.xAxis : defaults.xAxis,
    });
  }
  if (field === "xDimension" || field === "yDimension") {
    const axis = field === "xDimension" ? "xAxis" : "yAxis";
    const side = axis === "xAxis" ? "x" : "y";
    const dimensions = axis === "xAxis" && config.chartType === "line" ? lineDimensions(fact) : fact.dimensions;
    return { ...config, [axis]: firstAxis(dimensions.find((item) => item.id === value)),
      filters: (config.filters ?? []).filter(item => item.side !== side) };
  }
  if (field === "xColumn" || field === "yColumn") {
    const axis = field === "xColumn" ? "xAxis" : "yAxis";
    return { ...config, [axis]: { ...config[axis], columnId: value } };
  }
  if (field === "measureId") {
    const measure = fact.measures.find((item) => item.id === value);
    return { ...config, measure: { measureId: measure.id, aggregation: measure.defaultAggregation } };
  }
  if (field === "aggregation") {
    return { ...config, measure: { ...config.measure, aggregation: value } };
  }
  if (field === "scatterX" || field === "scatterY") {
    const measure = fact.measures.find(item => item.id === value);
    return { ...config, scatter: { ...config.scatter, [field === "scatterX" ? "xMeasure" : "yMeasure"]:
      { measureId: measure.id, aggregation: measure.defaultAggregation } } };
  }
  if (field === "scatterXAggregation" || field === "scatterYAggregation") {
    const axis = field === "scatterXAggregation" ? "xMeasure" : "yMeasure";
    return { ...config, scatter: { ...config.scatter, [axis]: { ...config.scatter[axis], aggregation: value } } };
  }
  return { ...config, [field]: value };
}
