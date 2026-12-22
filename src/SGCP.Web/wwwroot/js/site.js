(() => {
  // Contadores del menú (stock bajo, …): se piden después de cargar la página y se muestran junto a cada opción.
  const enlacesMenu = document.querySelectorAll('#navegacion a[data-ruta]');
  if (enlacesMenu.length) {
    fetch('/Contadores', { credentials: 'same-origin', headers: { Accept: 'application/json' } })
      .then(r => r.ok ? r.json() : {})
      .then(c => enlacesMenu.forEach(a => {
        const n = c[a.dataset.ruta];
        if (!n) return;
        const b = document.createElement('b');
        b.className = 'nav-badge';
        b.textContent = n > 99 ? '99+' : String(n);
        b.setAttribute('aria-label', n + ' pendientes');
        a.appendChild(b);
      }))
      .catch(() => {});
  }
  const toggle = document.querySelector('.menu-toggle');
  const sidebar = document.getElementById('navegacion');
  const shade = document.getElementById('sombra');
  function menu(open) { if (!sidebar || !toggle || !shade) return; sidebar.classList.toggle('open', open); toggle.setAttribute('aria-expanded', String(open)); shade.hidden = !open; if (!open) toggle.focus(); }
  toggle?.addEventListener('click', () => menu(!sidebar.classList.contains('open')));
  shade?.addEventListener('click', () => menu(false));
  document.addEventListener('keydown', e => { if (e.key === 'Escape' && sidebar?.classList.contains('open')) menu(false); });
  document.querySelectorAll('.show-password').forEach(b => b.addEventListener('click', () => { const input = b.previousElementSibling; input.type = input.type === 'password' ? 'text' : 'password'; b.textContent = input.type === 'password' ? 'Ver' : 'Ocultar'; b.setAttribute('aria-label', input.type === 'password' ? 'Mostrar contraseña' : 'Ocultar contraseña'); }));
  // M-05: importes con el formato boliviano (1.030,00), igual que las fichas.
  const formatoBs = new Intl.NumberFormat('es-BO', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  const bolivianos = n => formatoBs.format(n).replace('-', '−');
  const rows = document.getElementById('detalles');
  function calcular() {
    if (!rows) return;
    let total = 0;
    [...rows.children].forEach((row, index) => {
      row.querySelectorAll('[data-prop]').forEach(input => input.name = `Detalles[${index}].${input.dataset.prop}`);
      const select = row.querySelector('select'); select.id = `producto-${index}`; const etiqueta = row.querySelector('label'); etiqueta.htmlFor = row.querySelector('.buscador-lista input')?.id || select.id; etiqueta.textContent = `Producto ${index + 1}`; row.querySelector('.buscador-lista input')?.setAttribute('aria-label', etiqueta.textContent);
      const subtotal = Number(row.querySelector('[data-prop="Cantidad"]').value) * Number(row.querySelector('[data-prop="PrecioUnitario"]').value);
      row.querySelector('.subtotal').textContent = bolivianos(Number.isFinite(subtotal) ? subtotal : 0); total += Number.isFinite(subtotal) ? Math.round((subtotal + Number.EPSILON) * 100) / 100 : 0;
      row.querySelector('.remove-row').disabled = rows.children.length === 1;
    });
    document.getElementById('total-cotizacion').textContent = bolivianos(total);
  }
  rows?.addEventListener('input', calcular);
  rows?.addEventListener('change', e => {
    if (e.target.matches('.producto-select')) { const option = e.target.selectedOptions[0]; const row = e.target.closest('tr'); row.querySelector('[data-prop="Unidad"]').value = option.dataset.unidad || ''; row.querySelector('[data-prop="PrecioUnitario"]').value = option.dataset.precio || ''; }
    calcular();
  });
  rows?.addEventListener('click', e => { if (e.target.matches('.remove-row') && rows.children.length > 1) { e.target.closest('tr').remove(); calcular(); } });
  document.getElementById('agregar-detalle')?.addEventListener('click', () => { if (rows.children.length >= 100) return; const row = rows.children[0].cloneNode(true); row.querySelector('select').value = ''; row.querySelector('[data-prop="Cantidad"]').value = '1'; row.querySelector('[data-prop="PrecioUnitario"]').value = ''; row.querySelector('[data-prop="Unidad"]').value = ''; rows.append(row); prepararBuscadoresFila(row); calcular(); row.querySelector('.buscador-lista input, select:not([hidden])')?.focus(); });
  calcular();
  const costo = document.getElementById('CostoReferencia'), precio = document.getElementById('PrecioVenta'), margen = document.getElementById('margen-preview');
  function actualizarMargen() { if (!costo || !precio || !margen) return; const diferencia = Number(precio.value) - Number(costo.value); margen.textContent = `Bs ${bolivianos(diferencia)} por unidad`; margen.style.color = diferencia <= 0 ? '#a83a38' : '#285c49'; }
  costo?.addEventListener('input', actualizarMargen); precio?.addEventListener('input', actualizarMargen); actualizarMargen();
  document.querySelectorAll('form[method="post"]').forEach(form => form.addEventListener('submit', () => { const button = form.querySelector('button[type="submit"], button:not([type])'); if (button && form.checkValidity()) { setTimeout(() => { button.disabled = true; button.textContent = 'Procesando…'; }, 0); } }));
})();

// Sprint 2 · editores de filas genéricos (previsiones y resultados de producción) y neto del pesaje.
(() => {
  function renumerar(cuerpo) {
    [...cuerpo.children].forEach((fila, i) => {
      fila.querySelectorAll('[data-prop]').forEach(c => c.name = `${cuerpo.dataset.filas}[${i}].${c.dataset.prop}`);
      const quitar = fila.querySelector('.remove-row'); if (quitar) quitar.disabled = cuerpo.children.length === 1;
    });
  }
  document.querySelectorAll('[data-filas]').forEach(cuerpo => {
    cuerpo.addEventListener('click', e => { if (e.target.matches('.remove-row') && cuerpo.children.length > 1) { e.target.closest('tr').remove(); renumerar(cuerpo); } });
    cuerpo.addEventListener('change', e => {
      const opcion = e.target.matches('select') ? e.target.selectedOptions[0] : null;
      const unidad = e.target.closest('tr')?.querySelector('[data-prop="Unidad"]');
      if (opcion && unidad && opcion.dataset.unidad) unidad.value = opcion.dataset.unidad;
    });
    renumerar(cuerpo);
  });
  document.querySelectorAll('[data-agregar-fila]').forEach(boton => boton.addEventListener('click', () => {
    const cuerpo = document.getElementById(boton.dataset.agregarFila);
    if (!cuerpo || cuerpo.children.length >= 100) return;
    const fila = cuerpo.children[0].cloneNode(true);
    fila.querySelectorAll('input:not([readonly]), select').forEach(c => { if (c.tagName === 'SELECT') c.value = ''; else if (c.type !== 'datetime-local' && c.type !== 'number') c.value = ''; });
    cuerpo.append(fila); prepararBuscadoresFila(fila); renumerar(cuerpo); fila.querySelector('select:not([hidden]), input:not([type=hidden])')?.focus();
  }));
  const lote = document.getElementById('lote-pesaje'), unidad = document.getElementById('unidad-pesaje');
  const bruto = document.getElementById('peso-bruto'), tara = document.getElementById('peso-tara'), neto = document.getElementById('peso-neto');
  function actualizarNeto() {
    if (!bruto || !tara || !neto) return;
    if (bruto.value === '' || tara.value === '') { neto.textContent = 'Completa bruto y tara'; return; }
    const valor = Number(bruto.value) - Number(tara.value);
    neto.textContent = `${valor.toFixed(3)} ${unidad?.value || ''}`; neto.style.color = valor <= 0 ? '#a83a38' : '#285c49';
  }
  // S-B: un lote por unidad no se pesa, se cuenta. Se ocultan bruto, tara y neto y aparece la cantidad entera.
  const campoCantidad = document.getElementById('campo-cantidad'), cantidad = document.getElementById('cantidad-pesaje');
  function formaDePesaje() {
    if (!campoCantidad || !cantidad) return;
    const porUnidad = unidad?.value === 'unidad';
    campoCantidad.hidden = !porUnidad; cantidad.disabled = !porUnidad; cantidad.required = porUnidad;
    document.querySelectorAll('[data-solo-peso]').forEach(c => {
      c.hidden = porUnidad;
      c.querySelectorAll('input').forEach(i => { i.disabled = porUnidad; });
    });
  }
  lote?.addEventListener('change', () => { const u = lote.selectedOptions[0]?.dataset.unidad; if (u && unidad) unidad.value = u; formaDePesaje(); actualizarNeto(); });
  if (lote && unidad && lote.selectedOptions[0]?.dataset.unidad) unidad.value = lote.selectedOptions[0].dataset.unidad;
  formaDePesaje();
  // El mismo texto que la API (PESAJE_CANTIDAD_INVALIDA), junto al campo y antes de enviar.
  const avisoCantidad = document.querySelector('[data-valmsg-for="Cantidad"]');
  function revisarCantidad() {
    if (!cantidad || cantidad.disabled) return;
    const valor = cantidad.value.trim().replace(',', '.');
    const mal = valor !== '' && (!/^\d+$/.test(valor) || Number(valor) < 1);
    const texto = mal ? 'Este lote se cuenta por unidad: escribe una cantidad entera mayor que cero (por ejemplo 5, no 5,5).' : '';
    cantidad.setCustomValidity(texto);
    if (avisoCantidad) avisoCantidad.textContent = texto;
  }
  cantidad?.addEventListener('input', revisarCantidad);
  cantidad?.form?.addEventListener('submit', e => { revisarCantidad(); if (cantidad && !cantidad.disabled && !cantidad.checkValidity()) { e.preventDefault(); cantidad.focus(); } });
  bruto?.addEventListener('input', actualizarNeto); tara?.addEventListener('input', actualizarNeto); actualizarNeto();
  const tipo = document.getElementById('tipo-orden'), campoAnimal = document.getElementById('campo-animal');
  function mostrarAnimal() { if (tipo && campoAnimal) campoAnimal.hidden = tipo.value !== 'FAENEO'; }
  tipo?.addEventListener('change', mostrarAnimal); mostrarAnimal();
})();
// CU08: importes orientativos del catálogo, sin enviar precios ni costos en la solicitud.
(() => {
  const cuerpo = document.getElementById('solicitud-detalles');
  const total = document.getElementById('total-solicitud');
  if (!cuerpo || !total) return;
  const moneda = n => `Bs ${n.toLocaleString('es-BO', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
  function actualizar() {
    let suma = 0, completo = true, porCotizar = false;
    [...cuerpo.children].forEach(fila => {
      const select = fila.querySelector('select');
      const opcion = select.selectedOptions[0];
      const cantidad = Number(fila.querySelector('[data-prop="Cantidad"]').value);
      const valor = opcion?.dataset.precio;
      const precio = valor == null || valor === '' ? null : Number(valor);
      const elegido = Boolean(select.value);
      fila.querySelector('[data-prop="Unidad"]').value = opcion?.dataset.unidad || '';
      fila.querySelector('[data-precio-solicitud]').textContent = elegido ? (precio == null ? 'Por cotizar' : moneda(precio)) : 'Selecciona un producto';
      const valido = elegido && precio != null && Number.isFinite(precio) && Number.isFinite(cantidad) && cantidad > 0;
      const subtotal = valido ? Math.round((precio * cantidad + Number.EPSILON) * 100) / 100 : null;
      fila.querySelector('[data-subtotal-solicitud]').textContent = subtotal == null ? (elegido && precio == null ? 'Por cotizar' : '—') : moneda(subtotal);
      completo &&= valido;
      porCotizar ||= elegido && precio == null;
      suma += subtotal ?? 0;
    });
    total.textContent = completo ? moneda(suma) : porCotizar ? 'Hay productos por cotizar' : 'Selecciona productos y cantidades';
  }
  cuerpo.addEventListener('input', actualizar);
  cuerpo.addEventListener('change', actualizar);
  cuerpo.addEventListener('click', e => { if (e.target.closest('.remove-row')) actualizar(); });
  document.querySelector('[data-agregar-fila="solicitud-detalles"]')?.addEventListener('click', actualizar);
  actualizar();
})();

// El select conserva el valor enviado por MVC y sus eventos de dominio.
let secuenciaBuscador = 0;
function activarBuscador(select) {
  const grupo = document.createElement('div');
  grupo.className = 'buscador-lista';
  const campo = document.createElement('input');
  campo.type = 'text';
  campo.autocomplete = 'off';
  campo.id = 'buscador-' + ++secuenciaBuscador;
  const etiqueta = select.labels[0] || select.closest('.field')?.querySelector('label');
  if (etiqueta) etiqueta.htmlFor = campo.id;
  campo.setAttribute('aria-label', select.getAttribute('aria-label') || etiqueta?.textContent.trim() || select.name);
  const opciones = document.createElement('div');
  opciones.id = campo.id + '-opciones';
  opciones.setAttribute('role', 'listbox');
  campo.setAttribute('role', 'combobox');
  campo.setAttribute('aria-autocomplete', 'list');
  campo.setAttribute('aria-controls', opciones.id);
  campo.setAttribute('aria-expanded', 'false');
  opciones.hidden = true;
  grupo.append(campo, opciones);
  select.after(grupo);
  select.hidden = true;
  function sincronizar() {
    campo.value = select.selectedOptions[0]?.text || '';
    campo.disabled = select.disabled;
  }
  function cerrar() {
    opciones.hidden = true;
    campo.setAttribute('aria-expanded', 'false');
    campo.removeAttribute('aria-activedescendant');
    sincronizar();
  }
  function elegir(indice) {
    select.selectedIndex = indice;
    cerrar();
    select.dispatchEvent(new Event('change', { bubbles: true }));
  }
  const normalizar = texto => texto.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();
  function mostrar(filtro) {
    campo.removeAttribute('aria-activedescendant');
    campo.setAttribute('aria-expanded', 'true');
    opciones.replaceChildren();
    for (const opcion of select.options) {
      if (opcion.disabled || opcion.hidden || !normalizar(opcion.text).includes(normalizar(filtro))) continue;
      const item = document.createElement('div');
      item.id = opciones.id + '-' + opcion.index;
      item.setAttribute('role', 'option');
      item.setAttribute('aria-selected', String(opcion.selected));
      item.textContent = opcion.text;
      item.dataset.indice = opcion.index;
      opciones.append(item);
    }
    if (!opciones.childElementCount) {
      const aviso = document.createElement('div');
      aviso.setAttribute('role', 'status');
      aviso.textContent = 'Sin resultados';
      opciones.append(aviso);
    }
    opciones.hidden = false;
  }
  campo.addEventListener('focus', () => { mostrar(''); campo.select(); });
  campo.addEventListener('click', () => { if (opciones.hidden) mostrar(''); });
  campo.addEventListener('input', () => mostrar(campo.value));
  campo.addEventListener('keydown', evento => {
    if (evento.key === 'Escape' && !opciones.hidden) {
      evento.preventDefault();
      cerrar();
      return;
    }
    const flecha = evento.key === 'ArrowDown' || evento.key === 'ArrowUp';
    if (!flecha && (evento.key !== 'Enter' || opciones.hidden)) return;
    evento.preventDefault();
    if (opciones.hidden) mostrar('');
    const items = [...opciones.querySelectorAll('[role="option"]')];
    if (!items.length) return;
    const actual = items.findIndex(item => item.classList.contains('activo'));
    if (!flecha) {
      elegir(Number(items[Math.max(0, actual)].dataset.indice));
      return;
    }
    const indice = evento.key === 'ArrowDown' ? Math.min(actual + 1, items.length - 1)
      : actual < 0 ? items.length - 1 : Math.max(0, actual - 1);
    items[actual]?.classList.remove('activo');
    items[indice].classList.add('activo');
    campo.setAttribute('aria-activedescendant', items[indice].id);
    items[indice].scrollIntoView({ block: 'nearest' });
  });
  campo.addEventListener('blur', cerrar);
  opciones.addEventListener('pointerdown', evento => evento.preventDefault());
  opciones.addEventListener('click', evento => {
    if (evento.target.dataset.indice !== undefined) elegir(Number(evento.target.dataset.indice));
  });
  select.addEventListener('change', sincronizar);
  select.addEventListener('invalid', evento => {
    evento.preventDefault();
    campo.focus();
    campo.setCustomValidity(select.validationMessage);
    campo.reportValidity();
    campo.setCustomValidity('');
  });
  select.form?.addEventListener('reset', () => setTimeout(cerrar, 0));
  sincronizar();
}
function prepararBuscadoresFila(fila) {
  fila.querySelectorAll('.buscador-lista').forEach(grupo => grupo.remove());
  fila.querySelectorAll('select[data-buscar]').forEach(activarBuscador);
}
document.querySelectorAll('select[data-buscar]').forEach(activarBuscador);
document.addEventListener('change', evento => {
  if (evento.target.id === 'modalidad') {
    document.getElementById('responsable')?.dispatchEvent(new Event('change'));
  }
});
// Los errores del servidor se vinculan al nombre real del control, también en filas dinámicas.
(() => {
  const fuente = document.getElementById('errores-formulario');
  if (!fuente) return;
  let errores;
  try { errores = JSON.parse(fuente.textContent); } catch { return; }
  if (document.querySelector('.form-error-summary')) document.querySelectorAll('[data-valmsg-summary]').forEach(x => { x.hidden = true; });
  let primero = null;
  for (const [nombre, mensajes] of Object.entries(errores)) {
    const controles = [...document.querySelectorAll('[name]')].filter(x => x.name.toLowerCase() === nombre.toLowerCase());
    const original = controles.find(x => x.type !== 'hidden') || controles[0];
    if (!original) continue;
    const control = original.matches('select[data-buscar]') && original.hidden
      ? original.nextElementSibling?.querySelector('input') || original : original;
    original.classList.add('input-validation-error');
    original.setAttribute('aria-invalid', 'true');
    control.classList.add('input-validation-error');
    control.setAttribute('aria-invalid', 'true');
    let aviso = [...document.querySelectorAll('[data-valmsg-for]')].find(x => x.dataset.valmsgFor === nombre);
    // Una casilla va dentro de su etiqueta: el aviso va después de la etiqueta, no entre la casilla y su texto.
    const ancla = /^(checkbox|radio)$/.test(control.type) && control.closest('label') ? control.closest('label') : control;
    if (!aviso) { aviso = document.createElement('span'); aviso.className = 'field-validation-error validation' + (ancla !== control ? ' wide' : ''); ancla.insertAdjacentElement('afterend', aviso); }
    aviso.textContent = mensajes.join(' ');
    if (!aviso.id) aviso.id = `error-campo-${document.querySelectorAll('.field-validation-error').length}-${Math.random().toString(36).slice(2, 7)}`;
    control.setAttribute('aria-describedby', [...new Set([...(control.getAttribute('aria-describedby') || '').split(' ').filter(Boolean), aviso.id])].join(' '));
    if (!primero && !control.disabled && control.type !== 'hidden' && control.getClientRects().length) primero = control;
  }
  if (primero) { primero.focus(); primero.scrollIntoView({ block: 'center', behavior: 'auto' }); }
})();

// Sprint 6 · «Cobrar todo» llena el importe recibido con lo que se debe.
document.querySelectorAll('[data-cobrar-todo]').forEach(boton => boton.addEventListener('click', () => {
  const campo = boton.closest('.field')?.querySelector('input[type="number"]');
  if (campo) { campo.value = boton.dataset.cobrarTodo; campo.focus(); }
}));

// Sprint 6 · Venta directa: la modalidad sigue la condición habitual del cliente; los campos se muestran según lo elegido.
(() => {
  const form = document.getElementById('venta-rapida');
  if (!form) return;
  const cliente = form.querySelector('[name=ClienteId]');
  const modalidad = form.querySelector('[name=Modalidad]');
  const pagaTodo = form.querySelector('[data-paga-todo]');
  const mostrar = (selector, visible) => form.querySelectorAll(selector).forEach(el => { el.hidden = !visible; });
  const actualizar = () => {
    const lleva = form.querySelector('[name=SeLlevaAhora]:checked')?.value === 'true';
    const contado = modalidad.value === 'CONTADO';
    mostrar('[data-solo-despues]', !lleva);
    mostrar('[data-solo-contado]', contado);
    mostrar('[data-importe-parcial]', !(contado && pagaTodo?.checked));
    mostrar('#credito', !contado);
    const nuevo = form.querySelector('[name=ClienteEsNuevo]:checked')?.value === 'true';
    mostrar('[data-solo-registrado]', !nuevo);
    mostrar('[data-solo-nuevo]', nuevo);
  };
  cliente?.addEventListener('change', () => {
    const condicion = cliente.selectedOptions[0]?.dataset.condicion;
    if (condicion && [...modalidad.options].some(o => o.value === condicion)) modalidad.value = condicion;
    actualizar();
  });
  form.querySelectorAll('[data-lleva], [data-cliente-nuevo]').forEach(r => r.addEventListener('change', actualizar));
  modalidad.addEventListener('change', actualizar);
  pagaTodo?.addEventListener('change', actualizar);
  actualizar();
})();

// Sprint 6 · «Copiar enlace» del seguimiento del pedido.
document.querySelectorAll('[data-copiar]').forEach(boton => boton.addEventListener('click', async () => {
  const texto = boton.dataset.copiar;
  const original = boton.textContent;
  try { await navigator.clipboard.writeText(texto); boton.textContent = 'Enlace copiado'; }
  catch { window.prompt('Copia el enlace:', texto); }
  setTimeout(() => { boton.textContent = original; }, 2000);
}));

// Sprint 6 · Confirmación corta para acciones que no tienen página propia (por ejemplo, quitar una foto).
document.querySelectorAll('form[data-confirmar]').forEach(f => f.addEventListener('submit', e => {
    if (!confirm(f.dataset.confirmar)) e.preventDefault();
}));

// Sprint 6 · Fotos del producto: se reducen a 1600 px en el navegador (WebP, o JPG si no hay WebP) y se suben juntas.
document.querySelectorAll('form[data-subir-fotos]').forEach(form => {
    const entrada = form.querySelector('input[type=file]');
    const estado = form.querySelector('[data-fotos-estado]');
    const restantes = Number(form.dataset.restantes || 6);
    const reducir = archivo => new Promise(resolver => {
        const url = URL.createObjectURL(archivo);
        const img = new Image();
        img.onload = () => {
            const escala = Math.min(1, 1600 / Math.max(img.naturalWidth, img.naturalHeight));
            const lienzo = document.createElement('canvas');
            lienzo.width = Math.round(img.naturalWidth * escala);
            lienzo.height = Math.round(img.naturalHeight * escala);
            lienzo.getContext('2d').drawImage(img, 0, 0, lienzo.width, lienzo.height);
            URL.revokeObjectURL(url);
            const terminar = (blob, ext) => resolver(blob ? new File([blob], archivo.name.replace(/\.[^.]+$/, '') + ext, { type: blob.type }) : archivo);
            lienzo.toBlob(b => b && b.type === 'image/webp' ? terminar(b, '.webp')
                : lienzo.toBlob(j => terminar(j, '.jpg'), 'image/jpeg', 0.85), 'image/webp', 0.85);
        };
        img.onerror = () => { URL.revokeObjectURL(url); resolver(archivo); };
        img.src = url;
    });
    entrada.addEventListener('change', () => {
        const n = entrada.files.length;
        estado.textContent = n === 0 ? 'Ninguna foto elegida.' : n > restantes ? `Elegiste ${n}; caben ${restantes} más. Se subirán las primeras ${restantes}.` : `${n} ${n === 1 ? 'foto elegida' : 'fotos elegidas'}. Pulsa «Subir».`;
    });
    form.addEventListener('submit', async e => {
        if (!window.fetch || !window.FormData) return;
        e.preventDefault();
        const archivos = [...entrada.files].slice(0, restantes);
        if (archivos.length === 0) { estado.textContent = 'Primero elige una o más fotos.'; return; }
        const boton = form.querySelector('button');
        boton.disabled = true;
        estado.textContent = 'Preparando las fotos…';
        const datos = new FormData();
        datos.append('__RequestVerificationToken', form.querySelector('[name=__RequestVerificationToken]').value);
        for (const a of archivos) datos.append('archivos', await reducir(a));
        estado.textContent = 'Subiendo…';
        try {
            const r = await fetch(form.action, { method: 'POST', body: datos, headers: { Accept: 'application/json' } });
            if (!r.ok) throw new Error();
        } catch {
            estado.textContent = 'No se pudo subir. Revisa la conexión y vuelve a intentar.';
            boton.disabled = false;
            return;
        }
        location.href = location.pathname + '#fotos';
        location.reload();
    });
});

// v6.1.10 · Ofertas y cupones: el formulario muestra el producto o el código según el tipo.
document.querySelectorAll('[data-tipo-promocion]').forEach(s => s.addEventListener('change', () => {
  const f = s.closest('[data-promocion]'); if (f) f.dataset.tipo = s.value;
}));

// v6.1.11 · Al abrir WhatsApp con un mensaje para el cliente, se registra como enviado: «Por avisar» ya no lo muestra.
document.addEventListener('click', e => {
  const a = e.target.closest('a[data-mensaje]');
  if (!a) return;
  const token = document.querySelector('[name=__RequestVerificationToken]')?.value || '';
  fetch('/Mensajes/Enviado', {
    method: 'POST', keepalive: true, credentials: 'same-origin',
    headers: { 'Content-Type': 'application/json', RequestVerificationToken: token },
    body: JSON.stringify({ clave: a.dataset.mensaje, referencia: a.dataset.referencia, clienteId: a.dataset.cliente || null })
  }).then(r => {
    const fila = a.closest('[data-pendiente]');
    if (r.ok && fila) { fila.classList.add('enviado'); const estado = fila.querySelector('[data-estado-envio]'); if (estado) estado.textContent = 'Enviado'; }
  }).catch(() => { });
});

// Plantillas: tocar una variable la escribe donde está el cursor.
document.querySelectorAll('[data-insertar-variable]').forEach(b => b.addEventListener('click', () => {
  const area = document.getElementById(b.dataset.destino);
  if (!area) return;
  const texto = '{' + b.dataset.insertarVariable + '}';
  const i = area.selectionStart ?? area.value.length, f = area.selectionEnd ?? i;
  area.value = area.value.slice(0, i) + texto + area.value.slice(f);
  area.focus(); area.selectionStart = area.selectionEnd = i + texto.length;
}));
