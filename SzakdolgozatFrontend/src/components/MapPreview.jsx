import { useEffect, useMemo, useRef, useState } from "react";
import L from "leaflet";
import "leaflet/dist/leaflet.css";
import { aggregationLabels } from "../services/chartService.js";
import { errorMessage } from "../services/starSchemaService.js";
import { createMapModel, formatMapNumber, getCountyBoundaries, getCountryBoundaries, nextMapScope } from "../services/mapService.js";

function popupContent(row, title, measureLabel, level, onNavigate) {
  const element = document.createElement("div");
  const heading = document.createElement("strong");
  heading.textContent = title;
  element.append(heading);
  const value = document.createElement("p");
  value.textContent = measureLabel + ": " + formatMapNumber(row?.value);
  element.append(value);
  if (row) {
    const count = document.createElement("p");
    count.textContent = "Mérések a csoportban: " + formatMapNumber(row.measurementCount);
    element.append(count);
    const next = nextMapScope(level, row);
    if (next && onNavigate) {
      const button = document.createElement("button");
      button.className = "secondary-button";
      button.textContent = level === "county" ? "Települések megtekintése" : "Mérési pontok megtekintése";
      button.onclick = () => onNavigate(next);
      element.append(button);
    }
  }
  return element;
}

export default function MapPreview({ result, onNavigate, appearance, compact = false }) {
  const container = useRef(null);
  const [boundaries, setBoundaries] = useState(null);
  const [countries, setCountries] = useState(null);
  const [error, setError] = useState("");
  const [attempt, setAttempt] = useState(0);
  const [tileError, setTileError] = useState(false);
  const geography = result.geography;
  const locationsOnly = geography.level === "point" && appearance?.mapPointMode === "location";
  const measureLabel = `${result.measure.label} · ${aggregationLabels[result.measure.aggregation] ?? result.measure.aggregation}`;
  const model = useMemo(() => boundaries ? createMapModel(result, boundaries, appearance) : null, [result, boundaries, appearance]);

  useEffect(() => {
    const controller = new AbortController();
    Promise.all([
      getCountyBoundaries(controller.signal),
      geography.level === "county" ? getCountryBoundaries(controller.signal) : Promise.resolve(null),
    ]).then(([countyData, countryData]) => {
      if (controller.signal.aborted) return;
      setBoundaries(countyData);
      setCountries(countryData);
    }).catch((failure) => {
      if (!controller.signal.aborted) setError(errorMessage(failure));
    });
    return () => controller.abort();
  }, [attempt, geography.level]);

  useEffect(() => {
    if (!model || !container.current) return;
    const isCounty = geography.level === "county";
    const map = L.map(container.current, {
      preferCanvas: !isCounty, scrollWheelZoom: false, attributionControl: !isCounty,
    });
    if (isCounty && countries) {
      const pane = map.createPane("countryBackground");
      pane.style.zIndex = "350";
      pane.style.pointerEvents = "none";
      L.geoJSON(countries, {
        pane: "countryBackground", interactive: false,
        style: { color: "#b4bec8", weight: 1, fillColor: "#e2e6ea", fillOpacity: 1 },
      }).addTo(map);
    }
    if (!isCounty) {
      const tiles = L.tileLayer(import.meta.env.VITE_MAP_TILE_URL || "https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors',
      }).addTo(map);
      tiles.on("tileerror", () => setTileError(true));
      map.attributionControl.addAttribution('<a href="https://ec.europa.eu/eurostat/web/gisco/geodata/statistical-units/territorial-units-statistics">Eurostat/GISCO 2024</a> · © EuroGeographics a közigazgatási határokhoz');
    }
    const regions = L.geoJSON(model.regions, {
      style: (feature) => ({
        color: "#526d82", weight: 1,
        fillColor: geography.level === "county" ? model.scale.color(feature.properties.row?.value) : "#edf1f4",
        fillOpacity: geography.level === "county" ? 1 : 0.12,
      }),
      onEachFeature: (feature, layer) => {
        if (geography.level !== "county") return;
        layer.bindPopup(() => popupContent(feature.properties.row, feature.properties.NUTS_NAME,
          measureLabel, geography.level, onNavigate));
        layer.bindTooltip(feature.properties.NUTS_NAME + ": " + formatMapNumber(feature.properties.row?.value));
      },
    }).addTo(map);
    const markers = L.featureGroup().addTo(map);
    for (const point of model.points) {
      L.circleMarker(point.position, { radius: 7, color: "#24455e", weight: 1,
        fillColor: locationsOnly ? "#2171b5" : point.color, fillOpacity: 0.85 })
        .bindPopup(() => popupContent(point, [point.county, point.settlement].filter(Boolean).join(" · ") || "Mérési pont",
          measureLabel, geography.level, onNavigate)).addTo(markers);
    }
    const bounds = model.points.length ? markers.getBounds() : regions.getBounds();
    const element = container.current;
    let frame;
    let previousWidth = 0;
    let previousHeight = 0;
    const fitVisibleMap = () => {
      const width = element.clientWidth;
      const height = element.clientHeight;
      if (!width || !height) {

        previousWidth = previousHeight = 0;
        return;
      }
      if (width === previousWidth && height === previousHeight) return;
      previousWidth = width;
      previousHeight = height;
      map.invalidateSize({ pan: false, animate: false });
      if (bounds.isValid()) map.fitBounds(bounds, {
        padding: [20, 20], maxZoom: geography.level === "point" ? 14 : 10, animate: false,
      });
      else map.setView([47.15, 19.4], 7, { animate: false });
    };
    const observer = new ResizeObserver(() => {
      cancelAnimationFrame(frame);
      frame = requestAnimationFrame(fitVisibleMap);
    });
    observer.observe(element);
    fitVisibleMap();
    return () => { cancelAnimationFrame(frame); observer.disconnect(); map.remove(); };
  }, [model, countries, geography.level, measureLabel, onNavigate, locationsOnly]);

  const rootScope = { levelId: "county", county: null, settlement: null };
  return (
    <div className={compact ? "map-preview map-preview--compact" : "map-preview"}>
      {!compact && <h2 className="chart-preview__title">{result.factLabel} – {measureLabel}</h2>}
      {!compact && onNavigate && <nav className="map-breadcrumbs">
        <button className="text-button" onClick={() => onNavigate(rootScope)}>Országos / vármegyék</button>
        {geography.county && <><span>›</span><button className="text-button"
          onClick={() => onNavigate({ levelId: "settlement", county: geography.county, settlement: null })}>{geography.county}</button></>}
        {geography.settlement && <><span>›</span><span>{geography.settlement}</span></>}
      </nav>}
      {!boundaries && !error && <p>Területhatárok betöltése…</p>}
      {error && <div className="error-message"><p>{error}</p><button className="secondary-button" onClick={() => {
        setError(""); setAttempt((value) => value + 1);
      }}>Újrapróbálás</button></div>}
      {model && <div className="map-preview__canvas" ref={container} />}
      {model && locationsOnly && <div className="map-legend">
        <span className="map-legend__location" />
        {model.points.length.toLocaleString("hu-HU")} rögzített mérési helyszín
      </div>}
      {model && !locationsOnly && <div className="map-legend">
        <span>{formatMapNumber(model.scale.min)}</span><span className="map-legend__gradient" style={{ background: model.scale.gradient }} />
        <span>{formatMapNumber(model.scale.max)}</span><span className="map-legend__missing" /> Nincs érték / nincs mérés
      </div>}
      {geography.level === "county" && <p className="map-preview__note">
        Határadatok: Eurostat/GISCO 2024 · <a href="https://ec.europa.eu/eurostat/web/gisco/geodata/statistical-units/territorial-units-statistics">vármegyék</a>, <a href="https://ec.europa.eu/eurostat/web/gisco/geodata/administrative-units/countries">országok</a> · © EuroGeographics
      </p>}
      {!geography.rows.length && <p>Nincs megjeleníthető adat ezen a területen és szinten.</p>}
      {!compact && <><p className="map-preview__note">
        {formatMapNumber(geography.totalMeasurements)} mérés a kiválasztott területen.
        {" "}{formatMapNumber(geography.excludedMeasurements)} mérés nem helyezhető el ezen a szinten.
        {" "}{formatMapNumber(geography.withoutCoordinates)} mérésnek nincs érvényes koordinátája.
      </p>
      {geography.level === "settlement" && <p className="map-preview__note">A jelölő az érvényes mérési koordináták számtani közepén van, nem hivatalos településközpont. Az érték a település minden méréséből számolódik.</p>}</>}
      {tileError && geography.level !== "county" && <p>Az alaptérkép egyes csempéi nem tölthetők be. Az adatréteg továbbra is használható.</p>}
      {model?.unmatched.length > 0 && <p className="error-message">Nem illeszthető terület: {model.unmatched.map((row) => row.county).join(", ")}. Az értékek a táblázatban elérhetők.</p>}
      {!compact && <details className="map-data-table">
        <summary>Adatok táblázatban ({geography.rows.length} csoport)</summary>
        <p>A táblázat csak az első 100 csoport eredményét mutatja.</p>
        <div className="map-data-table__scroll"><table>
          <thead><tr><th>Vármegye</th><th>Település / koordináta</th><th>{measureLabel}</th><th>Mérések</th><th>Részletek</th></tr></thead>
          <tbody>{geography.rows.slice(0, 100).map((row, index) => <tr key={index}>
            <td>{row.county ?? "Ismeretlen"}</td>
            <td>{row.settlement ?? "–"}{geography.level === "point" && ` (${row.latitude}, ${row.longitude})`}</td>
            <td>{formatMapNumber(row.value)}</td><td>{formatMapNumber(row.measurementCount)}</td>
            <td>{onNavigate && nextMapScope(geography.level, row) && <button className="text-button"
              onClick={() => onNavigate(nextMapScope(geography.level, row))}>Részletek →</button>}</td>
          </tr>)}</tbody>
        </table></div>
      </details>}
    </div>
  );
}
