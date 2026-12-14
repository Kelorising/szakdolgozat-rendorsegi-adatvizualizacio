import { test } from "node:test";
import assert from "node:assert/strict";
import httpClient from "../api/httpClient.js";
import service, { transformSchema, transformQueryResult } from "./starSchemaService.js";
import { createChartData, createBarColorScale } from "./chartService.js";
import { changeConfig, createConfig } from "./chartConfiguration.js";
import { chartTypeOptions, getQueryChartType, getRenderChartType } from "../config/chartTypes.js";

const dimension = (id, columns) => ({
  id, displayName: id, columns: columns.map((id) => ({ id, displayName: id, dataType: "string" })),
});
const measure = (id, aggregations, defaultAggregation) => ({
  id, displayName: id, dataType: "number", allowedAggregations: aggregations, defaultAggregation,
});
const schemaDto = [{
  id: "camera", displayName: "Kamera",
  dimensions: [dimension("location", ["county", "town"]), dimension("device", ["type"])],
  measures: [measure("count", ["count"], "count"), measure("excess", ["avg", "max"], "avg")],
}, {
  id: "drone", displayName: "Drón",
  dimensions: [dimension("drone", ["operator"])],
  measures: [measure("count", ["count"], "count")],
}];
const schema = transformSchema(schemaDto);
const axis = { dimensionId: "location", columnId: "county", displayName: "Vármegye", dataType: "string" };
const response = (rows, series = null) => ({
  factId: "camera", factDisplayName: "Kamera", xAxis: axis, yAxis: series,
  measure: { id: "count", displayName: "Mérések száma", dataType: "number", aggregation: "count" },
  rows,
});

test("bar value colors use one shared range across series, preserving missing pairs", () => {
  const model = transformQueryResult(response([
    { x: "A", y: "X", value: -10 }, { x: "A", y: "Y", value: 0 },
    { x: "B", y: "X", value: 0 }, { x: "B", y: "Y", value: 30 },
    { x: "C", y: "X", value: null },
  ], axis));
  const appearance = { barColorMode: "value", barPaletteId: "blue" };
  const chart = createChartData(model, appearance);
  const scale = createBarColorScale(model, appearance);
  assert.equal(scale.min, -10);
  assert.equal(scale.max, 30);
  assert.equal(chart.datasets[0].backgroundColor[0], "#3684c5");
  assert.equal(chart.datasets[1].backgroundColor[1], "#03022e");
  assert.equal(chart.datasets[0].backgroundColor[1], chart.datasets[1].backgroundColor[0]);
  assert.equal(chart.datasets[1].backgroundColor[2], "#dce1e6");
  assert.deepEqual(chart.datasets[0].data, [-10, 0, null]);
  assert.deepEqual(chart.datasets[1].data, [0, 30, null]);
});

