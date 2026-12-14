import { test } from "node:test";
import assert from "node:assert/strict";
import { filterScope, toRequestFilters } from "./filterConfiguration.js";
import { changeConfig, createConfig } from "./chartConfiguration.js";
import service, { transformSchema } from "./starSchemaService.js";
import httpClient from "../api/httpClient.js";

const field = (id, dataType, filterOperators) => ({ id, displayName: id, dataType, filterOperators });
const schema = transformSchema([{ id: "camera", displayName: "Camera", measures: [], mapFilterDimensionId: "place",
  dimensions: [
    { id: "place", displayName: "Place", columns: [field("county", "string", ["eq"]), field("road", "string", ["eq"])] },
    { id: "date", displayName: "Date", columns: [field("date", "date", ["between"])] },
  ], filterFields: [field("speed", "number", ["eq", "lt", "gt", "between"]), field("speeding", "boolean", ["eq"])] }]);
const config = createConfig(schema[0]);
const road = { id: "1", side: "x", dimensionId: "place", columnId: "road", dataType: "string", operator: "eq", value: "A'_%", to: "" };
const speed = { id: "2", side: "y", dimensionId: "fact", columnId: "speed", dataType: "number", operator: "between", value: "50", to: "100" };

test("filter scope exposes other fields in selected dimension and fact fields", () => {
  assert.equal(filterScope(config, schema[0], "x").fields[1].id, "road");
  assert.equal(filterScope(config, schema[0], "y").fields[1].id, "speeding");
});

test("transport preserves exact text and types; omits UI keys and handles open date ranges", () => {
  const filters = toRequestFilters({ ...config, filters: [road, speed,
    { ...speed, columnId: "speeding", dataType: "boolean", operator: "eq", value: "false" },
    { ...speed, dimensionId: "date", columnId: "date", dataType: "date", value: "2024-01-01", to: "" }] });
  assert.deepEqual(filters[0], { group: "x", dimensionId: "place", columnId: "road", operator: "eq", value: "A'_%" });
  assert.equal(filters[1].group, "y");
  assert.deepEqual(filters[1].value, { from: 50, to: 100 });
  assert.equal(filters[2].value, false);
  assert.deepEqual(filters[3].value, { from: "2024-01-01", to: null });
});

test("dependent source changes remove only affected filters; column/measure changes retain them", () => {
  const selected = { ...config, filters: [road, speed] };
  assert.deepEqual(changeConfig(selected, schema, "xColumn", "road").filters, selected.filters);
  assert.deepEqual(changeConfig(selected, schema, "xDimension", "date").filters, [speed]);
  assert.deepEqual(changeConfig(selected, schema, "ySource", "dimension").filters, [road]);
  assert.deepEqual(changeConfig(selected, schema, "chartType", "pie").filters, [road, speed]);
  assert.deepEqual(changeConfig(selected, schema, "factId", "camera").filters, []);
});

test("pie/map filters use the same transport; compatible filters survive type and map scope changes", () => {
  const selected = { ...config, filters: [road, speed] };
  for (const chartType of ["pie", "map"]) {
    const next = changeConfig(selected, schema, "chartType", chartType);
    assert.deepEqual(next.filters, [road, speed]);
    assert.equal(toRequestFilters(next).length, 2);
  }
  const mapped = changeConfig(selected, schema, "chartType", "map");
  assert.equal(filterScope({ ...mapped, xAxis: { dimensionId: "date" } }, schema[0], "x").dimensionId, "place");
  assert.deepEqual(changeConfig(mapped, schema, "mapLevel", "settlement").filters, [road, speed]);
  const incompatible = { ...selected, xAxis: { dimensionId: "date" }, filters: [{ ...road, dimensionId: "date", columnId: "date" }, speed] };
  assert.deepEqual(changeConfig(incompatible, schema, "chartType", "map").filters, [speed]);
});

test("query and value suggestions use separate endpoints and logical IDs", async () => {
  const previous = httpClient.defaults.adapter;
  const calls = [];
  httpClient.defaults.adapter = async request => {
    calls.push(request);
    return { data: request.url === "/filter-values" ? { values: ["A"], hasMore: false }
      : { factId: "camera", measure: {}, rows: [], chartType: "bar" }, status: 200, headers: {}, config: request };
  };
  try {
    await service.executeQuery({ ...config, filters: [road, speed], filterGroupLogic: { x: "or", y: "and" } });
    await service.getFilterValues("camera", "place", "road", "%");
    assert.deepEqual(JSON.parse(calls[0].data).filters, toRequestFilters({ ...config, filters: [road, speed] }));
    assert.deepEqual(JSON.parse(calls[0].data).filterGroupLogic, { x: "or", y: "and" });
    assert.equal(createConfig(schema[0]).filterLogic, "and");
    assert.deepEqual(changeConfig({ ...config, filterGroupLogic: { x: "or", y: "and" } }, schema, "chartType", "pie").filterGroupLogic, { x: "or", y: "and" });
    assert.equal(calls[1].url, "/filter-values");
    assert.deepEqual(calls[1].params, { factId: "camera", dimensionId: "place", columnId: "road", search: "%" });
  } finally { httpClient.defaults.adapter = previous; }
});
