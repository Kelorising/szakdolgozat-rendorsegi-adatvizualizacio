import { aggregationLabels } from "../services/chartService.js";

export default function RadarAxesPanel({ fact, axes = [], onChange }) {
  const update = (id, patch) => onChange("radarAxes", axes.map(axis => axis.id === id ? { ...axis, ...patch } : axis));
  return <fieldset className="chart-configurator__group">
    <legend>Radar tengelyei ({axes.length})</legend>
    {axes.map((axis, index) => {
      const measure = fact?.measures.find(item => item.id === axis.measureId);
      return <div className="radar-axis" key={axis.id}>
        <label className="chart-configurator__field"><span>{index + 1}. tengely – Mérőszám</span>
          <select className="chart-configurator__select" value={axis.measureId} onChange={event => {
            const next = fact.measures.find(item => item.id === event.target.value);
            update(axis.id, { measureId: next.id, aggregation: next.defaultAggregation });
          }}>
            {(fact?.measures ?? []).map(item => <option key={item.id} value={item.id}>{item.label}</option>)}
          </select>
        </label>
        <label className="chart-configurator__field"><span>Aggregáció</span>
          <select className="chart-configurator__select" value={axis.aggregation}
            onChange={event => update(axis.id, { aggregation: event.target.value })}>
            {(measure?.allowedAggregations ?? []).map(op => <option key={op} value={op}>{aggregationLabels[op] ?? op}</option>)}
          </select>
        </label>
        <button className="text-button" type="button"
          onClick={() => onChange("radarAxes", axes.filter(item => item.id !== axis.id))}>Törlés</button>
      </div>;
    })}
    <button className="secondary-button" type="button" disabled={!fact?.measures.length} onClick={() => {
      const measure = fact.measures[0];
      onChange("radarAxes", [...axes, { id: crypto.randomUUID(), measureId: measure.id, aggregation: measure.defaultAggregation }]);
    }}>Tengely hozzáadása</button>
    <p className="chart-configurator__hint">Radardiagramhoz minimum 3 tengely választása szükséges.</p>
  </fieldset>;
}
