import { aggregationLabels, formatValue } from "./chartService.js";
import { getPalette } from "../config/colorPalettes.js";

export function createRadarAxes(fact) {
  return (fact?.measures ?? []).slice(0, 3).map((measure, index) => ({
    id: `radar-axis-${index}`, measureId: measure.id, aggregation: measure.defaultAggregation,
  }));
}

export function combineRadarResults(axes, results) {
  const first = results[0];
  const categories = new Map();
  const key = value => JSON.stringify(value ?? null);
  for (const result of results) for (const row of result.rows) {
    if (!categories.has(key(row.category))) categories.set(key(row.category), row.category);
  }
  const values = results.map(result => new Map(result.rows.map(row => [key(row.category), row.value])));
  return { ...first, chartType: "radar", requestedChartType: "radar", series: null,
    radarAxes: axes.map((axis, index) => ({ id: axis.id, ...results[index].measure,
      label: `${results[index].measure.label} · ${aggregationLabels[results[index].measure.aggregation] ?? results[index].measure.aggregation}` })),
    rows: [...categories].map(([categoryKey, category]) => ({ category,
      values: values.map(axisValues => axisValues.get(categoryKey) ?? null) })),
  };
}

export function createRadarData(result, appearance = {}) {
  const colors = getPalette("bar", appearance.barPaletteId).colors;

  const ranges = result.radarAxes.map(() => ({ min: 0, max: 0 }));
  for (const row of result.rows) for (let axis = 0; axis < ranges.length; axis++) {
    const value = row.values[axis];
    if (typeof value === "number" && Number.isFinite(value)) {
      ranges[axis].min = Math.min(ranges[axis].min, value);
      ranges[axis].max = Math.max(ranges[axis].max, value);
    }
  }
  return { labels: result.radarAxes.map(axis => axis.label),
    datasets: result.rows.map((row, index) => {
      const color = colors[index % colors.length];
      return { label: formatValue(row.category, result.category.dataType),
        data: row.values.map((value, axis) => {
          if (value === null || !Number.isFinite(value)) return null;
          const { min, max } = ranges[axis];
          return min === max ? 0 : 100 * (value - min) / (max - min);
        }),
        originalValues: row.values,
        borderColor: color, backgroundColor: color + "26", pointBackgroundColor: color,
        borderWidth: 2, pointRadius: 3, fill: true, spanGaps: false,
      };
    }),
  };
}
