import { useEffect, useState } from "react";
import service, { errorMessage } from "../services/starSchemaService.js";
import { filterOperatorLabels, filterScope } from "../services/filterConfiguration.js";

function ValueCombobox({ factId, filter, onChange }) {
  const [open, setOpen] = useState(false);
  const [values, setValues] = useState([]);
  const [status, setStatus] = useState("idle");
  const [error, setError] = useState("");
  const [hasMore, setHasMore] = useState(false);
  useEffect(() => {
    if (!open) return;
    const controller = new AbortController();
    const timer = setTimeout(() => {
      setStatus("loading");
      service.getFilterValues(factId, filter.dimensionId, filter.columnId, filter.value, controller.signal)
        .then(data => {
          if (controller.signal.aborted) return;
          setValues(data.values); setHasMore(data.hasMore); setStatus("success");
        }).catch(failure => {
          if (!controller.signal.aborted) { setError(errorMessage(failure)); setStatus("error"); }
        });
    }, 250);
    return () => { clearTimeout(timer); controller.abort(); };
  }, [factId, filter.dimensionId, filter.columnId, filter.value, open]);
  function choose(value) { onChange(value); setOpen(false); }
  return <div className="filter-combobox" onBlur={event => {
    if (!event.currentTarget.contains(event.relatedTarget)) setOpen(false);
  }}>
    <div className="filter-combobox__input">
      <input className="chart-configurator__select"
        value={filter.value} required autoComplete="off"
        placeholder="Keresés vagy pontos érték…"
        onFocus={() => setOpen(true)} onChange={event => {
          onChange(event.target.value); setValues([]); setHasMore(false); setStatus("loading"); setOpen(true);
        }}
      />
      <button type="button" className="filter-combobox__toggle"
        onClick={() => setOpen(value => !value)}>▾</button>
    </div>
    {open && <div className="filter-combobox__dropdown">
      <div>
        {values.map(value => <div key={value} className="filter-combobox__option"
          onMouseDown={event => event.preventDefault()} onClick={() => choose(value)}>{value || "(üres szöveg)"}</div>)}
      </div>
      {status === "loading" && <p>Értékek betöltése…</p>}
      {status === "error" && <p className="error-message">{error}</p>}
      {status === "success" && !values.length && <p>Nincs találat. A beírt szöveg pontos egyezésként használható.</p>}
      {hasMore && <p>További értékekhez szűkítsd a keresést.</p>}
    </div>}
  </div>;
}

export default function FilterGroup({ side, fact, config, onChange }) {
  const scope = filterScope(config, fact, side);
  const filters = config.filters ?? [];
  const fields = scope.fields.filter(field => field.filterOperators?.length);
  const logic = config.filterGroupLogic?.[side] ?? config.filterLogic ?? "and";
  const update = (id, patch) => onChange("filters", filters.map(filter => filter.id === id ? { ...filter, ...patch } : filter));
  const initial = field => ({ columnId: field.id, dataType: field.dataType,
    operator: field.filterOperators[0], value: "", to: "" });
  return <fieldset className="chart-configurator__group">
    <legend>{side === "x" ? (config.chartType === "map" ? "Területi szűrés" : "Csoportosítás szűrése") : "Második adatválasztás szűrése"} – {scope.label}</legend>
    <div className="filter-logic-toggle" data-filter-group={side}>
      {[{ id: "and", label: "ÉS" }, { id: "or", label: "VAGY" }].map(mode =>
        <button key={mode.id} type="button" className={logic === mode.id ? "is-active" : undefined}
          onClick={() => onChange("filterGroupLogic", {
            x: config.filterGroupLogic?.x ?? config.filterLogic ?? "and",
            y: config.filterGroupLogic?.y ?? config.filterLogic ?? "and", [side]: mode.id,
          })}>{mode.label}</button>)}
    </div>
    {filters.filter(filter => filter.side === side).map(filter => {
      const field = fields.find(item => item.id === filter.columnId);
      if (!field) return null;
      const isRange = filter.operator === "between";
      return <div className="chart-filter" key={filter.id}>
        <label className="chart-configurator__field"><span>Szűrőmező</span>
          <select className="chart-configurator__select" value={filter.columnId}
            onChange={event => update(filter.id, initial(fields.find(item => item.id === event.target.value)))}>
            {fields.map(item => <option key={item.id} value={item.id}>{item.label}</option>)}
          </select>
        </label>
        <label className="chart-configurator__field"><span>Feltétel</span>
          <select className="chart-configurator__select" value={filter.operator}
            onChange={event => update(filter.id, { operator: event.target.value })}>
            {field.filterOperators.map(op => <option key={op} value={op}>{filterOperatorLabels[op] ?? op}</option>)}
          </select>
        </label>
        <div className="chart-configurator__field"><span>{isRange ? "Értéktartomány (határok beleértve)" : "Érték"}</span>
          {field.dataType === "string" ? <ValueCombobox key={field.id} factId={config.factId} filter={filter}
            onChange={value => update(filter.id, { value })} />
            : field.dataType === "boolean" ? <select className="chart-configurator__select" required
              value={filter.value} onChange={event => update(filter.id, { value: event.target.value })}>
              <option value="">Válassz…</option><option value="true">Igen</option><option value="false">Nem</option>
            </select> : <div className="chart-filter__range">
              <input className="chart-configurator__select" type={field.dataType === "date" ? "date" : "number"}
                 step="any" required={!isRange || !filter.to}
                value={filter.value} onChange={event => update(filter.id, { value: event.target.value })} />
              {isRange && <><span>–</span><input className="chart-configurator__select"
                type={field.dataType === "date" ? "date" : "number"} step="any"
                min={filter.value || undefined} required={!filter.value} value={filter.to}
                onChange={event => update(filter.id, { to: event.target.value })} /></>}
            </div>}
        </div>
        <button className="text-button" type="button" onClick={() => onChange("filters", filters.filter(item => item.id !== filter.id))}>Törlés</button>
      </div>;
    })}
    <button className="secondary-button" type="button" disabled={!fields.length || filters.length >= 20}
      onClick={() => onChange("filters", [...filters, { id: crypto.randomUUID(), side,
        dimensionId: scope.dimensionId, ...initial(fields[0]) }])}>Szűrés hozzáadása</button>
  </fieldset>;
}
