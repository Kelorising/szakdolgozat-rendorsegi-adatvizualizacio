import { createChartData, formatValue } from "./chartService.js";
import { getPalette } from "../config/colorPalettes.js";

export function createCartesianData(result, appearance = {}) {
  const colors = getPalette("bar", appearance.barPaletteId).colors;
  if (result.chartType === "scatter") return { datasets: [{
    label: result.scatter?.groupBy.label ?? "Mérési értékpárok",
    data: result.rows.filter(row => typeof row.category === "number" && Number.isFinite(row.category)
      && typeof row.series === "number" && Number.isFinite(row.series))
      .map(row => ({ x: row.category, y: row.series, measurementCount: row.value,
        ...(result.scatter ? { groupLabel: formatValue(row.group, result.scatter.groupBy.dataType) } : {}),
      })),
    backgroundColor: colors[0], borderColor: colors[0], pointRadius: 4, showLine: false,
  }] };
  const xValue = value => result.category.dataType === "date" ? Date.parse(value) : value;
  const rows = result.rows.filter(row => row.category !== null && row.category !== undefined && Number.isFinite(xValue(row.category)))
    .toSorted((a, b) => xValue(a.category) - xValue(b.category));
  const categories = [...new Map(rows.map(row => [JSON.stringify(row.category), xValue(row.category)])).values()];
  const pivot = createChartData({ ...result, rows }, appearance);
  return { datasets: pivot.datasets.map((dataset, index) => ({
    label: dataset.label, data: dataset.data.map((value, position) => ({ x: categories[position], y: value })),
    borderColor: colors[index % colors.length], backgroundColor: colors[index % colors.length],
    pointBackgroundColor: colors[index % colors.length], pointRadius: 3, borderWidth: 2,
    fill: false, spanGaps: false, tension: 0,
  })) };
}
