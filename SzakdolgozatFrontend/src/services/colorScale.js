export function createValueColorScale(rows, colors) {
  const values = rows.map((row) => row.value).filter((value) => typeof value === "number" && Number.isFinite(value));
  const min = values.length ? Math.min(...values) : null;
  const max = values.length ? Math.max(...values) : null;
  const color = (value) => {
    if (value === null || value === undefined || !Number.isFinite(value)) return "#dce1e6";
    const ratio = min === max ? 0.6 : Math.max(0, Math.min(1, (value - min) / (max - min)));
    const position = ratio * (colors.length - 1);
    const index = Math.min(Math.floor(position), colors.length - 2);
    const fraction = position - index;
    const channels = [1, 3, 5].map((offset) => {
      const start = parseInt(colors[index].slice(offset, offset + 2), 16);
      const end = parseInt(colors[index + 1].slice(offset, offset + 2), 16);
      return Math.round(start + (end - start) * fraction).toString(16).padStart(2, "0");
    });
    return `#${channels.join("")}`;
  };
  return { min, max, color, gradient: `linear-gradient(to right, ${colors.join(", ")})` };
}
