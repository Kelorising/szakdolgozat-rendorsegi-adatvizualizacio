import { test } from "node:test";
import assert from "node:assert/strict";
import { createCartesianData } from "./cartesianService.js";
import { lineDimensions } from "./cartesianConfiguration.js";
import { changeConfig, createConfig } from "./chartConfiguration.js";
import { filterScope } from "./filterConfiguration.js";
import service from "./starSchemaService.js";
import httpClient from "../api/httpClient.js";
import { getRenderChartType } from "../config/chartTypes.js";

const category = { dataType: "number", label: "Month" };
const measure = { label: "Count", aggregation: "count" };
const fact = { id: "camera", dimensions: [
  { id: "place", columns: [{ id: "county", dataType: "string" }] },
  { id: "date", columns: [{ id: "date", dataType: "date" }, { id: "month", dataType: "number" }] },
], measures: [{ id: "count", defaultAggregation: "count", allowedAggregations: ["count"] },
  { id: "speed", defaultAggregation: "avg", allowedAggregations: ["avg", "max"] }],
filterFields: [{ id: "speed", dataType: "number" }, { id: "limit", dataType: "number" }, { id: "flag", dataType: "boolean" }] };

test("line sorts numeric X values, aligns series and preserves missing and zero aggregates", () => {
  const chart = createCartesianData({ chartType: "line", category, measure, series: { dataType: "string" }, rows: [
    { category: 10, series: "A", value: 4 }, { category: 2, series: "A", value: 0 },
    { category: 2, series: "B", value: 2 }, { category: 5, series: "B", value: null },
  ] });
  assert.deepEqual(chart.datasets[0].data, [{x:2,y:0}, {x:5,y:null}, {x:10,y:4}]);
  assert.deepEqual(chart.datasets[1].data, [{x:2,y:2}, {x:5,y:null}, {x:10,y:null}]);
  assert.equal(chart.datasets[0].spanGaps, false);
  assert.notEqual(chart.datasets[0].borderColor, chart.datasets[1].borderColor);
});

test("line uses elapsed time spacing for dates and excludes missing X values", () => {
  const chart = createCartesianData({ chartType: "line", category: { ...category, dataType: "date" }, measure, rows: [
    { category: "2024-01-10", value: 5 }, { category: "2024-01-01", value: 3 }, { category: null, value: 10 },
  ] });
  assert.equal(chart.datasets[0].data[1].x - chart.datasets[0].data[0].x, 9 * 86400000);
});

test("scatter preserves numeric XY pairs, measurement counts and zero; no categorical conversion", () => {
  const chart = createCartesianData({ chartType: "scatter", rows: [
    { category: 50, series: 80, value: 12 }, { category: 0, series: -2, value: 1 },
    { category: null, series: 2, value: 1 }, { category: "50", series: 2, value: 1 },
  ] });
  assert.deepEqual(chart.datasets[0].data, [{x:50,y:80,measurementCount:12}, {x:0,y:-2,measurementCount:1}]);
  assert.equal(chart.datasets[0].showLine, false);
});

test("cartesian configuration restricts line categories and scatter axes to suitable metadata", () => {
  assert.deepEqual(lineDimensions(fact).map(item => item.id), ["date"]);
  assert.equal(createConfig(fact, "line").xAxis.columnId, "date");
  const line = changeConfig(createConfig(fact), [fact], "chartType", "line");
  assert.equal(line.xAxis.dimensionId, "date");
  const scatter = changeConfig(createConfig(fact), [fact], "chartType", "scatter");
  assert.deepEqual(scatter.scatter, { xMeasure: { measureId: "count", aggregation: "count" }, yMeasure: { measureId: "speed", aggregation: "avg" } });
  assert.equal(filterScope(scatter, fact, "x").dimensionId, "place");
  assert.equal(filterScope(scatter, fact, "y").dimensionId, "fact");
  assert.equal(changeConfig(scatter, [fact], "scatterX", "speed").scatter.xMeasure.aggregation, "avg");
  assert.equal(changeConfig(scatter, [fact], "scatterYAggregation", "max").scatter.yMeasure.aggregation, "max");
  for (const type of ["line", "scatter"]) assert.equal(getRenderChartType(type), type);
});

test("scatter transport sends one grouping, two aggregates, grouped filters and retains group labels", async () => {
  const previous = httpClient.defaults.adapter;
  let sent;
  httpClient.defaults.adapter = async request => {
    sent = JSON.parse(request.data);
    return { status: 200, headers: {}, config: request, data: {
      chartType: "scatter", factId: "camera", xAxis: { dimensionId: "fact", columnId: "speed", dataType: "number" },
      yAxis: { dimensionId: "fact", columnId: "limit", dataType: "number" }, measure: {}, rows: [{ x: 80, y: 50, value: 80, group: "Pest" }],
      scatter: { groupBy: { dimensionId: "place", columnId: "county", displayName: "County", dataType: "string" },
        xMeasure: { id: "count", displayName: "Count", aggregation: "count" }, yMeasure: { id: "speed", displayName: "Speed", aggregation: "avg" } },
    } };
  };
  try {
    const config = createConfig(fact, "scatter");
    const model = await service.executeQuery({ ...config, filters: [{ side: "y", dimensionId: "fact", columnId: "speed",
      dataType: "number", operator: "lt", value: "100" }] });
    assert.equal(sent.chartType, "scatter"); assert.deepEqual(sent.xAxis, config.xAxis); assert.equal(sent.yAxis, null); assert.equal(sent.measure, null);
    assert.deepEqual(sent.scatter, config.scatter); assert.equal(sent.filters[0].group, "y");
    assert.deepEqual(model.rows[0], { category: 80, series: 50, value: 80, group: "Pest" });
    assert.equal(model.scatter.xMeasure.aggregation, "count");
    const chart = createCartesianData(model);
    assert.deepEqual(chart.datasets[0].data[0], { x: 80, y: 50, measurementCount: 80, groupLabel: "Pest" });
    const coincident = createCartesianData({ ...model, rows: [...model.rows, { ...model.rows[0], group: "Baranya" },
      { ...model.rows[0], category: null, group: "Missing" }] });
    assert.deepEqual(coincident.datasets[0].data.map(point => point.groupLabel), ["Pest", "Baranya"]);
  } finally { httpClient.defaults.adapter = previous; }
});
