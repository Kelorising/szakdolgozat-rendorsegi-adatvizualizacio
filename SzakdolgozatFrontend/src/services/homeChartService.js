import service from "./starSchemaService.js";

export async function loadHomeChart(preset, selectedYear, signal) {
  const config = structuredClone(preset.config);
  let years = [];
  let year = null;
  if (preset.selectYear) {

    const available = await service.executeQuery({
      ...config, chartType: "bar", xAxis: { dimensionId: "datum", columnId: "ev" },
      measure: { measureId: "meresekSzama", aggregation: "count" }, filters: [],
    }, signal);
    years = available.rows.filter(row => row.value > 0 && Number.isInteger(row.category))
      .map(row => row.category).sort((a, b) => b - a);
    if (!years.length) return { result: null, config, years, year };
    year = years.includes(Number(selectedYear)) ? Number(selectedYear) : years[0];
    config.filters.push({
      id: "home-year", side: "x", dimensionId: "datum", columnId: "ev",
      dataType: "number", operator: "eq", value: String(year), to: "",
    });
  }
  const result = await service.executeQuery(config, signal);
  return { result, config, years, year };
}
