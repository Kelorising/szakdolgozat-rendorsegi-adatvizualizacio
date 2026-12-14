const chartTypes = {
  bar: { id: "bar", label: "Oszlop", queryType: "bar" },
  line: { id: "line", label: "Vonal", queryType: "line" },
  scatter: { id: "scatter", label: "Pontdiagram (XY)", queryType: "scatter" },
  radar: { id: "radar", label: "Radar", queryType: "bar" },
  pie: { id: "pie", label: "Kör", queryType: "pie" },
  doughnut: { id: "doughnut", label: "Gyűrű", queryType: "pie" },
  map: { id: "map", label: "Térkép", queryType: "map" },
};

export const getQueryChartType = (id = "bar") => chartTypes[id]?.queryType ?? id;

export const getRenderChartType = (id = "bar") => ["doughnut", "radar"].includes(id) ? id : getQueryChartType(id);

export function chartTypeOptions(includeMap) {
  return [
    { id: "axes", label: "Két tengelyes", options: [chartTypes.bar, chartTypes.line, chartTypes.scatter] },
    { id: "ratios", label: "Arányalapú", options: [chartTypes.pie, chartTypes.doughnut] },
    { id: "other", label: "Egyéb", options: [chartTypes.radar, ...(includeMap ? [chartTypes.map] : [])] },
  ];
}
