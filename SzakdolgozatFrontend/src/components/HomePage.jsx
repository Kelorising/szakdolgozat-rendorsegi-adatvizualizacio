import { useEffect, useState } from "react";
import ChartPreview from "./ChartPreview.jsx";
import { lazy, Suspense } from "react";
import { HOME_CHART_PRESETS } from "../config/homeChartPresets.js";
import { errorMessage } from "../services/starSchemaService.js";
import { loadHomeChart } from "../services/homeChartService.js";

const MapPreview = lazy(() => import("./MapPreview.jsx"));

function HomeChart({ preset, onOpen }) {
  const [loaded, setLoaded] = useState(null);
  const [year, setYear] = useState("");
  const [status, setStatus] = useState("loading");
  const [error, setError] = useState("");
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    loadHomeChart(preset, year, controller.signal).then((data) => {
      if (controller.signal.aborted) return;
      setLoaded(data);
      const response = data.result;
      setStatus((response?.chartType === "map" ? response.geography?.rows.length : response?.rows.length) ? "success" : "empty");
    }).catch((failure) => {
      if (controller.signal.aborted) return;
      setError(errorMessage(failure));
      setStatus("error");
    });
    return () => controller.abort();
  }, [preset, year, attempt]);

  const result = loaded?.result;
  const open = () => onOpen({ ...preset, config: loaded.config }, result);

  function selectYear(value) {
    setStatus("loading");
    setError("");
    setYear(value);
  }

  function retry() {
    setStatus("loading");
    setError("");
    setAttempt((value) => value + 1);
  }

  return (
    <article className="home-chart">
      <header className="home-chart__header">
        <h2 id={preset.id}>{preset.title}</h2>
        {preset.description && <p>{preset.description}</p>}
        {preset.selectYear && loaded?.years.length > 0 && <label className="home-chart__year">
          <span>Év</span>
          <select className="chart-configurator__select" value={loaded.year}
            disabled={status === "loading"} onChange={event => selectYear(event.target.value)}>
            {loaded.years.map(value => <option key={value} value={value}>{value}</option>)}
          </select>
        </label>}
      </header>
      <div className="home-chart__body">
        {status === "loading" && <p className="chart-message">Adatok betöltése…</p>}
        {status === "error" && <div className="chart-message error-message">
          <p>{error}</p><button className="secondary-button" onClick={retry}>Újrapróbálás</button>
        </div>}
        {status === "empty" && <p className="chart-message">Nincs megjeleníthető adat.</p>}
        {status === "success" && (result.chartType === "map"
          ? <Suspense fallback={<p>Térkép betöltése…</p>}>
            <MapPreview result={result} appearance={preset.config.appearance} compact />
          </Suspense>
          : <div className="home-chart__link" onClick={open}>
          <ChartPreview result={result} appearance={preset.config.appearance} compact />
        </div>)}
      </div>
      <footer className="home-chart__footer">
        <button className="text-button" disabled={status !== "success"} onClick={open}>
          Megnyitás az összeállítóban →
        </button>
      </footer>
    </article>
  );
}

export default function HomePage({ onOpen }) {
  return (
    <section className="home-page">
      <div className="page-heading">
        <h1>Közlekedési mérések</h1>
        <p>Alább látható a magyar utakon megfigyelhető állapotokról készült kimutatások sora.</p>
        <p>A diagramok tovább testre szabhatóak a szerkesztőben.</p>
      </div>
      <div className="home-chart-grid">
        {HOME_CHART_PRESETS.map((preset) => <HomeChart key={preset.id} preset={preset} onOpen={onOpen} />)}
      </div>
    </section>
  );
}
