import httpClient from "../api/httpClient.js";
import { toRequestFilters } from "./filterConfiguration.js";
import { isFieldVisible } from "../config/fieldVisibility.js";
import { getQueryChartType } from "../config/chartTypes.js";
import { combineRadarResults } from "./radarService.js";

const named = (dto) => ({ id: dto.id, label: dto.displayName });
const column = (dto) => ({ ...named(dto), dataType: dto.dataType, filterOperators: dto.filterOperators ?? [] });
const axis = (dto) => dto ? {
  dimensionId: dto.dimensionId,
  columnId: dto.columnId,
  label: dto.displayName,
  dataType: dto.dataType,
} : null;

export function transformSchema(dtos) {
  return dtos.map((fact) => ({
    ...named(fact),
    filterFields: (fact.filterFields ?? []).filter(field => isFieldVisible("fact", field.id)).map(column),
    mapFilterDimensionId: fact.mapFilterDimensionId ?? null,
    dimensions: fact.dimensions.map((dimension) => ({
      ...named(dimension),
      isMultiValued: dimension.isMultiValued ?? false,
      columns: dimension.columns.filter(field => isFieldVisible(dimension.id, field.id)).map(column),
    })).filter(dimension => dimension.columns.length > 0),
    mapLevels: (fact.mapLevels ?? []).map((level) => ({ ...named(level), parentId: level.parentId, geometryType: level.geometryType })),
    measures: fact.measures.filter(measure => isFieldVisible("fact", measure.id)).map((measure) => ({
      ...column(measure),
      allowedAggregations: measure.allowedAggregations,
      defaultAggregation: measure.defaultAggregation,
    })),
  }));
}

export function transformQueryResult(dto) {
  return {
    chartType: dto.chartType ?? "bar",
    factId: dto.factId,
    factLabel: dto.factDisplayName,
    category: axis(dto.xAxis),
    series: axis(dto.yAxis),
    measure: { ...column(dto.measure), aggregation: dto.measure.aggregation },
    scatter: dto.scatter ? { groupBy: axis(dto.scatter.groupBy),
      xMeasure: { ...column(dto.scatter.xMeasure), aggregation: dto.scatter.xMeasure.aggregation },
      yMeasure: { ...column(dto.scatter.yMeasure), aggregation: dto.scatter.yMeasure.aggregation } } : null,
    geography: dto.map ? { level: dto.map.levelId, county: dto.map.county, settlement: dto.map.settlement,
      rows: dto.map.rows, totalMeasurements: dto.map.totalMeasurements,
      excludedMeasurements: dto.map.excludedMeasurements, withoutCoordinates: dto.map.withoutCoordinates } : null,
    rows: dto.rows.map((row) => ({
      category: row.x, series: row.y, value: row.value,
      ...(dto.scatter ? { group: row.group } : {}),
    })),
  };
}

async function getSchema(signal) {
  const { data } = await httpClient.get("/schema", { signal });
  return transformSchema(data);
}

async function executeQuery(config, signal) {
  if (config.chartType === "radar") return executeRadarQuery(config, signal);
  const { data } = await httpClient.post("/query", {
    chartType: getQueryChartType(config.chartType),
    factId: config.factId,
    filters: toRequestFilters(config),
    filterLogic: config.filterLogic ?? "and",
    filterGroupLogic: {
      x: config.filterGroupLogic?.x ?? config.filterLogic ?? "and",
      y: config.filterGroupLogic?.y ?? config.filterLogic ?? "and",
    },
    xAxis: config.chartType === "map" ? null : config.xAxis,
    scatter: config.chartType === "scatter" ? config.scatter : null,
    map: config.chartType === "map" ? config.map : null,
    yAxis: config.ySource === "dimension" ? config.yAxis : null,

    measure: config.chartType !== "scatter" && config.ySource === "measure" ? config.measure : null,
  }, { signal });
  return { ...transformQueryResult(data), requestedChartType: config.chartType ?? "bar" };
}

async function executeRadarQuery(config, signal) {
  const key = axis => JSON.stringify([axis.measureId, axis.aggregation]);
  const unique = [...new Map(config.radarAxes.map(axis => [key(axis), axis])).values()];
  const results = new Map();
  const controller = new AbortController();
  const abort = () => controller.abort();
  signal?.addEventListener("abort", abort, { once: true });
  if (signal?.aborted) controller.abort();
  let index = 0;
  try {

    await Promise.all(Array.from({ length: Math.min(4, unique.length) }, async () => {
      while (index < unique.length) {
        controller.signal.throwIfAborted();
        const axis = unique[index++];
        const result = await executeQuery({ ...config, chartType: "bar", ySource: "measure",
          measure: { measureId: axis.measureId, aggregation: axis.aggregation } }, controller.signal);
        results.set(key(axis), result);
      }
    }));
    controller.signal.throwIfAborted();
    return combineRadarResults(config.radarAxes, config.radarAxes.map(axis => results.get(key(axis))));
  } catch (error) { controller.abort(); throw error; }
  finally { signal?.removeEventListener("abort", abort); }
}

export function errorMessage(error) {
  return error.response?.data?.error
    || "A kérés feldolgozása nem sikerült. Próbáld újra később.";
}

async function getFilterValues(factId, dimensionId, columnId, search, signal) {
  const { data } = await httpClient.get("/filter-values", {
    params: { factId, dimensionId, columnId, search }, signal,
  });
  return data;
}

export default { getSchema, executeQuery, getFilterValues };
