import { test } from "node:test";
import assert from "node:assert/strict";
import { combineRadarResults, createRadarData, createRadarAxes } from "./radarService.js";
import service from "./starSchemaService.js";
import httpClient from "../api/httpClient.js";
import { getRenderChartType } from "../config/chartTypes.js";

const axes = [0, 1, 2].map(index => ({ id: String(index), measureId: `measure${index}`, aggregation: "avg" }));
const result = rows => ({ factId: "camera", factLabel: "Camera", category: { label: "County", dataType: "string" },
  measure: { id: "measure", label: "Speed", aggregation: "avg" }, rows });

test("radar uses per-axis zero-anchored ranges shared across groups; preserves missing and original values", () => {
  const combined = combineRadarResults(axes, [
    result([{ category: "A", value: -10 }, { category: "B", value: 10 }]),
    result([{ category: "B", value: 0 }, { category: "A", value: 0 }]),
    result([{ category: "B", value: 100 }]),
  ]);
  assert.deepEqual(combined.rows.map(row => row.values), [[-10, 0, null], [10, 0, 100]]);
  const data = createRadarData(combined);
  assert.deepEqual(data.datasets.map(dataset => dataset.data), [[0, 0, null], [100, 0, 100]]);
  assert.deepEqual(data.datasets[0].originalValues, [-10, 0, null]);
  assert.notEqual(data.datasets[0].borderColor, data.datasets[1].borderColor);
  assert.equal(getRenderChartType("radar"), "radar");
});

test("radar scales each metric independently while preserving proportions between groups", () => {
  const combined = combineRadarResults(axes, [
    result([{ category: "A", value: 150 }, { category: "B", value: 200 }]),
    result([{ category: "A", value: 30000 }, { category: "B", value: 40000 }]),
    result([{ category: "A", value: 4 }, { category: "B", value: 8 }]),
  ]);
  assert.deepEqual(createRadarData(combined).datasets.map(dataset => dataset.data), [[75, 75, 50], [100, 100, 100]]);
});

test("per-axis radar scales handle constant, zero and entirely missing values", () => {
  const constant = combineRadarResults(axes, axes.map(() => result([{ category: "A", value: 7 }])));
  assert.deepEqual(createRadarData(constant).datasets[0].data, [100, 100, 100]);
  const zero = combineRadarResults(axes, axes.map(() => result([{ category: "A", value: 0 }])));
  assert.deepEqual(createRadarData(zero).datasets[0].data, [0, 0, 0]);
  const missing = combineRadarResults(axes, axes.map(() => result([{ category: "A", value: null }])));
  assert.deepEqual(createRadarData(missing).datasets[0].data, [null, null, null]);
});

test("radar is empty when all queries are empty and supports many axes without truncation", () => {
  const many = Array.from({ length: 40 }, (_, index) => ({ ...axes[0], id: String(index) }));
  const empty = combineRadarResults(many, many.map(() => result([])));
  assert.deepEqual(empty.rows, []);
  assert.equal(createRadarData(empty).labels.length, 40);
  assert.deepEqual(createRadarData(empty).datasets, []);
  const fact = { measures: [{ id: "measure0", defaultAggregation: "avg", allowedAggregations: ["avg", "max"] }] };
  assert.equal(createRadarAxes(fact)[0].aggregation, "avg");
});

test("radar queries deduplicate axes, limit concurrency, retain filters and aggregate selections", async () => {
  const previous = httpClient.defaults.adapter;
  const calls = [];
  let active = 0, peak = 0;
  httpClient.defaults.adapter = async request => {
    const body = JSON.parse(request.data);
    calls.push(body); active++; peak = Math.max(peak, active);
    await new Promise(resolve => setTimeout(resolve, 5));
    active--;
    return { status: 200, headers: {}, config: request, data: {
      chartType: "bar", factId: "camera", factDisplayName: "Camera",
      xAxis: { dimensionId: "place", columnId: "county", displayName: "County", dataType: "string" },
      measure: { id: body.measure.measureId, displayName: body.measure.measureId, aggregation: body.measure.aggregation },
      rows: [{ x: "A", value: 5 }],
    } };
  };
  try {
    const many = Array.from({ length: 40 }, (_, index) => ({ id: String(index), measureId: `m${index % 6}`, aggregation: "max" }));
    const radar = await service.executeQuery({ chartType: "radar", factId: "camera", ySource: "measure",
      xAxis: { dimensionId: "place", columnId: "county" }, radarAxes: many, filterLogic: "or",
      filters: [{ dimensionId: "place", columnId: "road", operator: "eq", dataType: "string", value: "Highway" }] });
    assert.equal(calls.length, 6);
    assert.ok(peak <= 4 && peak > 1);
    assert.ok(calls.every(call => call.chartType === "bar" && call.yAxis === null && call.filters[0].value === "Highway"));
    assert.ok(calls.every(call => call.filterLogic === "or"));
    assert.equal(radar.radarAxes.length, 40);
    assert.equal(radar.rows[0].values.length, 40);
    assert.ok(calls.every(call => call.measure.aggregation === "max"));
    const controller = new AbortController(); controller.abort();
    await assert.rejects(service.executeQuery({ chartType: "radar", radarAxes: many }, controller.signal));
    assert.equal(calls.length, 6);
  } finally { httpClient.defaults.adapter = previous; }
});
