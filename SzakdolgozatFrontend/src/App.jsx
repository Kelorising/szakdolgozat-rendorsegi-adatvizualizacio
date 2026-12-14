import { lazy, Suspense, useCallback, useEffect, useRef, useState } from "react";
import ConfigPanel from "./components/ConfigPanel.jsx";
import ExportableChartPreview from "./components/ExportableChartPreview.jsx";
import HomePage from "./components/HomePage.jsx";
import DevicesPage from "./components/DevicesPage.jsx";
import DataCredibilityPage from "./components/DataCredibilityPage.jsx";
import starSchemaService, { errorMessage } from "./services/starSchemaService.js";
import { changeConfig, createConfig } from "./services/chartConfiguration.js";
import { aggregationLabels } from "./services/chartService.js";
import "./App.css";

const MapPreview = lazy(() => import("./components/MapPreview.jsx"));

const pageRoutes = {
  "#/kimutatas": "builder",
  "#/meroeszkozok": "devices",
  "#/adatok-hitelessege": "credibility",
};

const currentPage = () => pageRoutes[window.location.hash] ?? "home";

export default function App() {
  const [page, setPage] = useState(currentPage);
  const isAnalyticalPage = page === "home" || page === "builder";
  const [configOpen, setConfigOpen] = useState(true);
  const [schema, setSchema] = useState([]);
  const [schemaStatus, setSchemaStatus] = useState("loading");
  const [schemaError, setSchemaError] = useState("");
  const [schemaAttempt, setSchemaAttempt] = useState(0);
  const [chartConfig, setChartConfig] = useState(() => createConfig());
  const [queryStatus, setQueryStatus] = useState("idle");
  const [queryError, setQueryError] = useState("");
  const [result, setResult] = useState(null);
  const queryController = useRef(null);

  useEffect(() => {
    const navigate = () => {
      setPage(currentPage());
      setConfigOpen(true);
    };
    window.addEventListener("hashchange", navigate);
    return () => window.removeEventListener("hashchange", navigate);
  }, []);

  useEffect(() => {
    if (!isAnalyticalPage || schemaStatus !== "loading") return;
    const controller = new AbortController();
    starSchemaService.getSchema(controller.signal).then((facts) => {
      if (controller.signal.aborted) return;
      setSchema(facts);
      setChartConfig(createConfig(facts[0]));
      setSchemaStatus(facts.length ? "success" : "empty");
    }).catch((error) => {
      if (controller.signal.aborted) return;
      setSchemaError(errorMessage(error));
      setSchemaStatus("error");
    });
    return () => controller.abort();
  }, [schemaAttempt, isAnalyticalPage, schemaStatus]);

  useEffect(() => () => queryController.current?.abort(), []);

  function retrySchema() {
    setSchemaStatus("loading");
    setSchemaError("");
    setSchemaAttempt((value) => value + 1);
  }

  function handleConfigChange(field, value) {
    if (["barPaletteId", "mapPaletteId", "barColorMode"].includes(field)) {
      setChartConfig((current) => changeConfig(current, schema, field, value));
      return;
    }
    queryController.current?.abort();
    setChartConfig((current) => changeConfig(current, schema, field, value));
    setResult(null);
    setQueryError("");
    setQueryStatus("idle");
  }

  const runQuery = useCallback(async (config) => {
    queryController.current?.abort();
    const controller = new AbortController();
    queryController.current = controller;
    setQueryStatus("loading");
    setQueryError("");
    setResult(null);
    try {
      const response = await starSchemaService.executeQuery(config, controller.signal);
      if (controller.signal.aborted) return;
      setResult(response);
      setQueryStatus(response.chartType === "map" || response.rows.length ? "success" : "empty");
    } catch (error) {
      if (controller.signal.aborted) return;
      setQueryError(errorMessage(error));
      setQueryStatus("error");
    }
  }, []);

  const handleMapNavigate = useCallback((scope) => {
    const next = { ...chartConfig, map: scope };
    setChartConfig(next);
    void runQuery(next);
  }, [chartConfig, runQuery]);

  function openPreset(preset, loadedResult) {
    const config = structuredClone(preset.config);
    queryController.current?.abort();
    setChartConfig(config);
    setConfigOpen(true);
    setPage("builder");
    window.location.hash = "/kimutatas";
    if (loadedResult) {
      setResult(loadedResult);
      setQueryError("");
      setQueryStatus(loadedResult.chartType === "map" || loadedResult.rows.length ? "success" : "empty");
    } else {
      void runQuery(config);
    }
    window.scrollTo({ top: 0 });
  }

  const fact = schema.find((item) => item.id === chartConfig.factId);
  const category = fact?.dimensions.find((item) => item.id === chartConfig.xAxis.dimensionId)
    ?.columns.find((item) => item.id === chartConfig.xAxis.columnId);
  const measure = fact?.measures.find((item) => item.id === chartConfig.measure.measureId);
  const scatterSummary = [chartConfig.scatter?.xMeasure, chartConfig.scatter?.yMeasure].map(axis => {
    const label = fact?.measures.find(item => item.id === axis?.measureId)?.label;
    return label ? `${label} (${aggregationLabels[axis.aggregation] ?? axis.aggregation})` : "";
  }).filter(Boolean).join(" / ");
  const summary = [fact?.label, chartConfig.chartType === "map"
    ? fact?.mapLevels?.find((level) => level.id === chartConfig.map?.levelId)?.label : category?.label,
    chartConfig.chartType === "scatter" ? scatterSummary : chartConfig.chartType === "radar" ? `Radar · ${chartConfig.radarAxes?.length ?? 0} tengely`
      : chartConfig.ySource === "dimension" ? "Mérések száma, dimenziós bontásban" : measure?.label]
    .filter(Boolean).join(" · ");

  return (
    <div className="application">
      <header className="site-header">
        <div className="site-header__inner">
          <a className="site-title" href="#/">Közlekedési mérések</a>
          <span className="site-subtitle">Adatok és kimutatások</span>
        </div>
      </header>
      <nav className="main-navigation">
        <div className="main-navigation__inner">
          <a className={page === "home" ? "navigation-item navigation-item--active" : "navigation-item"} href="#/">Kezdőlap</a>
          <a className={page === "builder" ? "navigation-item navigation-item--active" : "navigation-item"} href="#/kimutatas">Kimutatás készítése</a>
          <a className={page === "devices" ? "navigation-item navigation-item--active" : "navigation-item"} href="#/meroeszkozok">Mérőeszközök bemutatása</a>
          <a className={page === "credibility" ? "navigation-item navigation-item--active" : "navigation-item"} href="#/adatok-hitelessege">Adatok hitelessége</a>
        </div>
      </nav>
      <main className="site-content">
        {isAnalyticalPage && schemaStatus === "loading" && <p className="application-status">Séma betöltése…</p>}
        {isAnalyticalPage && schemaStatus === "error" && <div className="application-status error-message">
          <p>{schemaError}</p>
          <button className="chart-configurator__button" onClick={retrySchema}>Újrapróbálás</button>
        </div>}
        {isAnalyticalPage && schemaStatus === "empty" && <p className="application-status">Nincs elérhető adatforrás.</p>}
        {isAnalyticalPage && schemaStatus === "success" && <>

          <div hidden={page !== "home"}><HomePage onOpen={openPreset} /></div>
          <section className="chart-builder" hidden={page !== "builder"}>
            <div className="page-heading">
              <h1>Kimutatás készítése</h1>
              <p>Itt tudsz személyre szabott kimutatást készíteni a közlekedési mérésekből. Többféle diagram és térkép, szűrés, csoportosítás és színpaletta áll rendelkezésedre.</p>
            </div>
            <section className="configuration-panel">
              <div className="configuration-panel__header">
                <div><h2>Beállítások</h2><p>{summary}</p></div>
                <button className="secondary-button"
                  onClick={() => setConfigOpen((value) => !value)}>
                  {configOpen ? "Beállítások elrejtése" : "Beállítások megjelenítése"}
                </button>
              </div>
              <div id="chart-settings" hidden={!configOpen}>
                <ConfigPanel schema={schema} chartConfig={chartConfig} onConfigChange={handleConfigChange}
                  onSubmit={(event) => { event.preventDefault(); void runQuery(chartConfig); }}
                  loading={queryStatus === "loading"} />
              </div>
            </section>
            <section className="chart-preview">
              {queryStatus === "idle" && <p className="chart-message">Itt fog megjelenni a kimutatásod az adatok kiválasztása, és a lekérdezés elindítása után.</p>}
              {queryStatus === "loading" && <p className="chart-message">Adatok betöltése…</p>}
              {queryStatus === "error" && <p className="chart-message error-message">{queryError}</p>}
              {queryStatus === "empty" && <p className="chart-message">A lekérdezés nem adott vissza adatot.</p>}
              {queryStatus === "success" && (result.chartType === "map"
                ? <Suspense fallback={<p>Térkép betöltése…</p>}><MapPreview result={result} onNavigate={handleMapNavigate} appearance={chartConfig.appearance} /></Suspense>
                : <ExportableChartPreview key={chartConfig.chartType} result={result} appearance={chartConfig.appearance} />)}
            </section>
          </section>
 </>}
        {page === "devices" && <DevicesPage />}
        {page === "credibility" && <DataCredibilityPage />}
      </main>
      <footer className="site-footer">Közlekedési mérések - Adatok és kimutatások</footer>
    </div>
  );
}
