export function lineDimensions(fact) {
  return (fact?.dimensions ?? []).map(dimension => ({ ...dimension,
    columns: dimension.columns.filter(column => ["number", "date"].includes(column.dataType)),
  })).filter(dimension => dimension.columns.length > 0);
}

export const scatterMeasures = fact => fact?.measures ?? [];

export function createScatterSelection(fact) {
  const measures = scatterMeasures(fact);
  const select = measure => ({ measureId: measure?.id ?? "", aggregation: measure?.defaultAggregation ?? "" });
  return { xMeasure: select(measures[0]), yMeasure: select(measures[1] ?? measures[0]) };
}
