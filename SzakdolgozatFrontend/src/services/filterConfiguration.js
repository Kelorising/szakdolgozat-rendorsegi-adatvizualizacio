export const filterOperatorLabels = { eq: "Egyenlő", lt: "Kisebb mint", gt: "Nagyobb mint", between: "Tól–ig" };

export function filterScope(config, fact, side) {
  const dimensionId = side === "x" ? (config.chartType === "map" ? fact?.mapFilterDimensionId : config.xAxis.dimensionId)
    : config.ySource === "dimension" ? config.yAxis.dimensionId : "fact";
  const dimension = fact?.dimensions.find(item => item.id === dimensionId);
  return { dimensionId, label: dimension?.label ?? "Mérési adatok",
    fields: dimensionId === "fact" ? fact?.filterFields ?? [] : dimension?.columns ?? [] };
}

export function toRequestFilters(config) {
  return (config.filters ?? []).map(filter => {
    const convert = value => filter.dataType === "number" ? Number(value)
      : filter.dataType === "boolean" ? value === "true" : value;
    return { ...(filter.side ? { group: filter.side } : {}), dimensionId: filter.dimensionId, columnId: filter.columnId, operator: filter.operator,
      value: filter.operator === "between"
        ? { from: filter.value === "" ? null : convert(filter.value), to: filter.to === "" ? null : convert(filter.to) }
        : convert(filter.value) };
  });
}
