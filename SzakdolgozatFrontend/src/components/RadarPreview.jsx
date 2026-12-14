import { useMemo } from "react";
import { Chart as ChartJS, RadialLinearScale, PointElement, LineElement, Filler, Tooltip, Legend } from "chart.js";
import { Radar } from "react-chartjs-2";
import { createRadarData } from "../services/radarService.js";
import { aggregationLabels } from "../services/chartService.js";

ChartJS.register(RadialLinearScale, PointElement, LineElement, Filler, Tooltip, Legend);

function compactAxisLabel(label, aggregation) {
  const suffix = ` · ${aggregationLabels[aggregation] ?? aggregation}`;
  const title = (label.endsWith(suffix) ? label.slice(0, -suffix.length) : label).replace(/ száma$/, "");
  return title.split(/\s+|(?<=-)/).reduce((lines, word) => {
    const last = lines.length - 1;
    if (last >= 0 && lines[last].length + word.length + 1 <= 20) lines[last] += ` ${word}`;
    else lines.push(word);
    return lines;
  }, []);
}

export default function RadarPreview({ result, appearance, compact = false }) {
  const data = useMemo(() => {
    const chart = createRadarData(result, appearance);
    return compact ? { ...chart, labels: chart.labels.map((label, index) =>
      compactAxisLabel(label, result.radarAxes[index].aggregation)) } : chart;
  }, [result, appearance, compact]);
  return <>
    {!compact && <h2 className="chart-preview__title">{result.factLabel} – Radar · {result.category.label}</h2>}
    {compact && <p className="chart-configurator__hint">Az értékek tengelyenként normalizálásra kerültek. (0-100)</p>}
    <div className={compact ? "chart-preview__canvas chart-preview__canvas--compact" : "chart-preview__canvas"}>
      <Radar data={data}
        options={{ responsive: true, maintainAspectRatio: false,
          scales: { r: { min: 0, max: 100,
            ticks: { stepSize: 20, color: "#465667" },
            pointLabels: { color: "#33465a", font: { size: compact || result.radarAxes.length > 10 ? 10 : 12 } },
            grid: { color: "#dce3ea" }, angleLines: { color: "#dce3ea" },
          } },
          plugins: { legend: { position: "bottom", labels: { color: "#33465a", boxWidth: 12 } },
            tooltip: { callbacks: { label: context => {
              const raw = context.dataset.originalValues[context.dataIndex];
              return `${context.dataset.label}: ${raw === null ? "Nincs érték" : raw.toLocaleString("hu-HU", { maximumFractionDigits: 2 })}`;
            } } },
          },
        }} />
    </div>
 </>;
}