test("bar color modes preserve single and cyclic colors, and constant values are valid", () => {
  const model = transformQueryResult(response(Array.from({ length: 8 }, (_, x) => ({ x, value: 5 }))));
  const single = createChartData(model, { barColorMode: "single" });
  assert.equal(single.datasets[0].backgroundColor, "#3684C5");
  const sequence = createChartData(model, { barColorMode: "sequence" }).datasets[0].backgroundColor;
  assert.equal(sequence[0], sequence[6]);
  assert.notEqual(sequence[0], sequence[1]);
  const values = createChartData(model, { barColorMode: "value" }).datasets[0].backgroundColor;
  assert.ok(values.every(color => /^#[0-9a-f]{6}$/.test(color) && color === values[0]));
  assert.deepEqual(createChartData({ ...model, rows: [] }, { barColorMode: "value" }).datasets, []);
  const config = changeConfig(createConfig(schema[0]), schema, "barColorMode", "value");
  assert.equal(config.appearance.barColorMode, "value");
  assert.equal(changeConfig(config, schema, "chartType", "pie").appearance.barColorMode, "value");
});

test("schema exposes fact-specific columns and aggregation metadata", () => {
  assert.equal(schema[0].dimensions[0].label, "location");
  assert.deepEqual(schema[0].measures[1].allowedAggregations, ["avg", "max"]);
  assert.equal(schema[1].dimensions.length, 1);
});

test("chart selector groups types including Other; doughnut shares pie queries but has its own renderer", async () => {
  const options = chartTypeOptions(true);
  assert.deepEqual(options.map(item => item.label), ["Két tengelyes", "Arányalapú", "Egyéb"]);
  assert.deepEqual(options.find(item => item.id === "other").options.map(item => item.id), ["radar", "map"]);
  assert.deepEqual(chartTypeOptions(false).find(item => item.id === "other").options.map(item => item.id), ["radar"]);
  assert.equal(getRenderChartType("doughnut"), "doughnut");
  assert.equal(getRenderChartType("pie"), "pie");
  const previous = httpClient.defaults.adapter;
  let sent;
  httpClient.defaults.adapter = async request => {
    sent = JSON.parse(request.data);
    return { data: { ...response([{ x: "A", value: 4 }]), chartType: sent.chartType },
      status: 200, headers: {}, config: request };
  };
  try {
    for (const type of ["doughnut"]) {
      let config = changeConfig(createConfig(schema[0]), schema, "chartType", type);
      assert.equal(config.chartType, type);
      config = changeConfig(config, schema, "factId", "drone");
      assert.equal(config.chartType, type);
      const result = await service.executeQuery(config);
      assert.equal(sent.chartType, type === "doughnut" ? "pie" : "bar");
      assert.equal(result.chartType, getQueryChartType(type));
      assert.equal(result.requestedChartType, type);
      if (type === "doughnut") {
        assert.equal(config.ySource, "measure");
        assert.equal(config.measure.aggregation, "count");
        assert.equal(sent.yAxis, null);
      }
    }
  } finally { httpClient.defaults.adapter = previous; }
});

test("UI metadata hides sensitive fields and technical identifiers without changing source DTOs", () => {
  const dto = [{ id: "sebessegmeres", displayName: "Kamera",
    dimensions: [dimension("jarmu", ["rendszam", "marka", "JarmuID"]),
      dimension("jaror", ["azonosito"]), dimension("ido", ["ora", "perc", "napszak"]),
      dimension("dron", ["azonosito"]), dimension("meresieszkoz", ["azonosito", "tipus"])],
    filterFields: ["ForrasSorszam", "ForrasSorAzonosito", "SebessegmeresID", "gyorshajtas"]
      .map(id => ({ id, displayName: id, dataType: "number" })),
    measures: [measure("count", ["count"], "count")],
  }];
  const original = structuredClone(dto);
  const [visible] = transformSchema(dto);
  assert.deepEqual(visible.dimensions.find(d => d.id === "jarmu").columns.map(c => c.id), ["marka"]);
  assert.equal(visible.dimensions.some(d => d.id === "jaror"), false);
  assert.deepEqual(visible.dimensions.find(d => d.id === "ido").columns.map(c => c.id), ["ora", "napszak"]);
  assert.deepEqual(visible.filterFields.map(c => c.id), ["gyorshajtas"]);
  assert.equal(visible.dimensions.find(d => d.id === "dron").columns[0].id, "azonosito");
  assert.equal(visible.dimensions.find(d => d.id === "meresieszkoz").columns[0].id, "azonosito");
  assert.deepEqual(dto, original);
  assert.deepEqual(createConfig(visible).xAxis, { dimensionId: "jarmu", columnId: "marka" });
});
test("dimension/column and fact changes reset dependent selections", () => {
  let config = createConfig(schema[0]);
  config = changeConfig(config, schema, "xColumn", "town");
  config = changeConfig(config, schema, "xDimension", "device");
  assert.deepEqual(config.xAxis, { dimensionId: "device", columnId: "type" });
  config = changeConfig(config, schema, "measureId", "excess");
  config = changeConfig(config, schema, "aggregation", "max");
  config = changeConfig(config, schema, "ySource", "dimension");
  config = changeConfig(config, schema, "yDimension", "device");
  config = changeConfig(config, schema, "factId", "drone");
  assert.deepEqual(config, createConfig(schema[1]));
});
test("measure changes restore metadata default aggregation", () => {
  let config = changeConfig(createConfig(schema[0]), schema, "measureId", "excess");
  assert.equal(config.measure.aggregation, "avg");
  config = changeConfig(config, schema, "measureId", "count");
  assert.equal(config.measure.aggregation, "count");
});
test("single dimension aggregated values become chart dataset", () => {
  const model = transformQueryResult(response([{ x: "Pest", y: null, value: 12 }]));
  const chart = createChartData(model);
  assert.deepEqual(chart.labels, ["Pest"]);
  assert.deepEqual(chart.datasets[0].data, [12]);
  assert.equal(chart.datasets[0].label, "Mérések száma");
});
test("two dimensions pivot to aligned datasets, missing pairs remain null", () => {
  const model = transformQueryResult(response([
    { x: "Pest", y: "fix", value: 12 }, { x: "Pest", y: "mobile", value: 3 },
    { x: "Bács", y: "mobile", value: 7 },
  ], { ...axis, displayName: "Eszköztípus" }));
  const chart = createChartData(model);
  assert.deepEqual(chart.labels, ["Pest", "Bács"]);
  assert.deepEqual(chart.datasets.map((item) => item.data), [[12, null], [3, 7]]);
});
test("null aggregates stay null; zero remains zero; empty result is valid", () => {
  const chart = createChartData(transformQueryResult(response([
    { x: null, y: null, value: null }, { x: "", y: null, value: 0 },
  ])));
  assert.deepEqual(chart.labels, ["Ismeretlen", ""]);
  assert.deepEqual(chart.datasets[0].data, [null, 0]);
  assert.deepEqual(createChartData(transformQueryResult(response([]))), { labels: [], datasets: [] });
});
test("Axios requests use current routes and logical selections", async () => {
  const previous = httpClient.defaults.adapter;
  const calls = [];
  httpClient.defaults.adapter = async (config) => {
    calls.push(config);
    return { data: config.url === "/schema" ? schemaDto : response([]),
      status: 200, statusText: "OK", headers: {}, config };
  };
  try {
    const controller = new AbortController();
    assert.deepEqual(await service.getSchema(controller.signal), schema);
    const config = createConfig(schema[0]);
    await service.executeQuery(config, controller.signal);
    await service.executeQuery({ ...config, ySource: "dimension" }, controller.signal);
    assert.equal(calls[0].url, "/schema");
    assert.equal(calls[0].signal, controller.signal);
    const single = JSON.parse(calls[1].data);
    assert.equal(single.factId, "camera");
    assert.equal(single.yAxis, null);
    assert.deepEqual(single.measure, config.measure);
    const double = JSON.parse(calls[2].data);
    assert.deepEqual(double.yAxis, config.yAxis);
    assert.equal(double.measure, null);
  } finally {
    httpClient.defaults.adapter = previous;
  }
});

test("pie adapter creates colored slices with original counts and no series axis", () => {
  const dto = { ...response([{ x: "fix", y: null, value: 12 }, { x: "mobile", y: null, value: 3 }]), chartType: "pie" };
  const model = transformQueryResult(dto);
  assert.equal(model.chartType, "pie");
  const chart = createChartData(model);
  assert.deepEqual(chart.labels, ["fix", "mobile"]);
  assert.deepEqual(chart.datasets[0].data, [12, 3]);
  assert.equal(chart.datasets[0].backgroundColor.length, 2);
  assert.notEqual(chart.datasets[0].backgroundColor[0], chart.datasets[0].backgroundColor[1]);
  assert.equal(chart.datasets.length, 1);
  assert.deepEqual(createChartData({ ...model, rows: [] }).labels, []);
});
test("switching from dimension or average to pie resets incompatible selections", () => {
  let config = changeConfig(createConfig(schema[0]), schema, "measureId", "excess");
  config = changeConfig(config, schema, "ySource", "dimension");
  config = changeConfig(config, schema, "chartType", "pie");
  assert.equal(config.chartType, "pie");
  assert.equal(config.ySource, "measure");
  assert.deepEqual(config.measure, { measureId: "count", aggregation: "count" });
  assert.deepEqual(config.xAxis, createConfig(schema[0]).xAxis);
  config = changeConfig(config, schema, "factId", "drone");
  assert.equal(config.chartType, "pie");
});
test("pie never keeps a multivalued dimension after chart type switch", () => {
  const dto = structuredClone(schemaDto);
  dto[1].dimensions.push({ ...dimension("vehicles", ["brand"]), isMultiValued: true });
  const withBridge = transformSchema(dto);
  assert.equal(withBridge[1].dimensions[1].isMultiValued, true);
  let config = changeConfig(createConfig(withBridge[1]), withBridge, "xDimension", "vehicles");
  config = changeConfig(config, withBridge, "chartType", "pie");
  assert.equal(config.xAxis.dimensionId, "drone");
});
test("Axios forwards pie chart type and transforms the response chart type", async () => {
  const previous = httpClient.defaults.adapter;
  let sent;
  httpClient.defaults.adapter = async (config) => {
    sent = JSON.parse(config.data);
    return { data: { ...response([]), chartType: "pie" }, status: 200, statusText: "OK", headers: {}, config };
  };
  try {
    const model = await service.executeQuery(createConfig(schema[0], "pie"));
    assert.equal(sent.chartType, "pie");
    assert.equal(sent.yAxis, null);
    assert.equal(model.chartType, "pie");
  } finally { httpClient.defaults.adapter = previous; }
});
