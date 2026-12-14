import axios from "axios";
import { getPalette } from "../config/colorPalettes.js";
import { createValueColorScale } from "./colorScale.js";

let cachedBoundaries;
let cachedCountries;

export async function getCountryBoundaries(signal) {
  if (cachedCountries) return cachedCountries;
  const { data } = await axios.get(`${import.meta.env?.BASE_URL ?? "/"}data/countries.geojson`, { signal });
  cachedCountries = data;
  return data;
}

export async function getCountyBoundaries(signal) {
  if (cachedBoundaries) return cachedBoundaries;
  const { data } = await axios.get(`${import.meta.env?.BASE_URL ?? "/"}data/hungary-counties.geojson`, { signal });
  cachedBoundaries = data;
  return data;
}

export function countyKey(name) {
  return (name ?? "").normalize("NFD").replace(/[\u0300-\u036f]/g, "")
    .toLowerCase().replace(/\s+(varmegye|megye)$/, "").trim();
}

export function createColorScale(rows, paletteId) {
  return createValueColorScale(rows, getPalette("map", paletteId).colors);
}

export function createMapModel(result, boundaries, appearance = {}) {
  const geography = result.geography;
  const rows = geography.rows;
  const scale = createColorScale(rows, appearance.mapPaletteId);
  const rowByCounty = new Map(rows.map((row) => [countyKey(row.county), row]));
  const names = new Set(boundaries.features.map((feature) => countyKey(feature.properties.NUTS_NAME)));
  const unmatched = geography.level === "county" ? rows.filter((row) => !names.has(countyKey(row.county))) : [];
  const features = boundaries.features
    .filter((feature) => !geography.county || countyKey(feature.properties.NUTS_NAME) === countyKey(geography.county))
    .map((feature) => ({
      ...feature,
      properties: { ...feature.properties,
        row: geography.level === "county" ? rowByCounty.get(countyKey(feature.properties.NUTS_NAME)) ?? null : null,
      },
    }));
  const points = geography.level === "county" ? [] : rows
    .filter((row) => typeof row.latitude === "number" && typeof row.longitude === "number"
      && row.latitude >= -90 && row.latitude <= 90 && row.longitude >= -180 && row.longitude <= 180)
    .map((row) => ({ ...row, position: [row.latitude, row.longitude], color: scale.color(row.value) }));
  return { regions: { type: "FeatureCollection", features }, points, scale, unmatched };
}

export const formatMapNumber = (value) => value === null || value === undefined
  ? "Nincs érték" : value.toLocaleString("hu-HU", { maximumFractionDigits: 2 });

export function nextMapScope(level, row) {
  if (level === "county" && row.county) return { levelId: "settlement", county: row.county, settlement: null };
  if (level === "settlement" && row.county && row.settlement) {
    return { levelId: "point", county: row.county, settlement: row.settlement };
  }
  return null;
}
