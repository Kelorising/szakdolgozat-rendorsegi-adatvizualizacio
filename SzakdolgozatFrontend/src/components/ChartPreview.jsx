import { useMemo } from "react";
import { Chart as ChartJS, CategoryScale, LinearScale, BarElement, ArcElement, Tooltip, Legend } from "chart.js";
import { Bar, Pie, Doughnut } from "react-chartjs-2";
import { aggregationLabels, createChartData, createBarColorScale, getBarColorMode } from "../services/chartService.js";
import { getRenderChartType } from "../config/chartTypes.js";
import RadarPreview from "./RadarPreview.jsx";
import CartesianPreview from "./CartesianPreview.jsx";

ChartJS.register(CategoryScale, LinearScale, BarElement, ArcElement, Tooltip, Legend);

function StandardChartPreview({ result, compact = false, appearance }) {
  const data = useMemo(() => createChartData(result, appearance), [result, appearance]);
  const isPie = result.chartType === "pie";
  const CircularChart = getRenderChartType(result.requestedChartType ?? result.chartType) === "doughnut" ? Doughnut : Pie;
  const scale = !isPie && getBarColorMode(appearance) === "value" ? createBarColorScale(result, appearance) : null;
  const measureLabel = `${result.measure.label} · ${aggregationLabels[result.measure.aggregation] ?? result.measure.aggregation}`;
  const commonOptions = { responsive: true, maintainAspectRatio: false };
  return (
    <>
      {!compact && <h2 className="chart-preview__title">{result.factLabel} – {measureLabel}</h2>}
      <div className={compact ? "chart-preview__canvas chart-preview__canvas--compact" : "chart-preview__canvas"}>
        {isPie ? <CircularChart data={data} options={{
          ...commonOptions,
          plugins: {
            legend: { position: "bottom", labels: { color: "#33465a", boxWidth: 12, font: { size: compact ? 10 : 12 } } },
            tooltip: { callbacks: {
              label: (context) => {
                const total = context.dataset.data.reduce((sum, value) => sum + (value ?? 0), 0);
                const value = context.parsed ?? 0;
                const percentage = total > 0 ? 100 * value / total : 0;
                return `${context.label}: ${value.toLocaleString("hu-HU")} (${percentage.toLocaleString("hu-HU", { maximumFractionDigits: 1 })}%)`;
              },
            } },
          },
        }} /> : <Bar data={data} options={{
          ...commonOptions,
          plugins: { legend: { display: Boolean(result.series), labels: { color: "#33465a" } } },
          scales: {
            x: {
              title: { display: !compact, text: result.category.label, color: "#33465a" },
              ticks: { color: "#465667", maxRotation: compact ? 60 : 50, font: { size: compact ? 10 : 12 } },
              grid: { display: false },
            },
            y: {
              beginAtZero: true,
              title: { display: !compact, text: measureLabel, color: "#33465a" },
              ticks: { color: "#465667" },
              grid: { color: "#e2e6ea" },
            },
          },
        }} />}
      </div>
      {scale && scale.min !== null && <div className="chart-color-legend">
        <span>{scale.min.toLocaleString("hu-HU", { maximumFractionDigits: 2 })}</span>
        <span className="chart-color-legend__gradient" style={{ background: scale.gradient }} />
        <span>{scale.max.toLocaleString("hu-HU", { maximumFractionDigits: 2 })}</span>
      </div>}
 </>
  );
}

export default function ChartPreview(props) {
  if (props.result.chartType === "radar") return <RadarPreview {...props} />;
  if (["line", "scatter"].includes(props.result.chartType)) return <CartesianPreview {...props} />;
  return <StandardChartPreview {...props} />;
}
