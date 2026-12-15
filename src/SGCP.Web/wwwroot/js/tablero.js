(() => {
  const fuente = document.getElementById('datos-tablero');
  if (!fuente || typeof Chart === 'undefined') return;
  let d;
  try { d = JSON.parse(fuente.textContent); } catch { return; }
  const moneda = n => `Bs ${new Intl.NumberFormat('es-BO', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(n)}`;
  const fecha = iso => { const [y, m, dia] = iso.split('-').map(Number); return new Date(y, m - 1, dia); };
  const etiqueta = iso => fecha(iso).toLocaleDateString('es-BO', { day: 'numeric', month: 'short' });
  const sinMovimiento = (canvas, valores) => {
    if (valores.some(x => x !== 0)) return false;
    const aviso = document.createElement('p'); aviso.className = 'chart-vacio'; aviso.textContent = 'Sin movimientos en este periodo.';
    canvas.parentElement.append(aviso); return true;
  };
  Chart.defaults.font.family = 'Segoe UI, Arial, sans-serif';
  Chart.defaults.color = '#69776f';
  const opciones = { responsive: true, maintainAspectRatio: false, animation: !window.matchMedia('(prefers-reduced-motion: reduce)').matches,
    plugins: { legend: { position: 'bottom' }, tooltip: { callbacks: { label: c => `${c.dataset.label}: ${moneda(c.parsed.y)}` } } },
    scales: { x: { grid: { display: false } }, y: { beginAtZero: true, ticks: { callback: n => new Intl.NumberFormat('es-BO').format(n) } } } };
  const diario = document.getElementById('grafico-diario');
  if (diario && d.serie) {
    const datasets = [];
    if (d.cobrado) datasets.push({ type: 'bar', label: 'Cobrado', data: d.serie.map(x => x.cobrado), backgroundColor: d.serie.map(x => x.fecha === d.hoy ? '#174b3e' : '#8daa94'), borderRadius: 3, order: 2 });
    if (d.vendido) datasets.push({ type: 'line', label: 'Vendido', data: d.serie.map(x => x.vendido), borderColor: '#b86643', backgroundColor: '#b86643', pointRadius: d.serie.length > 90 ? 0 : 2, borderWidth: 2, tension: 0.12, order: 1 });
    new Chart(diario, { data: { labels: d.serie.map(x => etiqueta(x.fecha)), datasets }, options: opciones });
  }
  const estados = document.getElementById('grafico-estados');
  if (estados && d.pedidosPorEstado) {
    const valores = d.pedidosPorEstado.map(x => x.cantidad);
    const vacio = sinMovimiento(estados, valores);
    const centro = { id: 'totalPedidos', afterDraw(chart) { if (vacio) return; const { ctx, chartArea: a } = chart; if (!a) return; ctx.save(); ctx.textAlign = 'center'; ctx.fillStyle = '#102e28'; ctx.font = 'bold 30px Georgia'; ctx.fillText(valores.reduce((s, x) => s + x, 0), (a.left + a.right) / 2, (a.top + a.bottom) / 2 + 9); ctx.restore(); } };
    new Chart(estados, { type: 'doughnut', data: { labels: d.pedidosPorEstado.map(x => x.estado.replaceAll('_', ' ')), datasets: [{ data: valores, backgroundColor: ['#3f728d', '#a87725', '#8daa94', '#174b3e', '#a83a38'], borderColor: '#fffefa', borderWidth: 3 }] },
      options: { responsive: true, maintainAspectRatio: false, cutout: '72%', plugins: { legend: { display: false }, tooltip: { callbacks: { label: c => `${c.label}: ${c.parsed}` } } } }, plugins: [centro] });
  }
  const repartidores = document.getElementById('grafico-repartidores');
  if (repartidores && d.entregasPorRepartidor) {
    new Chart(repartidores, { type: 'bar', data: { labels: d.entregasPorRepartidor.map(x => x.nombre), datasets: [
      { label: 'Entregada', data: d.entregasPorRepartidor.map(x => x.entregadas), backgroundColor: '#174b3e' },
      { label: 'Pendiente', data: d.entregasPorRepartidor.map(x => x.pendientes), backgroundColor: '#8daa94' },
      { label: 'Observada', data: d.entregasPorRepartidor.map(x => x.observadas), backgroundColor: '#a83a38' }] },
      options: { responsive: true, maintainAspectRatio: false, indexAxis: 'y', scales: { x: { stacked: true, ticks: { precision: 0 }, beginAtZero: true }, y: { stacked: true, grid: { display: false } } }, plugins: { legend: { position: 'bottom' } } } });
  }
})();
