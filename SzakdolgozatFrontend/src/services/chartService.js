import { getPalette } from "../config/colorPalettes.js";
import { createValueColorScale } from "./colorScale.js";

export function getBarColorMode(appearance = {}) {
  return appearance.barColorMode ?? (appearance.singleBarColor === false ? "sequence" : "single");
}

export function createBarColorScale(result, appearance = {}) {
  return createValueColorScale(result.rows, getPalette("bar", appearance.barPaletteId).colors);
}

export const aggregationLabels = {
  count: "Darabszám", avg: "Átlag", min: "Minimum", max: "Maximum", sum: "Összeg",
};

export function formatValue(value, dataType) {
  if (value === null || value === undefined) return "Ismeretlen";
  if (dataType === "boolean") return value ? "Igen" : "Nem";
  return String(value);
}

export function formatCategoryValue(value, category) {
  if (category.dimensionId === "datum") {
    const names = category.columnId === "hetnapja"
      ? ["Hétfő", "Kedd", "Szerda", "Csütörtök", "Péntek", "Szombat", "Vasárnap"]
      : category.columnId === "honap"
        ? ["Január", "Február", "Március", "Április", "Május", "Június", "Július", "Augusztus", "Szeptember", "Október", "November", "December"]
        : null;
    if (Number.isInteger(value) && names?.[value - 1]) return names[value - 1];
  }
  if (category.dimensionId === "ido" && category.columnId === "ora" && Number.isInteger(value)) {
    return `${String(value).padStart(2, "0")}:00`;
  }
  return formatValue(value, category.dataType);
}

export function createChartData(result, appearance = {}) {
  if (result.chartType === "pie") {
    const palette = getPalette("pie", appearance.barPaletteId).colors;
    return {
      labels: result.rows.map((row) => formatCategoryValue(row.category, result.category)),
      datasets: [{
        label: result.measure.label,
        data: result.rows.map((row) => row.value),
        backgroundColor: result.rows.map((_, index) => palette[index % palette.length]),
        borderColor: "#ffffff",
        borderWidth: 2,
      }],
    };
  }
  const categories = new Map();
  const palette = getPalette("bar", appearance.barPaletteId).colors;
  const colorMode = getBarColorMode(appearance);
  const scale = colorMode === "value" ? createBarColorScale(result, appearance) : null;
  const series = new Map();

  const key = (value) => JSON.stringify(value ?? null);
  for (const row of result.rows) {
    const categoryKey = key(row.category);
    if (!categories.has(categoryKey)) {
      categories.set(categoryKey, {
        index: categories.size,
        label: formatCategoryValue(row.category, result.category),
      });
    }
    const seriesKey = result.series ? key(row.series) : "measure";
    if (!series.has(seriesKey)) {
      series.set(seriesKey, {
        label: result.series
          ? formatValue(row.series, result.series.dataType)
          : result.measure.label,
        values: new Map(),
      });
    }
    series.get(seriesKey).values.set(categoryKey, row.value);
  }
  return {
    labels: [...categories.values()].map((category) => category.label),
    datasets: [...series.values()].map((entry, index) => ({
      label: entry.label,

      data: [...categories.keys()].map((categoryKey) => entry.values.get(categoryKey) ?? null),
      backgroundColor: scale
        ? [...categories.keys()].map((categoryKey) => scale.color(entry.values.get(categoryKey)))
        : colorMode === "single" ? palette[0] : result.series
        ? palette[index % palette.length]
        : [...categories.values()].map((category) => palette[category.index % palette.length]),
    })),
  };
}
