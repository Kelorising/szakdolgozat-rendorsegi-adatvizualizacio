export function createChartPng(canvas) {
  if (!canvas || !canvas.width || !canvas.height) {
    return Promise.reject(new Error("A diagram még nem áll készen az exportálásra."));
  }
  return new Promise((resolve, reject) => {
    canvas.toBlob(blob => {
      if (blob) resolve(blob);
      else reject(new Error("Nem sikerült elkészíteni a diagram képét."));
    }, "image/png");
  });
}

export function downloadBlob(blob, filename) {
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = filename;
  document.body.append(link);
  try {
    link.click();
  } finally {
    link.remove();

    setTimeout(() => URL.revokeObjectURL(url), 60000);
  }
}
