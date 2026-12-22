// Sprint 6 · Tienda pública: filtros del catálogo, favoritos, «Mi selección», galería y compartir.
// Favoritos y selección viven en este navegador (localStorage); nada se envía hasta que la persona lo pide.
(() => {
  const cuerpo = document.body;
  const sesion = cuerpo.dataset.sesion;
  const negocio = cuerpo.dataset.negocio || '';
  const whatsapp = cuerpo.dataset.whatsapp || '';
  const formato = new Intl.NumberFormat('es-BO', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  const cantidadTexto = n => new Intl.NumberFormat('es-BO', { maximumFractionDigits: 3 }).format(n);
  const bs = n => 'Bs\u00A0' + formato.format(n);
  const normalizar = t => (t || '').normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase().trim();
  const leer = (clave, defecto) => { try { return JSON.parse(localStorage.getItem(clave)) ?? defecto; } catch { return defecto; } };
  const guardar = (clave, valor) => { try { localStorage.setItem(clave, JSON.stringify(valor)); } catch { /* sin almacenamiento: queda en memoria */ } };

  const toast = document.querySelector('[data-toast]');
  let temporizador;
  function avisar(texto) {
    if (!toast) return;
    toast.textContent = texto; toast.hidden = false;
    clearTimeout(temporizador); temporizador = setTimeout(() => { toast.hidden = true; }, 2600);
  }

  // ---------- Favoritos ----------
  let favoritos = leer('sgcp.favoritos', []).filter(x => typeof x === 'string');
  function pintarFavoritos() {
    document.querySelectorAll('[data-favorito]').forEach(b => b.setAttribute('aria-pressed', String(favoritos.includes(b.dataset.favorito))));
    document.querySelectorAll('[data-conteo-fav]').forEach(s => { s.textContent = String(document.querySelectorAll('[data-grilla] [data-producto]').length ? [...document.querySelectorAll('[data-grilla] [data-producto]')].filter(t => favoritos.includes(t.dataset.id)).length : favoritos.length); });
  }
  document.addEventListener('click', e => {
    const b = e.target.closest('[data-favorito]');
    if (!b) return;
    const id = b.dataset.favorito;
    favoritos = favoritos.includes(id) ? favoritos.filter(x => x !== id) : [...favoritos, id];
    guardar('sgcp.favoritos', favoritos);
    pintarFavoritos();
    avisar(favoritos.includes(id) ? 'Guardado en tus favoritos' : 'Quitado de tus favoritos');
    if (filtros.fav) aplicar();
  });

  // ---------- Mi selección ----------
  let seleccion = leer('sgcp.seleccion', []).filter(x => x && typeof x.id === 'string' && Number(x.cantidad) > 0);
  const panel = document.getElementById('seleccion');
  const fondo = document.querySelector('.t-seleccion-fondo');
  const lista = document.querySelector('[data-lista-seleccion]');
  const pie = document.querySelector('[data-pie-seleccion]');
  let antesDeAbrir = null;

  function datosDe(el) {
    return { id: el.dataset.id, nombre: el.dataset.nombre, precio: el.dataset.precio === '' ? null : Number(el.dataset.precio), unidad: el.dataset.unidad, foto: el.dataset.foto };
  }
  function pasoDe(unidad) { return unidad === 'kg' ? 0.5 : unidad === 'g' ? 100 : 1; }
  function agregar(producto, cantidad) {
    const item = seleccion.find(x => x.id === producto.id);
    if (item) { item.cantidad = Math.round((Number(item.cantidad) + cantidad) * 1000) / 1000; Object.assign(item, producto, { cantidad: item.cantidad }); }
    else seleccion.push({ ...producto, cantidad });
    guardar('sgcp.seleccion', seleccion);
    pintarSeleccion();
    avisar(`${producto.nombre}: ${cantidadTexto(cantidad)} ${producto.unidad} en tu selección`);
  }
  function enlaceSolicitud() {
    const valor = seleccion.map(x => `${x.id}:${x.cantidad}`).join(',');
    return '/Cotizaciones/Solicitar?seleccion=' + encodeURIComponent(valor);
  }
  function mensajeWhatsApp() {
    const lineas = seleccion.map(x => `• ${cantidadTexto(x.cantidad)} ${x.unidad} de ${x.nombre}`);
    const total = seleccion.reduce((s, x) => s + (x.precio ?? 0) * x.cantidad, 0);
    return `Hola ${negocio}, quiero consultar por estos productos:\n${lineas.join('\n')}` + (total > 0 ? `\nTotal de referencia: ${bs(total)}` : '');
  }
  function pintarSeleccion() {
    const cantidad = seleccion.length;
    document.querySelectorAll('[data-contador-seleccion]').forEach(c => { c.textContent = String(cantidad); c.hidden = cantidad === 0; });
    if (!lista) return;
    if (cantidad === 0) {
      lista.innerHTML = '<div class="t-seleccion-vacia"><h3>Tu selección está vacía</h3><p>Añade los productos que quieres pedir o consultar.</p><a class="button secondary" href="/#catalogo" data-cerrar-seleccion>Ver el catálogo</a></div>';
      if (pie) pie.hidden = true;
      return;
    }
    if (pie) pie.hidden = false;
    lista.innerHTML = '';
    seleccion.forEach(x => {
      const fila = document.createElement('div');
      fila.className = 't-item';
      const img = document.createElement('img'); img.src = x.foto || '/images/tienda/carne.svg'; img.alt = ''; img.width = 64; img.height = 48;
      const info = document.createElement('div');
      const nombre = document.createElement('strong'); nombre.textContent = x.nombre;
      const precio = document.createElement('small'); precio.textContent = x.precio == null ? 'Precio a consultar' : `${bs(x.precio)} por ${x.unidad}`;
      const cant = document.createElement('div'); cant.className = 't-item-cant';
      const input = document.createElement('input'); input.type = 'number'; input.inputMode = 'decimal'; input.min = String(pasoDe(x.unidad)); input.step = String(pasoDe(x.unidad)); input.value = String(x.cantidad);
      input.setAttribute('aria-label', `Cantidad de ${x.nombre} en ${x.unidad}`);
      input.addEventListener('change', () => { const v = Number(input.value); if (v > 0) { x.cantidad = v; guardar('sgcp.seleccion', seleccion); pintarTotales(); } else input.value = String(x.cantidad); });
      const unidad = document.createElement('span'); unidad.textContent = x.unidad;
      cant.append(input, unidad);
      info.append(nombre, precio, cant);
      const quitar = document.createElement('button'); quitar.type = 'button'; quitar.className = 't-item-quitar'; quitar.textContent = 'Quitar';
      quitar.setAttribute('aria-label', `Quitar ${x.nombre} de mi selección`);
      quitar.addEventListener('click', () => { seleccion = seleccion.filter(y => y.id !== x.id); guardar('sgcp.seleccion', seleccion); pintarSeleccion(); });
      fila.append(img, info, quitar);
      lista.append(fila);
    });
    pintarTotales();
  }
  function pintarTotales() {
    const total = seleccion.reduce((s, x) => s + (x.precio ?? 0) * x.cantidad, 0);
    document.querySelectorAll('[data-total-seleccion]').forEach(t => { t.textContent = bs(total); });
    document.querySelectorAll('[data-enviar-seleccion]').forEach(a => {
      a.href = 'conCuenta' in a.dataset ? '/Cuenta/IniciarSesion?returnUrl=' + encodeURIComponent(enlaceSolicitud()) : enlaceSolicitud();
    });
    // Quien crea su cuenta desde la selección vuelve a su solicitud ya con la sesión abierta.
    document.querySelectorAll('[data-registro-seleccion]').forEach(a => {
      a.href = '/Cuenta/Registro?returnUrl=' + encodeURIComponent(enlaceSolicitud());
    });
    document.querySelectorAll('[data-whatsapp-seleccion]').forEach(a => { a.href = `https://wa.me/${whatsapp}?text=${encodeURIComponent(mensajeWhatsApp())}`; });
  }
  function abrir() {
    if (!panel) return;
    antesDeAbrir = document.activeElement;
    panel.hidden = false; if (fondo) fondo.hidden = false;
    document.documentElement.style.overflow = 'hidden';
    panel.querySelector('.t-cerrar')?.focus();
  }
  function cerrar() {
    if (!panel || panel.hidden) return;
    panel.hidden = true; if (fondo) fondo.hidden = true;
    document.documentElement.style.overflow = '';
    antesDeAbrir?.focus?.();
  }
  document.addEventListener('click', e => {
    if (e.target.closest('[data-abrir-seleccion]')) { abrir(); return; }
    if (e.target.closest('[data-cerrar-seleccion]')) { cerrar(); return; }
    const boton = e.target.closest('[data-agregar]');
    if (!boton) return;
    const producto = boton.closest('[data-producto]');
    if (!producto) return;
    const datos = datosDe(producto);
    let cantidad = pasoDe(datos.unidad) === 100 ? 500 : 1;
    if ('conCantidad' in boton.dataset) {
      const v = Number(document.querySelector('[data-cantidad]')?.value);
      if (!(v > 0)) { avisar('Escribe una cantidad mayor que cero'); return; }
      cantidad = v;
    }
    agregar(datos, cantidad);
  });
  document.addEventListener('keydown', e => { if (e.key === 'Escape') cerrar(); });

  // ---------- Filtros del catálogo ----------
  const grilla = document.querySelector('[data-grilla]');
  const filtros = { texto: '', cat: '', disp: false, oferta: false, fav: false, orden: '' };
  const tarjetas = grilla ? [...grilla.querySelectorAll('[data-producto]')] : [];
  tarjetas.forEach((t, i) => { t.dataset.posicion = String(i); t.dataset.normal = normalizar(t.dataset.buscar); });
  function aplicar() {
    if (!grilla) return;
    const texto = normalizar(filtros.texto);
    const palabras = texto.split(/\s+/).filter(Boolean);
    const pasa = t => palabras.every(p => t.dataset.normal.includes(p)) && (!filtros.disp || t.dataset.disp === '1') && (!filtros.oferta || t.dataset.oferta === '1') && (!filtros.fav || favoritos.includes(t.dataset.id));
    let visibles = 0;
    const conteo = {};
    tarjetas.forEach(t => {
      const base = pasa(t);
      if (base) conteo[t.dataset.cat] = (conteo[t.dataset.cat] || 0) + 1;
      const ver = base && (!filtros.cat || t.dataset.cat === filtros.cat);
      t.hidden = !ver;
      if (ver) visibles++;
    });
    document.querySelectorAll('[data-conteo-cat]').forEach(s => { s.textContent = String(conteo[s.dataset.conteoCat] || 0); });
    const precio = t => t.dataset.precio === '' ? Infinity : Number(t.dataset.precio);
    const orden = [...tarjetas].sort((a, b) => {
      if (filtros.orden === 'precio') return precio(a) - precio(b);
      if (filtros.orden === 'precio-desc') return (b.dataset.precio === '' ? -1 : Number(b.dataset.precio)) - (a.dataset.precio === '' ? -1 : Number(a.dataset.precio));
      if (filtros.orden === 'nombre') return a.dataset.nombre.localeCompare(b.dataset.nombre, 'es');
      return Number(a.dataset.posicion) - Number(b.dataset.posicion);
    });
    orden.forEach(t => grilla.append(t));
    const resultado = document.querySelector('[data-resultado]');
    if (resultado) resultado.textContent = visibles === 1 ? '1 producto' : `${visibles} productos`;
    const vacio = document.querySelector('[data-sin-resultados]');
    if (vacio) vacio.hidden = visibles > 0;
    grilla.hidden = visibles === 0;
  }
  function marcarCategoria(cat) {
    filtros.cat = cat;
    document.querySelectorAll('[data-filtro-cat]').forEach(b => b.setAttribute('aria-pressed', String(b.dataset.filtroCat === cat)));
    aplicar();
  }
  document.querySelector('[data-filtro-texto]')?.addEventListener('input', e => { filtros.texto = e.target.value; aplicar(); });
  document.querySelector('[data-filtro-orden]')?.addEventListener('change', e => { filtros.orden = e.target.value; aplicar(); });
  document.querySelectorAll('[data-filtro-cat]').forEach(b => b.addEventListener('click', () => marcarCategoria(b.dataset.filtroCat)));
  document.querySelectorAll('[data-ir-categoria]').forEach(b => b.addEventListener('click', () => {
    marcarCategoria(b.dataset.irCategoria);
    document.getElementById('catalogo')?.scrollIntoView({ behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' });
  }));
  document.querySelector('[data-filtro-disp]')?.addEventListener('click', e => { filtros.disp = !filtros.disp; e.currentTarget.setAttribute('aria-pressed', String(filtros.disp)); aplicar(); });
  document.querySelector('[data-filtro-oferta]')?.addEventListener('click', e => { filtros.oferta = !filtros.oferta; e.currentTarget.setAttribute('aria-pressed', String(filtros.oferta)); aplicar(); });
  document.querySelector('[data-filtro-fav]')?.addEventListener('click', e => { filtros.fav = !filtros.fav; e.currentTarget.setAttribute('aria-pressed', String(filtros.fav)); aplicar(); });
  document.querySelector('[data-limpiar-filtros]')?.addEventListener('click', () => {
    filtros.texto = ''; filtros.disp = false; filtros.oferta = false; filtros.fav = false;
    const t = document.querySelector('[data-filtro-texto]'); if (t) t.value = '';
    document.querySelector('[data-filtro-disp]')?.setAttribute('aria-pressed', 'false');
    document.querySelector('[data-filtro-fav]')?.setAttribute('aria-pressed', 'false');
    document.querySelector('[data-filtro-oferta]')?.setAttribute('aria-pressed', 'false');
    marcarCategoria('');
  });

  // ---------- Ficha: cantidad, galería y compartir ----------
  const cantidadInput = document.querySelector('[data-cantidad]');
  if (cantidadInput) {
    const paso = Number(cantidadInput.step) || 1;
    const cambiar = d => { const v = Math.max(paso, Math.round(((Number(cantidadInput.value) || 0) + d * paso) * 1000) / 1000); cantidadInput.value = String(v); };
    document.querySelector('[data-menos]')?.addEventListener('click', () => cambiar(-1));
    document.querySelector('[data-mas]')?.addEventListener('click', () => cambiar(1));
  }
  const principal = document.querySelector('[data-galeria-principal]');
  document.querySelectorAll('[data-galeria-foto]').forEach(b => b.addEventListener('click', () => {
    if (principal) principal.src = b.dataset.galeriaFoto;
    document.querySelectorAll('[data-galeria-foto]').forEach(x => x.setAttribute('aria-pressed', String(x === b)));
  }));
  document.querySelector('[data-compartir]')?.addEventListener('click', async e => {
    const titulo = e.currentTarget.dataset.titulo;
    const url = location.origin + location.pathname;
    if (navigator.share) { try { await navigator.share({ title: titulo, text: `${titulo} · ${negocio}`, url }); return; } catch { return; } }
    window.open(`https://wa.me/?text=${encodeURIComponent(`${titulo} · ${negocio}\n${url}`)}`, '_blank', 'noopener');
  });

  pintarFavoritos();
  pintarSeleccion();
  aplicar();
  if (sesion === 'comprador' && new URLSearchParams(location.search).has('seleccion')) abrir();
})();
