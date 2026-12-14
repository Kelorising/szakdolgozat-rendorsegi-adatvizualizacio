import { useRef, useState } from "react";
import ChartPreview from "./ChartPreview.jsx";
import { createChartPng, downloadBlob } from "../services/chartExport.js";
import { errorMessage } from "../services/starSchemaService.js";

export default function ExportableChartPreview(props) {
  const preview = useRef(null);
  const [exporting, setExporting] = useState(false);
  const [error, setError] = useState("");

  async function exportPng() {
    setExporting(true);
    setError("");
    try {
      const blob = await createChartPng(preview.current?.querySelector("canvas"));
      downloadBlob(blob, "diagram.png");
    } catch (cause) {
      setError(errorMessage(cause));
    } finally {
      setExporting(false);
    }
  }

  return <>
    <div className="chart-export__toolbar">
      <button type="button" className="secondary-button" onClick={exportPng} disabled={exporting}>
        {exporting ? "Kép készítése…" : "Letöltés PNG-ként"}
      </button>
    </div>
    {error && <p className="error-message">{error}</p>}
    <div ref={preview}><ChartPreview {...props} /></div>
 </>;
}
