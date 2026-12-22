// v6.1.11 · «Cómo va tu negocio»: vendido (línea) y cobrado (barras) de los últimos 12 meses, en un solo eje de bolivianos.
(() => {
  const fuente = document.getElementById('datos-negocio');
  const lienzo = document.getElementById('grafico-meses');
  if (!fuente || !lienzo || typeof Chart === 'undefined') return;
  let meses;
  try { meses = JSON.parse(fuente.textContent); } catch { return; }
  const moneda = n => `Bs ${new Intl.NumberFormat('es-BO', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(n)}`;
  const ultimo = meses.length - 1;
  Chart.defaults.font.family = 'Segoe UI, Arial, sans-serif';
  Chart.defaults.color = '#69776f';
  new Chart(lienzo, {
    data: {
      labels: meses.map((m, i) => i === ultimo ? `${m.nombre} (en curso)` : m.nombre),
      datasets: [
        { type: 'bar', label: 'Cobrado', data: meses.map(m => m.cobrado), backgroundColor: '#2f6f9f', borderRadius: { topLeft: 4, topRight: 4 }, borderSkipped: 'bottom', maxBarThickness: 34, order: 2 },
        { type: 'line', label: 'Vendido', data: meses.map(m => m.vendido), borderColor: '#b86643', backgroundColor: '#b86643', borderWidth: 2, pointRadius: 4, pointHoverRadius: 6, pointBorderColor: '#fffefa', pointBorderWidth: 2, tension: 0.15, order: 1 }
      ]
    },
    options: {
      responsive: true, maintainAspectRatio: false, animation: !window.matchMedia('(prefers-reduced-motion: reduce)').matches,
      interaction: { mode: 'index', intersect: false },
      plugins: {
        legend: { position: 'bottom', labels: { usePointStyle: true } },
        tooltip: { callbacks: { label: c => `${c.dataset.label}: ${moneda(c.parsed.y)}`, afterBody: items => { const m = meses[items[0].dataIndex]; return `${m.pedidos} pedidos · ${m.clientes} clientes`; } } }
      },
      scales: { x: { grid: { display: false } }, y: { beginAtZero: true, grid: { color: '#ece8dc' }, ticks: { callback: n => new Intl.NumberFormat('es-BO').format(n) } } }
    }
  });
})();
