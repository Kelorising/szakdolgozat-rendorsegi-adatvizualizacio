import { aggregationLabels, getBarColorMode } from "../services/chartService.js";
import { barPalettes, mapPalettes, getPalette } from "../config/colorPalettes.js";
import FilterGroup from "./FilterGroup.jsx";
import { chartTypeOptions, getQueryChartType } from "../config/chartTypes.js";
import RadarAxesPanel from "./RadarAxesPanel.jsx";
import { lineDimensions, scatterMeasures } from "../services/cartesianConfiguration.js";

function SelectField({ label, value, onChange, options, disabled }) {
  return (
    <label className="chart-configurator__field">
      <span>{label}</span>
      <select className="chart-configurator__select" value={value}
        onChange={(event) => onChange(event.target.value)} disabled={disabled || !options.length}>
        {!options.length && <option value="">Nincs elérhető választás</option>}
        {options.map((option) => option.options
          ? <optgroup key={option.id} label={option.label}>
            {option.options.map(item => <option key={item.id} value={item.id}>{item.label}</option>)}
          </optgroup>
          : <option key={option.id} value={option.id}>{option.label}</option>)}
      </select>
    </label>
  );
}

export default function ConfigPanel({ schema, chartConfig, onConfigChange, onSubmit, loading }) {
  const fact = schema.find((item) => item.id === chartConfig.factId);
  const xDimension = fact?.dimensions.find((item) => item.id === chartConfig.xAxis.dimensionId);
  const yDimension = fact?.dimensions.find((item) => item.id === chartConfig.yAxis.dimensionId);
  const measure = fact?.measures.find((item) => item.id === chartConfig.measure.measureId);
  const isMap = chartConfig.chartType === "map";
  const isRadar = chartConfig.chartType === "radar";
  const isLine = chartConfig.chartType === "line";
  const isScatter = chartConfig.chartType === "scatter";
  const isPie = getQueryChartType(chartConfig.chartType) === "pie";
  const paletteField = isMap ? "mapPaletteId" : "barPaletteId";
  const palette = getPalette(chartConfig.chartType, chartConfig.appearance?.[paletteField]);
  const dimensions = isLine ? lineDimensions(fact) : (fact?.dimensions ?? []).filter((item) => !isPie || !item.isMultiValued);
  const measures = (fact?.measures ?? []).filter((item) => !isPie || item.allowedAggregations.includes("count"));
  const field = (name) => (value) => onConfigChange(name, value);

  return (
    <form className="chart-configurator" onSubmit={onSubmit}>
      <fieldset className="chart-configurator__group">
        <legend>Alapbeállítások</legend>
        <div className="chart-configurator__row">
          <SelectField label="Adatforrás" value={chartConfig.factId} options={schema} onChange={field("factId")} />
          <SelectField label="Diagram típusa" value={chartConfig.chartType ?? "bar"}
            options={chartTypeOptions(Boolean(fact?.mapLevels?.length))}
            onChange={field("chartType")} />
        </div>
      </fieldset>
      <fieldset className="chart-configurator__group">
        <legend>Színezés</legend>
        <div className="chart-configurator__row">
          <SelectField label="Színpaletta" value={palette.id}
            options={isMap ? mapPalettes : barPalettes} onChange={field(paletteField)} />
          <div className="chart-configurator__palette">
            {palette.colors.map((color, index) => <span key={index} style={{ backgroundColor: color }} />)}
          </div>
        </div>
        {chartConfig.chartType === "bar" && <fieldset className="chart-configurator__color-modes">
          <legend>Színezés módja</legend>
          {[
            { id: "single", label: "Azonos oszlopszínek" },
            { id: "sequence", label: "Paletta sorrendje szerinti színezés" },
            { id: "value", label: "Érték szerinti színezés" },
          ].map((mode) => <label className="chart-configurator__radio" key={mode.id}>
            <input type="radio" name="barColorMode" value={mode.id}
              checked={getBarColorMode(chartConfig.appearance) === mode.id}
              onChange={() => onConfigChange("barColorMode", mode.id)} />
            {mode.label}
          </label>)}
        </fieldset>}
      </fieldset>
      <fieldset className="chart-configurator__group" hidden={isMap}>
        <legend>Csoportosítás</legend>
        <div className="chart-configurator__row">
          <SelectField label="Dimenzió" value={chartConfig.xAxis.dimensionId}
            options={dimensions} onChange={field("xDimension")} />
          <SelectField label="Oszlop" value={chartConfig.xAxis.columnId}
            options={(isLine ? dimensions.find(item => item.id === chartConfig.xAxis.dimensionId)?.columns : xDimension?.columns) ?? []} onChange={field("xColumn")} />
        </div>
      </fieldset>
      {isScatter && <fieldset className="chart-configurator__group">
        <legend>Pontdiagram (XY) tengelyei</legend>
        {[{ id: "xMeasure", label: "X", measureField: "scatterX", aggregationField: "scatterXAggregation" },
          { id: "yMeasure", label: "Y", measureField: "scatterY", aggregationField: "scatterYAggregation" }].map(axis => {
          const selection = chartConfig.scatter?.[axis.id];
          const selectedMeasure = fact?.measures.find(item => item.id === selection?.measureId);
          return <div className="chart-configurator__row chart-configurator__row--spaced" key={axis.id}>
            <SelectField label={`${axis.label} tengely mérőszáma`} value={selection?.measureId ?? ""}
              options={scatterMeasures(fact)} onChange={field(axis.measureField)} />
            <SelectField label={`${axis.label} tengely aggregációja`} value={selection?.aggregation ?? ""}
              options={(selectedMeasure?.allowedAggregations ?? []).map(op => ({ id: op, label: aggregationLabels[op] ?? op }))}
              onChange={field(axis.aggregationField)} />
          </div>;
        })}
        <p className="chart-configurator__hint">Egy pont egy csoportot jelent. Az X és Y érték ugyanazon szűrt mérésekből számolódik.
          A csoport neve és a mérések száma az egérmutatóval leolvasható. A hiányzó összesített koordinátájú csoportok nem jelennek meg.</p>
      </fieldset>}
      {!isMap && <FilterGroup side="x" fact={fact} config={chartConfig} onChange={onConfigChange} />}
      {isMap && <fieldset className="chart-configurator__group">
        <legend>Területi csoportosítás</legend>
        <SelectField label="Térképes szint" value={chartConfig.map?.levelId ?? "county"}
          options={fact?.mapLevels ?? []} onChange={field("mapLevel")} />
        {chartConfig.map?.county && <p className="chart-configurator__hint">
          Terület: {chartConfig.map.county}{chartConfig.map.settlement ? " · " + chartConfig.map.settlement : ""}
          {" "}<button className="text-button" type="button" onClick={() => onConfigChange("map",
            { levelId: "county", county: null, settlement: null })}>Szűrés törlése</button>
        </p>}
      </fieldset>}
      {isMap && <FilterGroup side="x" fact={fact} config={chartConfig} onChange={onConfigChange} />}
      {isRadar && <RadarAxesPanel fact={fact} axes={chartConfig.radarAxes} onChange={onConfigChange} />}
      <fieldset className="chart-configurator__group" hidden={isRadar || isScatter}>
        <legend>Második adatválasztás</legend>
        <div className="chart-configurator__row">
          <SelectField label="Adat jellege" value={chartConfig.ySource} disabled={isMap}
            options={isPie || isMap ? [{ id: "measure", label: "Mérőszám" }] : [{ id: "measure", label: "Mérőszám" }, { id: "dimension", label: "Dimenzió" }]}
            onChange={field("ySource")} />
          {chartConfig.ySource === "dimension" ? <>
            <SelectField label="Dimenzió" value={chartConfig.yAxis.dimensionId}
              options={fact?.dimensions ?? []} onChange={field("yDimension")} />
            <SelectField label="Oszlop" value={chartConfig.yAxis.columnId}
              options={yDimension?.columns ?? []} onChange={field("yColumn")} />
 </> : <>
            <SelectField label="Mérőszám" value={chartConfig.measure.measureId}
              options={measures} onChange={field("measureId")} />
            <SelectField label="Aggregáció" value={chartConfig.measure.aggregation}
              options={(measure?.allowedAggregations ?? []).map((id) => ({
                id, label: aggregationLabels[id] ?? id,
              }))} onChange={field("aggregation")} />
 </>}
        </div>
      </fieldset>
      <FilterGroup side="y" fact={fact} config={chartConfig} onChange={onConfigChange} />
      <button className="chart-configurator__button" type="submit"
        disabled={loading || !fact || (isRadar && chartConfig.radarAxes.length < 3)}>
        {loading ? "Lekérdezés folyamatban…" : "Lekérdezés"}
      </button>
    </form>
  );
}
