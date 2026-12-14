import { test } from "node:test";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { createColorScale, createMapModel, countyKey, nextMapScope } from "./mapService.js";
import { createConfig, changeConfig } from "./chartConfiguration.js";
import service, { transformQueryResult, transformSchema } from "./starSchemaService.js";
import httpClient from "../api/httpClient.js";

const geo = JSON.parse((await readFile(new URL("../../public/data/hungary-counties.geojson", import.meta.url), "utf8")).replace(/^\uFEFF/, ""));
const countries = JSON.parse((await readFile(new URL("../../public/data/countries.geojson", import.meta.url), "utf8")).replace(/^\uFEFF/, ""));
const row = (county, value, latitude = null, longitude = null) => ({
  county, settlement: null, value, latitude, longitude, measurementCount: 1,
});
const result = (rows, level = "county") => ({
  geography: { level, county: null, settlement: null, rows },
});

test("bundled county geometry includes all 20 regions including Budapest", () => {
  assert.equal(geo.features.length, 20);
  assert.ok(geo.features.some(f => f.properties.NUTS_NAME === "Budapest"));
  assert.ok(geo.features.every(f => ["Polygon", "MultiPolygon"].includes(f.geometry.type)));
});

test("bundled country backdrop includes Hungary and all seven neighbours with valid geometry", () => {
  assert.equal(countries.type, "FeatureCollection");
  for (const id of ["HU", "AT", "SK", "UA", "RO", "RS", "HR", "SI"]) {
    const feature = countries.features.find(item => item.properties.CNTR_ID === id);
    assert.ok(feature, `Missing country: ${id}`);
    assert.ok(["Polygon", "MultiPolygon"].includes(feature.geometry.type));
    assert.ok(feature.geometry.coordinates.length > 0);
  }
});
test("county adapter joins names, preserves zero vs missing and reports unmatched", () => {
  const model = createMapModel(result([row("Pest", 0), row("Unknown", 9)]), geo);
  assert.equal(model.regions.features.find(f => f.properties.NUTS_NAME === "Pest").properties.row.value, 0);
  assert.equal(model.regions.features.find(f => f.properties.NUTS_NAME === "Budapest").properties.row, null);
  assert.equal(model.unmatched.length, 1);
  assert.notEqual(model.scale.color(0), model.scale.color(null));
  assert.equal(countyKey("Győr-Moson-Sopron vármegye"), countyKey("Győr-Moson-Sopron"));
});
test("color scale handles negative values, constant values and no data", () => {
  const scale = createColorScale([row("A", -5), row("B", 10), row("C", null)]);
  assert.equal(scale.min, -5); assert.equal(scale.max, 10);
  assert.notEqual(scale.color(-5), scale.color(10));
  assert.ok(!createColorScale([row("A", 1)]).color(1).includes("NaN"));
  assert.equal(createColorScale([]).min, null);
});
test("point adapter uses Leaflet latitude/longitude order without averaging measures", () => {
  const model = createMapModel(result([row("Pest", 25, 47, 19), row("Pest", null, null, null)], "point"), geo);
  assert.deepEqual(model.points[0].position, [47, 19]);
  assert.equal(model.points[0].value, 25);
  assert.equal(model.points.length, 1);
});
test("drilldown keeps the full county/settlement path", () => {
  assert.deepEqual(nextMapScope("county", row("Pest", 4)), {levelId:"settlement", county:"Pest", settlement:null});
  assert.deepEqual(nextMapScope("settlement", {...row("Pest",4),settlement:"A"}), {levelId:"point",county:"Pest",settlement:"A"});
  assert.equal(nextMapScope("point", row("Pest",4)), null);
});
test("map type retains avg/max measure; level/fact changes reset dependent scope", () => {
  const fact={id:"camera",dimensions:[{id:"location",columns:[{id:"county"}]}],
    mapLevels:[{id:"county"}],measures:[{id:"count",allowedAggregations:["count"],defaultAggregation:"count"},
      {id:"speed",allowedAggregations:["avg","max"],defaultAggregation:"avg"}]};
  let config=changeConfig(createConfig(fact),[fact],"measureId","speed");
  config=changeConfig(config,[fact],"aggregation","max");
  config=changeConfig(config,[fact],"chartType","map");
  assert.equal(config.measure.aggregation,"max");
  assert.equal(config.ySource,"measure");
  config={...config,map:{levelId:"point",county:"Pest",settlement:"A"}};
  config=changeConfig(config,[fact],"mapLevel","county");
  assert.equal(config.map.county,null); assert.equal(config.map.settlement,null);
  config=changeConfig(config,[fact],"factId","camera");
  assert.equal(config.chartType,"map");assert.equal(config.map.levelId,"county");
});
test("map Axios contract sends geography scope, no axes, and retains diagnostics", async () => {
  const previous=httpClient.defaults.adapter;
  const scope={levelId:"settlement",county:"Pest",settlement:null};
  let sent;
  httpClient.defaults.adapter=async(config)=>{
    sent=JSON.parse(config.data);
    return {status:200,statusText:"OK",headers:{},config,data:{
      chartType:"map",factId:"camera",factDisplayName:"Kamera",xAxis:null,yAxis:null,
      measure:{id:"speed",displayName:"Sebesség",dataType:"number",aggregation:"avg"},rows:[],
      map:{...scope,rows:[row("Pest",25,47,19)],totalMeasurements:12,excludedMeasurements:2,withoutCoordinates:3}
    }};
  };
  try {
    const model=await service.executeQuery({chartType:"map",factId:"camera",xAxis:{},ySource:"measure",
      measure:{measureId:"speed",aggregation:"avg"},map:scope});
    assert.equal(sent.xAxis,null);assert.equal(sent.yAxis,null);
    assert.deepEqual(sent.map,scope);assert.equal(model.category,null);
    assert.equal(model.geography.rows[0].value,25);
    assert.equal(model.geography.excludedMeasurements,2);
  } finally {httpClient.defaults.adapter=previous;}
});
test("transport metadata exposes map hierarchy separately from analytical dimensions",()=>{
  const schema=transformSchema([{id:"camera",displayName:"Kamera",dimensions:[],measures:[],
    mapLevels:[{id:"county",displayName:"Vármegye",parentId:null,geometryType:"region"}]}]);
  assert.equal(schema[0].mapLevels[0].label,"Vármegye");
  assert.equal(transformQueryResult({factId:"camera",chartType:"map",xAxis:null,yAxis:null,
    measure:{},rows:[],map:{levelId:"county",rows:[],totalMeasurements:0,excludedMeasurements:0,withoutCoordinates:0}})
    .geography.rows.length,0);
});
