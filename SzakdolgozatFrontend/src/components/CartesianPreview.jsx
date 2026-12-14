import { useMemo } from "react";
import { Chart as ChartJS, LinearScale, PointElement, LineElement, Tooltip, Legend } from "chart.js";
import { Line, Scatter } from "react-chartjs-2";
import { createCartesianData } from "../services/cartesianService.js";
import { aggregationLabels, formatCategoryValue } from "../services/chartService.js";

ChartJS.register(LinearScale, PointElement, LineElement, Tooltip, Legend);
const number = value => value?.toLocaleString("hu-HU", { maximumFractionDigits: 2 }) ?? "Nincs érték";
const date = value => new Date(value).toLocaleDateString("hu-HU", { timeZone: "UTC" });

export default function CartesianPreview({ result, appearance, compact = false }) {
  const data = useMemo(() => createCartesianData(result, appearance), [result, appearance]);
  const isScatter = result.chartType === "scatter";
  const Component = isScatter ? Scatter : Line;
  const measureLabel = measure => `${measure.label} · ${aggregationLabels[measure.aggregation] ?? measure.aggregation}`;
  const xLabel = result.scatter ? measureLabel(result.scatter.xMeasure) : result.category.label;
  const yLabel = result.scatter ? measureLabel(result.scatter.yMeasure) : isScatter ? result.series.label
    : `${result.measure.label} · ${aggregationLabels[result.measure.aggregation] ?? result.measure.aggregation}`;
  const typeLabel = isScatter ? "Pontdiagram (XY)" : "Vonaldiagram";
  const isHour = !isScatter && result.category.dimensionId === "ido" && result.category.columnId === "ora";
  const isMonth = !isScatter && result.category.dimensionId === "datum" && result.category.columnId === "honap";
  const formatX = result.category.dataType === "date" ? date
    : isHour || isMonth ? value => formatCategoryValue(value, result.category) : number;
  return <>
    {!compact && <h2 className="chart-preview__title">{result.factLabel} – {typeLabel} · {yLabel}</h2>}
    <div className={compact ? "chart-preview__canvas chart-preview__canvas--compact" : "chart-preview__canvas"}>
      <Component data={data}
        options={{ responsive: true, maintainAspectRatio: false,
          scales: {
            x: { type: "linear", title: { display: !compact || isScatter, text: xLabel, color: "#33465a" },
              min: isHour ? 0 : isMonth ? 1 : undefined, max: isHour ? 23 : isMonth ? 12 : undefined,
              ticks: { color: "#465667", callback: value => formatX(value), maxTicksLimit: compact ? 6 : 12,
                precision: isHour || isMonth ? 0 : undefined },
              grid: { display: isScatter, color: "#e2e6ea" } },
            y: { type: "linear", beginAtZero: !isScatter,
              title: { display: !compact || isScatter, text: yLabel, color: "#33465a" },
              ticks: { color: "#465667" }, grid: { color: "#e2e6ea" } },
          },
          plugins: {
            legend: { display: !isScatter && Boolean(result.series), labels: { color: "#33465a" } },
            tooltip: { callbacks: {
              title: contexts => !contexts.length ? "" : result.scatter
                ? `${result.scatter.groupBy.label}: ${contexts[0].raw.groupLabel}`
                : `${xLabel}: ${formatX(contexts[0].parsed.x)}`,
              label: context => isScatter
                ? [ ...(result.scatter ? [`${xLabel}: ${number(context.parsed.x)}`] : []),
                  `${yLabel}: ${number(context.parsed.y)}`, `Mérések száma: ${number(context.raw.measurementCount)}`]
                : `${context.dataset.label}: ${number(context.parsed.y)}`,
            } },
          },
        }} />
    </div>
 </>;
}
