# SGCPuiweb

Web responsiva del Sistema de Gestión Comercial Porcino. ASP.NET Core MVC 10, controladores, ViewModels dentro de `Models/ViewModels/`, DTO separados y clientes HTTP tipados. **Sin EF Core ni conexión directa a la base de datos.**

## Versión en línea

El equipo acordó que la versión en línea del SGCP la aloja Dario Tambo (Nexus Forge). El código sigue siendo del equipo; los cambios entran por pull request a `main`.

## Equipo

- Dario Haziel Tambo Parra
- Angel Sebastian Eguez Mur
- Sofia Cuellar Roca
- Victor Manuel Manrique Arancivia

## Ejecutar

Primero ejecuta SGCPapi con su base MySQL preparada. En este repositorio:

```bash
dotnet restore
dotnet build --warnaserror
dotnet run --project src/SGCP.Web
```

Abre `http://localhost:5080`. La configuración `Api:UrlBase` apunta a `http://localhost:5081/api/v1/`. Para otra máquina configúrala con la dirección de la API, mediante `Api__UrlBase` o un archivo `appsettings.Local.json` ignorado por Git. El proceso MVC es quien se conecta a la API: la URL debe ser accesible desde el servidor de la web.

## Sprint 1

- Acceso, registro de comprador, recuperación y cierre de sesión.
- Resumen con indicadores reales y filtrados por permisos.
- Usuarios y responsabilidades, clientes, clasificaciones y productos.
- Costos/precios con historial de vigencias y confirmación previa de margen no positivo.
- Cotización con múltiples productos, presentación, aceptación/rechazo y nueva versión.
- Pedido confirmado desde cotización aceptada, importe, margen interno conservado y cancelación con motivo.
- Portal del comprador limitado a su catálogo, cotizaciones y pedidos.

**CU08 · Iniciar una compra:** el comprador entra a **Cotizaciones → Solicitar cotización**, selecciona productos y cantidades y envía la solicitud. Puede modificarla mientras esté pendiente de revisión. Ventas abre el borrador, completa precios y vigencia y lo presenta; el comprador acepta o rechaza, y Ventas confirma el pedido según CU09. También hay acceso desde Productos y el resumen del comprador.

Requiere la API con `POST cotizaciones/solicitudes`, su migración `SolicitudCotizacionComprador` y el permiso `cotizaciones.solicitar`. Actualizar ambos repositorios y volver a iniciar sesión. El formulario y la solicitud pendiente muestran precio de referencia, subtotal y total estimados con el catálogo vigente; los productos sin precio figuran «Por cotizar». Ventas prepara la oferta y la presenta; entonces aparece «Aceptar cotización» para el comprador.

La interfaz sigue la organización de los mockups: barra lateral, gestión comercial, formularios y seguimiento por estado. Se diseñó para escritorio y móvil. Los módulos de otros sprints aparecen pendientes para el personal y no ejecutan operaciones ficticias.

Moneda Bs; cantidades siempre con unidad; fechas mostradas en hora de Bolivia (UTC−4). Al enviar se convierten a UTC. El costo de referencia no se muestra al comprador.

## Sprint 2

Pantallas de producción e inventario (S2-P2), contra la API de P1 sin tocar la base de datos:

- **Sanidad** (`/Sanidad`): animales con su estado y control sanitario con resultado, responsable y observación. Un animal rechazado se ve rechazado, y al intentar faenarlo la pantalla muestra el motivo del rechazo (`ANIMAL_RECHAZADO`).
- **Producción** (`/Produccion`): órdenes de faeneo y fabricación con responsable y tiempos estimado y real, previsiones que no suman disponibilidad, insumos consumidos con referencia única y resultados con **varios productos en lotes distintos**.
- **Pesajes y entradas** (`/Almacen/Pesajes`, `/Almacen/Entradas`): dos pantallas separadas. El pesaje guarda bruto, tara y neto **sin cambiar el stock**; la entrada física suma stock una sola vez por lote y producto, y si ya existe dice cuándo y quién la registró (`ENTRADA_YA_REGISTRADA`).
- **Existencias** (`/Almacen/Existencias`): física apta, reservada y disponible (física − reservada), sin cantidades previstas.
- **Recibir lote externo** (`/Almacen/RecibirLote`, `inventario.administrar`): lote comprado a otro proveedor con referencia y procedencia (CU11). Nace APTO y sin cantidad: se pesa y se le da entrada física como a cualquier lote.
- **Rechazar lote** (Existencias, `produccion.administrar`): bloqueo de calidad sin pasar por frío. Lo consumido no vuelve, los derivados se bloquean, las reservas activas se liberan y queda una incidencia.
- **Control de frío** (`/Frio`): registro manual de temperatura en °C con evaluación humana; el sistema no mide ni evalúa por umbral. Desde v5.2.0 el control se hace sobre un **lote en cámara** (Almacén) o sobre una **entrega en transporte** (Entrega), nunca sobre los dos. El perfil ENTREGA ve la pantalla y solo elige entre sus entregas despachadas. Un «Rechazado» sobre una entrega bloquea los lotes reservados para ese pedido, y la pantalla lo avisa.
- **Cargos** (detalle del pedido): cargo por productos y cargo por servicio de faeneo o corte en líneas separadas; el servicio solo se registra cuando se acordó y se prestó.
- **Menú por permiso**: producción no ve pesajes ni entradas; almacén no ve precios de venta. Reportes sigue pendiente.

Todo `[Range]` sobre `decimal` lleva `ParseLimitsInInvariantCulture` y `ConvertValueInInvariantCulture`; probar con `LANG=es_BO.UTF-8`.

## Sprint 3

Pantallas de cobranza, transporte y entregas (S3-P2), contra la API de P1 sin tocar la base de datos. **La deuda y la entrega están en secciones separadas del menú**: que una entrega llegue no cancela la deuda, y pagar no marca una entrega.

- **Saldos y pagos** (`/Cobranza`): saldo por cliente calculado por la API, con las cinco distinciones del Excel (producto, servicio, contado, crédito vigente y crédito vencido) más lo que todavía no tiene condición acordada. Registrar pagos repartidos entre cargos y anularlos con motivo.
- **Condición de pago** (`/Cobranza/Condicion`): contado o crédito con importe y vencimiento acordados por operación, sin plazo por defecto. El historial conserva los acuerdos sustituidos. Autorizar crédito no liquida la deuda.
- **Señas** (`/Cobranza/Senas`): dinero recibido por adelantado, aplicable una sola vez a un cargo. La cancelación registra el acuerdo de resolución; no hay devolución ni retención automáticas.
- **Transportes** (`/Transportes`) propios o externos, que se desactivan sin borrarse, y **rutas** (`/Rutas`) con transporte, responsable y zona. Finalizar una ruta exige recepciones sincronizadas y conflictos resueltos.
- **Entregas** (`/Entregas`): preparar (requiere reserva completa), despachar (requiere condición de pago resuelta), reasignar con motivo y registrar la recepción del retiro en el local con foto, con el mismo contrato que Android. ENTREGADA y OBSERVADA se muestran distintas; observada se ve como aviso, no como error.
- **Conflictos de recepción** (`/Recepciones/Conflictos`): capturas que llegaron sobre una versión vieja de la entrega. Una persona las aplica o las descarta con motivo, viendo la evidencia. Nunca se resuelven solas.

Verificado el 14 de noviembre de 2026 con `LANG=es_BO.UTF-8`, contra la API local y MySQL 8.0: 38 comprobaciones por HTTP. Un pago escrito `10.25` resta exactamente Bs 10,25; una seña no se aplica dos veces; descartar un conflicto no cambia la entrega; registrar la recepción no cambia el saldo; y reenviar el mismo formulario de recepción no crea una segunda fila.

Ventas también revisa conflictos: desde la API v4.1.1, `GET recepciones/conflictos` y `GET recepciones/{id}` traen la versión y el estado actuales de la entrega, así que la web ya no necesita `GET entregas` (que Ventas no tiene).

## Sprint 4

Reportes, portal del comprador, constancia y leyenda fiscal (S4-P2), contra la API de P1.

- **Reportes** (`/Reportes`): las pestañas salen de `GET reportes`, así que cada perfil ve solo los suyos según la matriz de `Reportes_por_perfil.md`. Filtros de fecha (días de Bolivia enviados en UTC), producto, corte o derivado, cliente y estado; solo se ofrecen los que admite cada reporte. Son de solo lectura y el margen es el histórico.
- **Descargas PDF y Excel**: el botón llama al mismo endpoint autorizado con los mismos filtros de la pantalla, sin camino alterno. Mientras se genera el archivo hay un aviso y los botones se bloquean unos segundos.
- **Portal del comprador** («Mis reportes»): mismas pantallas; la API lo limita a su cliente y sin costos ni márgenes. No elige cliente. Si escribe en la URL el cliente de otro comprador, recibe «sin permiso», no datos.
- **Constancia** (RF-14): botón solo en entregas ENTREGADAS. Una observada no tiene botón y dice por qué; forzarla por URL explica el motivo, distinto del de una recepción todavía no confirmada.
- **Fiscal** (RF-11 no habilitado, `Decisiones.md`): el pedido confirmado avisa que no se emiten comprobantes y que la venta sigue sin él. Administración puede registrar la operación SIN_PROVEEDOR; la referencia única es estable y la pantalla aclara que no es un número fiscal.

Verificado el 14 de noviembre de 2026 con `LANG=es_BO.UTF-8`: 21 comprobaciones por HTTP que cubren C4-01 a C4-08 de `Criterios_Sprint4.md`. Entre ellas, dos compradores con pedidos propios (cada uno ve y exporta solo su fila, sin costo ni margen, y el cambio de cliente en la URL se rechaza), el Excel con las mismas filas que la pantalla, y la referencia fiscal que no cambia al registrar dos veces.

Ventas y el comprador también descargan la constancia (API v4.1.1): Ventas desde la ficha del pedido (`GET pedidos/{id}/constancia`), y ambos desde el reporte de entregas, cuya columna «Constancia» enlaza solo las entregas ENTREGADAS. La API vuelve a validar el permiso y el cliente del comprador.

## Seguridad y validación

Cookie HttpOnly protegida por ASP.NET Core Data Protection; JWT utilizado por el servidor al consumir la API. Políticas en MVC y comprobación definitiva en la API. Formularios con antiforgery; redirecciones de retorno únicamente locales. Sesión sin renovación deslizante; una sesión revocada redirige al acceso en la siguiente llamada protegida.

En producción usa HTTPS tanto en web como en API y conserva las claves de Data Protection del despliegue.

Para correr la imagen publicada en una red local sin certificado, se pone `Sesion__SoloHttps=false` en la web: la cookie de sesión deja de exigir HTTPS y no se redirige a HTTPS. Sin esa variable (o con cualquier otro valor) todo queda como en producción. Con `dotnet run` (Development) no hace falta: ya funciona por HTTP. No se incluyen contraseñas, tokens ni datos de conexión a la base de datos en este repositorio.

La recuperación local se explica en el README de SGCPapi. Para entregar correos a compradores reales se requiere configurar SMTP en la API.

## Demostración

1. Entrar como administrador; crear un usuario de ventas y un cliente.
2. Crear clasificación/producto sin existencia, o usar los ejemplos opcionales.
3. Registrar costo Bs 28 y precio Bs 35 por kg.
4. Crear cotización de 4 kg; demostrar que presentada/rechazada no crea pedido.
5. Preparar nueva versión, presentarla y aceptarla; confirmar el pedido.
6. Ver margen Bs 28. Cambiar el precio/costo del catálogo y comprobar que sigue en Bs 28.
7. Entrar como comprador y comprobar que solo ve lo suyo, sin costos ni margen.

No mezclar este escenario con una vigencia de costo Bs 30 antes de confirmar: el resultado sería otro margen. Los importes son ilustrativos.

## Ejecución paso a paso

La API tiene que estar corriendo antes que la web. La guía completa del equipo está en `SGCPdocumentacion/00_Definicion/Como_ejecutar_el_sistema.md`.

El motor pasó de SQL Server a MySQL el 6 de noviembre de 2026. Qué se cambió, por qué el proveedor de Oracle y no Pomelo, y las tres trampas de MySQL: `SGCPdocumentacion/00_Definicion/Cambio_a_MySQL.md`.

## Control de versiones

Formato `vMAYOR.MENOR.PARCHE`, donde **MAYOR es el número de sprint**:

| Posición | Significado | Ejemplo |
|---|---|---|
| MAYOR | número de sprint. `0` es el trabajo anterior a la primera entrega | `v2.4.0` pertenece al Sprint 2 |
| MENOR | número de parte del reparto: P1, P2, P3 o P4 | `v2.1.0` es la parte 1 del Sprint 2 |
| PARCHE | corrección sobre esa misma parte, sin agregar funcionalidad | `v2.1.1` |

Los cuatro repositorios comparten MAYOR y MENOR, porque el sprint y la parte son los mismos para todos; el PARCHE avanza por separado en cada repositorio.

**La etiqueta de cierre de un sprint es `vN.4.0`**, la versión del commit de P4, que es siempre el último. Desde el Sprint 2 no se crea `vN.0.0`: quedaría por detrás de versiones ya entregadas. El Sprint 1 conserva su `v1.0.0` porque se entregó en un solo bloque.

Cada versión de la tabla tiene su etiqueta en git, así que `git show v1.0.0` muestra el código exacto de esa fila. **La etiqueta se crea después del commit**, nunca antes, o apunta al estado anterior:

```bash
git commit -m "v1.0.0 - Sprint 1"
git tag -a v1.0.0 -m "Sprint 1 entregado"
git push origin main --follow-tags
```

En la columna *Cambio*, los prefijos son fijos para que la tabla se pueda leer de un tirón: `Corrección:`, `Documentación:`, `Infraestructura:`, o nada cuando es funcionalidad nueva. Si el cambio llegó por una rama, la fila termina en `(PR #n)`; la rama en sí no se anota, porque git ya la guarda en el commit de fusión.

Desde `v1.0.0` el prefijo es `v` sin punto, que es la convención y lo que admite una etiqueta de git. Las filas anteriores se conservan como se escribieron.

### Historial

Más reciente arriba.

| Versión | Fecha | Sprint | Cambio | Autor |
|---|---|---|---|---|
| v6.1.8 | 2026-12-20 | 6 | **QR del producto**: la ficha de cada producto muestra su QR desde que se crea (al guardar un producto nuevo se abre su ficha con el QR listo) y **Imprimir etiquetas** arma una hoja A4 de 3 × 7 (63,5 × 38,1 mm) con QR, nombre, presentación, código y, si el perfil ve precios, el precio. El QR abre `/p/{id}`: sin sesión, o como comprador, se ve el producto como en un catálogo (precio y «Disponible hoy» o «A pedido») con **Pedir este producto**, que lleva a iniciar sesión y vuelve, o abre la solicitud de cotización con el producto ya elegido; el personal con acceso al catálogo llega a la ficha, donde cada perfil ve su parte: editar (catálogo), costos y precios, **Stock y lotes** (inventario), **Pedidos recientes** (pedidos) y **Órdenes de producción** (producción); «Ver como el cliente» muestra la vista pública. El precio vigente ya no dice «Sin registrar» a quien no ve precios. **Trazabilidad del lote** (`/Almacen/Lote/{id o código}`): de dónde vino (orden, animal y su control sanitario, insumos, procedencia, pesaje, entrada a cámara) y a dónde fue (cámara, pedidos, clientes, entregas, notas de venta, órdenes y lotes que salieron de él); el código de un lote es un enlace en Existencias, Pesajes, Entradas, Movimientos, Pedidos por preparar, Cámaras, Producción y la alerta del tablero, para quien consulta inventario. **Buscador** en la barra superior: un código (PED-005, DEMO-L1, NV-000010, COT-003 o el código de seguimiento) abre su ficha directo; un nombre lista lo que coincide, solo con lo que el perfil puede consultar. En la ficha del pedido, el cliente y cada producto son enlaces, y para quien consulta inventario cada línea dice de qué lote sale. Necesita la API v6.1.13. Verificador web: 95 comprobaciones (91–95 nuevas). | Dario Haziel Tambo Parra |
| v6.1.7 | 2026-12-20 | 6 | **Orden visual de todas las secciones**, revisadas una por una a 1100, 1280, 1536 y 1920 px (pantalla grande o con zoom), en tablet (768 y 1024 px) y con los perfiles administrador, ventas, reparto y comprador. Las cabeceras ya no reparten los botones de forma desigual ni los parten en dos filas, y el título no se aprieta. Los códigos (DEMO-L4, PED-005), las fechas con su hora y los importes («Bs 6,00/unidad») ya no se cortan en dos renglones. Las acciones de las filas quedan en una sola línea con el mismo tamaño (Existencias, Entregas, Transportes, Cámaras, Recordatorios). La ficha del pedido agrupa sus botones en **Qué hacer con este pedido**: Cobro, Preparación y entrega, y Cambios al pedido, con un solo botón principal por grupo; la nota de venta ya no queda dentro de otra tarjeta. Otros cambios: filtros de Auditoría con etiquetas en rejilla; los títulos de tarjeta ya no tocan el formulario; pestañas de Reportes separadas de la tarjeta; los cinco indicadores del tablero caben en una fila y alinean su número; el tablero ya no deja un hueco bajo el título hasta 1280 px; en el portal del comprador, los botones de la cabecera ya no tapan el sello, y el pedido no muestra columnas internas (cámara, preparación) ni textos para el personal. Verificador web: 90 comprobaciones. | Dario Haziel Tambo Parra |
| v6.1.6 | 2026-12-18 | 6 | **Avisar al cliente**: al preparar, despachar o registrar la recepción de una entrega, el mensaje de éxito trae el botón «Avisar a (cliente) por WhatsApp» con el mensaje del paso en que va el pedido (listo para recoger, sale pronto a reparto, en camino, entregado) y su enlace de seguimiento. Va al número del cliente si el perfil puede consultar clientes; para el repartidor, WhatsApp pide elegir el contacto. Si una recepción queda en conflicto no hay aviso, y si el aviso falla la operación no se ve afectada. **QR del seguimiento** en la nota de venta para imprimir, entre las firmas, como SVG (QRCoder 1.9.0, MIT); no aparece en una nota anulada. El mensaje de entregado ya no repite la puntuación («¡Gracias por tu compra!»). Necesita la API v6.1.12. Verificador web: 90 comprobaciones (81–83 nuevas). | Dario Haziel Tambo Parra |
| v6.1.5 | 2026-12-18 | 6 | **Menú en el orden del pedido**: 1 Usuarios y clientes → 2 Catálogo y precios → 3 Ventas → 4 Producción → 5 Almacén → 6 Preparación y entrega → 7 Cobro, y al final Consultas y Administración (`MenuPrincipal`). Los permisos de cada opción no cambian; cada perfil ve solo sus secciones, numeradas con las que ve (el comprador: Catálogo, Mis compras, Pagos). «Seguimiento» de cobranza pasa a «Seguimiento de cobro». **El menú ya no vuelve arriba** al cambiar de sección: recuerda su posición y muestra la opción activa; en Chrome y Edge el menú y la barra superior quedan quietos al cambiar de página. Código de seguimiento en grupos de cuatro (`7D5M-WX6J-FARW-NRNW`). Necesita la API v6.1.11. Verificador web: 88 comprobaciones (compara las opciones de los 8 perfiles antes y después); recorrido en el navegador con los 7 perfiles de la demostración abriendo cada opción del menú. | Dario Haziel Tambo Parra |
| v6.1.4 | 2026-12-18 | 6 | Venta directa y seguimiento del pedido (necesita la API v6.1.10). «Venta rápida» pasa a llamarse **Venta directa** (menú, pantalla y ficha del cliente) y permite **Cliente nuevo**: quien compra por primera vez se registra en la misma venta con nombre, teléfono, tipo y CI/NIT opcional; si su teléfono ya está registrado se avisa para elegirlo de la lista. **Seguimiento del pedido**: la ficha del pedido (personal y portal) muestra la barra de estado (Confirmado → En preparación → Listo para recoger, o Preparado → En camino, → Entregado), el código de seguimiento y los botones **Enviar seguimiento por WhatsApp** (mensaje según el paso en que va), **Copiar enlace** y **Ver como el cliente**. Página pública **Rastrea tu pedido** (`/Seguimiento` y `/Seguimiento/CODIGO`), sin iniciar sesión, sin precios ni datos de contacto, vertical en el celular; enlace desde el inicio de sesión. Corrige que el bloque «Solo para crédito» se viera en una venta al contado (el atributo `hidden` no ocultaba elementos con `display` propio). Verificador web: 85 comprobaciones; recorrido en el navegador de la venta a un cliente nuevo, el teléfono repetido, la barra de estado, el WhatsApp y la página pública en escritorio y celular. | Dario Haziel Tambo Parra |
| v6.1.3 | 2026-12-18 | 6 | «Caseros» pasa a llamarse **Clientes fidelizados** (menú, pantalla, ficha del pedido, venta rápida y mensaje de WhatsApp). Necesita la API v6.1.9. | Dario Haziel Tambo Parra |
| v6.1.2 | 2026-12-18 | 6 | Nota de venta real, mostrador, tipos de cliente y portal (necesita la API v6.1.8): **Venta rápida** con «Se lo lleva ahora» (queda entregado y abre la nota de venta para firmar) o «Se entrega después», «Paga el total» y la modalidad elegida según la condición habitual del cliente. La **nota de venta** dice si fue al contado o al crédito y, a crédito, lo pagado a cuenta, el saldo, el vencimiento y el reconocimiento de deuda con la firma. **Clientes fieles** pasa a llamarse **Caseros**. **Tipos de cliente** (Clientes → Tipos de cliente): agregar, renombrar y desactivar, con clientes, pedidos, ventas y participación de 12 meses, y el tipo que más compra. Ficha del cliente: tipo desde el catálogo, correo, campos opcionales marcados y explicados, fecha de alta y **Invitar al portal** (código con el mensaje para WhatsApp). **Activa tu cuenta** (`/Cuenta/Activar`) para que un cliente que ya compra termine su registro con su teléfono y el código. Verificador web: 81 comprobaciones; recorrido en el navegador del mostrador, el crédito, la falta de stock, los tipos y la activación. | Dario Haziel Tambo Parra |
| v6.1.1 | 2026-12-17 | 6 | Numeración automática y velocidad (necesita la API v6.1.7): **Cobrar** desde la ficha del pedido abre el pago con la deuda ya puesta; basta elegir el medio y guardar (el reparto por cargo queda como opción). El recibo y la seña reciben su número `REC-…` del sistema; el comprobante del banco o del QR es opcional. Cada formulario de pago lleva una clave para que un doble clic no cobre dos veces. Recibir lote y confirmar producción ya no piden el código del lote (lo pone el sistema). Las pantallas ya no descargan todo el historial para mostrar una página: buscan por `id`/`ids` y piden las páginas restantes en paralelo (Entregas, Preparar, Recepciones, Pesajes, Entradas, Pedidos de almacén, Incidencias, Frío, Producción); Venta rápida, Cobrar y Clientes fieles hacen sus consultas a la vez. | Dario Haziel Tambo Parra |
| v6.1.0 | 2026-12-17 | 6 | Observaciones de la defensa en la web (necesita la API v6.1.6): **Venta rápida** (cliente, productos con su disponible en cámara, contado o crédito con pago inicial y garantía, en una sola pantalla; también desde la ficha del cliente); la ficha del pedido muestra por línea lo reservado y lo que falta producir, el descuento por fidelidad y los botones **Ajustar pedido** y **Entregar solo lo reservado**; al confirmar un pedido el mensaje dice qué quedó reservado y qué falta; **Por producir** (lo que esperan los pedidos, por producto, con «Reservar lo disponible»); **Garantías** del crédito (registrar, devolver, ejecutar), enlazadas desde la condición de pago; **Clientes fieles** (regla del descuento y quién la cumple, con aviso por WhatsApp); **Recordatorios de cobro** con el mensaje y el enlace de WhatsApp listos; enlace de WhatsApp en la ficha del cliente; la nota de venta dice que se emite sola al entregar; «Pedidos por preparar» ignora las líneas quitadas del pedido. Verificador web: 7 comprobaciones nuevas; recorrido en el navegador contra el despliegue Docker con el escenario de demostración: 22 comprobaciones. | Dario Haziel Tambo Parra |
| v5.1.33 | 2026-12-16 | 5 | Correcciones de los documentos comerciales en la web: «Estado de cuenta» ya no da error 500 (ruta de la vista) y filtra por fechas (van a la API como yyyy-MM-dd); muestra «Saldo anterior», totales, saldo en letras y pedidos vencidos con días de atraso; el COMPRADOR ve su nota, su recibo y «Mi estado de cuenta» (política `documentos.comerciales`); el recibo de seña dice «Anticipo del pedido PED-…» y muestra la devolución; la nota tiene la anulación en una sección propia (el botón quedaba tapado) y las dos firmas; enlace «Estado de cuenta» en la ficha del cliente; la impresión muestra la tabla completa; un rango de fechas invertido muestra el aviso en la misma pantalla (antes, página de error); en el celular la tabla se desplaza de lado sin partir los documentos. Recorrido completo desde la web con base vacía: «Resolver entrega» con descuento ya no se rechaza siempre con «saldo Bs 0,00» (la regla corría antes de cargar el saldo) y sus opciones quedan junto a su texto; el listado de notas de venta filtra por el nombre del cliente (antes pedía su ID), conserva las fechas, pagina y avisa la lista vacía o el rango invertido; «Condición de pago» muestra el saldo con servicios y ajustes, que es el tope del crédito; «Mi estado de cuenta» en el menú del comprador; una página inexistente o sin datos muestra la página 404 con el diseño (antes, hoja en blanco); el aviso dice «Teléfono»; anular una nota de venta sin motivo muestra el aviso junto al campo (antes se perdía al volver a la nota). Verificador web: 7 comprobaciones nuevas. | Dario Haziel Tambo Parra |
| v5.3.7 | 2026-12-15 | 5 | Estado de cuenta en la web: DTO y consulta por cliente y rango, tabla con saldo corrido, enlace desde Cobranza y la ficha del cliente, PDF e impresión sin menú ni botones. | Sofia Cuellar Roca |
| v5.3.6 | 2026-12-15 | 5 | Recibo de pago y seña en la web: DTO, enlace «Recibo» y «PDF» en Cobranza, enlace de seña en su ficha y detalle imprimible reutilizando el documento sin valor fiscal. Requiere la API v5.3.6. | Sofia Cuellar Roca |
| v5.3.5 | 2026-12-15 | 5 | Nota de venta en la web: DTO y cliente para emitir, consultar, listar, anular y descargar PDF; bloque en la ficha del pedido, vista imprimible, listado en Cobranza y acceso del comprador a su propia nota. Requiere la API v5.3.5. | Sofia Cuellar Roca |
| v5.2.5 | 2026-12-14 | 5 | Cámaras y lugares de almacén en la web: cliente `CamarasApi` y `CamaraDto`; «Cámaras» en el menú de inventario (con `inventario.consultar`); `Views/Camaras/Index.cshtml` con código, nombre, tipo, rango, capacidad, barra de ocupación y estado, aviso «Todavía no hay cámaras», búsqueda y paginación; formulario de alta y edición con el error de la API junto al campo (código repetido, capacidad, rango, capacidad menor a lo ocupado); activar y desactivar con confirmación; eliminar con motivo; detalle con los lotes que contiene. La entrada física elige la cámara de la lista («Cámara 1 · 450 kg libres») más un estante opcional y, si no hay espacio, muestra el error junto a la cámara y sugiere las que tienen lugar. Frío toma las cámaras de la API (ya no del texto de las existencias), muestra el rango y avisa antes de guardar si la lectura queda fuera; el listado marca las lecturas fuera de rango. Existencias: columna y filtro por cámara, y una tarjeta de ocupación por cámara activa. | Angel Sebastian Eguez Mur |
| v5.2.3 | 2026-12-14 | 5 | Pesaje de lotes por unidad: en **Registrar pesaje**, si el lote se vende por unidad se ocultan bruto, tara y neto y aparece «Cantidad (unidades)» (entera, mínimo 1). El controlador envía `Cantidad` o `PesoBruto`/`Tara`, nunca los tres, y el navegador avisa junto al campo si la cantidad no es entera, con el mismo texto que la API. **Pesajes** muestra «5 unidades» en neto y «—» en bruto y tara. Requiere la API v5.2.0. | Angel Sebastian Eguez Mur |
| v5.2.4 | 2026-12-14 | 5 | Orden de producción: productos según el tipo. En **Planificar orden** cada producto lleva `data-familia`; un faeneo solo ofrece carne fresca y una fabricación solo derivados (los insumos nunca son previsión). Al cambiar el tipo se vacían las filas que ya no corresponden y un aviso dice cuáles se quitaron; si no hay productos de la familia aparece «No hay productos de carne fresca activos. Créalos en Productos.» con el enlace. **Registrar resultados** aplica el mismo filtro. Acompaña a la API v5.2.1. | Angel Sebastian Eguez Mur |
| v5.3.4 | 2026-12-14 | 5 | Papelera en CONSULTAS (solo con `registros.eliminar`): `Views/Papelera/Index.cshtml` lista lo eliminado con tipo, código, descripción, importe, fecha, quién lo eliminó y motivo, con filtro por tipo, búsqueda y paginación. «Restaurar» abre la confirmación con motivo; el rechazo de la API (por ejemplo, el registro del que depende también está en la papelera) aparece en la misma pantalla, y al restaurar se muestra el aviso de la API (sigue anulado, quedó inactivo). Requiere la API v5.3.4. | Dario Haziel Tambo Parra |
| v5.3.3 | 2026-12-14 | 5 | Eliminar registros comerciales desde la web: acción `Eliminar` (confirmación con motivo y `DELETE` en la API) y botón «Eliminar», visible solo con `registros.eliminar`, en cotizaciones (listado y ficha), pedidos (listado y ficha, solo cancelados o cerrados), cargos (ficha del pedido: servicios y productos anulados), pagos (Cobranza; el de una seña se elimina desde Señas), señas (resueltas o aplicadas), seguimientos de cobro (sin gestiones o cerrados) y entregas (preparadas, entregadas, canceladas u observadas ya resueltas). La confirmación explica qué pasa en cada caso y el rechazo de la API aparece en la misma pantalla. Requiere la API v5.3.3. | Dario Haziel Tambo Parra |
| v5.3.2 | 2026-12-14 | 5 | Eliminar registros de operación desde la web: acción `Eliminar` (confirmación con motivo y `DELETE` en la API) y botón «Eliminar», visible solo con `registros.eliminar`, en órdenes de producción (listado y ficha, salvo en proceso), lotes (en Existencias, cuando la existencia está en cero), pesajes (sin entrada vigente), entradas de inventario, reservas (en Pedidos por preparar, salvo las despachadas), controles de frío e incidencias resueltas. La confirmación explica qué pasa en cada caso (por ejemplo, que una entrada vigente se anula o una reserva activa se libera) y el rechazo de la API aparece en la misma pantalla. Requiere la API v5.3.2. | Dario Haziel Tambo Parra |
| v5.3.1 | 2026-12-14 | 5 | Eliminar datos maestros desde la web: acción `Eliminar` (confirmación con motivo y llamada al `DELETE` de la API) y botón «Eliminar», visible solo con `registros.eliminar`, en clasificaciones, productos (listado y ficha), precios, clientes (listado y ficha), usuarios, transportes, rutas, animales (listado y ficha) y en el último control sanitario de cada animal. El resultado se muestra como «Se eliminó definitivamente.» o «Se movió a la papelera porque tiene: …»; un rechazo aparece en la confirmación con el registro y qué resolver. Requiere la API v5.3.1. | Dario Haziel Tambo Parra |
| v5.3.0 | 2026-12-14 | 5 | Base de la eliminación en la web: `ClienteApiBase.Eliminar(ruta, motivo)` (DELETE con `?motivo=`, devuelve `EliminacionDto`), `ConfirmacionViewModel.ParaEliminar` con motivo obligatorio y el aviso de la papelera, `EliminarRegistro` en `GestionControllerBase` con el mensaje «Se eliminó definitivamente.» o «Se movió a la papelera porque tiene: …», parcial `_BotonEliminar` visible solo con `registros.eliminar` y la política del mismo nombre. | Dario Haziel Tambo Parra |
| v5.2.6 | 2026-12-13 | 5 | Búsqueda por texto y teclado en las listas largas, incluidas las filas nuevas de cotización y producción | Angel Sebastian Eguez Mur |
| v5.1.27 | 2026-12-01 | 5 | Segunda prueba web del 1 dic: «Pedidos recientes» de la ficha del cliente muestra el mismo estado que el listado de pedidos (Entregado, Entrega observada, Cancelado…) en lugar de CONFIRMADO (H-05). La frase legible de la resolución viene de la API v5.1.26. Verificación web: 43 comprobaciones | Dario Haziel Tambo Parra |
| v5.1.23 | 2026-12-01 | 5 | Correcciones de la prueba web del 1 dic: recepción con «conforme» desmarcada y sin observación si es conforme (H-03); «Resolver entrega» desde el pedido para Ventas y Finanzas (aceptar, descontar o anular el cargo de un producto) y descuentos visibles en Cobranza (H-04); el pedido muestra el estado de su entrega, filtro por entrega y sin «Preparar entrega» si ya tiene una (H-05); cancelar avisa que anula los cargos (H-02); señas aplicadas o con acuerdo con el mismo estado en Señas y Cobranza (H-08, H-09); ruta y zona para el repartidor (H-10); filtro «Pendiente de revisión» (H-11); auditoría con filtros por usuario, módulo, acción y fechas (H-12); constancia para el repartidor de la entrega y el Administrador (H-14); condición habitual del cliente al confirmar, validaciones en español, formato boliviano en la cotización, enlace al saldo, textos y accesibilidad (M-01, M-03, M-05, M-07 a M-11). Requiere la API v5.1.22. Verificación web: 43 comprobaciones | Dario Haziel Tambo Parra |
| v5.1.13 | 2026-11-29 | 5 | Referencias a casos de uso con la numeración del diagrama vigente desde el 29 nov (CU01–CU15 de arriba hacia abajo; equivalencia en SGCPdocumentacion `00_Definicion/Matriz_trazabilidad.md`). Solo comentarios, textos y documentación; sin cambios de comportamiento. | Dario Haziel Tambo Parra |
| v5.1.9 | 2026-11-29 | 5 | Accesos por rol definitivos en la web: el menú separa «Gestión de producción» (Sanidad, Producción, Incidencias) y «Gestión de inventario» (Existencias, Pesajes y entradas, Pedidos por preparar, Control de frío); Producción consulta «Pedidos por preparar» sin reservar ni liberar y gestiona productos y clasificaciones; Administrador ve Gestión de costos sin editar; el repartidor (`entregas.repartir`) ya no ve Rutas, Transportes ni Productos, y sus entregas y su control de frío muestran pedido y cliente. Requiere la API v5.1.8. | Dario Haziel Tambo Parra |
| v5.1.6 | 2026-11-27 | 5 | Correcciones de la revisión del Sprint 2: Sanidad filtra por arete y estado, no ofrece otro control a un animal rechazado o faenado y explica cuándo un apto pasó a rechazado; los responsables se muestran por su nombre en todas las pantallas (nunca «Cuenta xxxx»); Auditoría muestra nombre y login; el consumo de una fabricación pide confirmar que es irreversible y la orden con consumos ya no ofrece «Anular»; «Pedidos por preparar» es una tabla compacta con búsqueda, filtro y paginación; Existencias muestra el origen del lote y quién lo ingresó a la cámara y cuándo; control de frío de una cámara completa con la hora de inicio de la falla y el aviso de investigarla; Entregas con `entregas.atender`: Ventas prepara solo retiros en el local y el responsable se elige por rol (a domicilio solo repartidores). Requiere la API v5.1.5. | Dario Haziel Tambo Parra |
| v5.2.2 | 2026-11-25 | 5 | Anular cargo de servicio (S-3, RF-20): botón «Anular» con motivo en los cargos de servicio vigentes del pedido; el cargo queda visible, tachado y marcado «Anulado» con su motivo, y deja de sumar al saldo; la web muestra el rechazo de la API cuando el cargo tiene pagos | Angel Sebastian Eguez Mur |
| v5.2.1 | 2026-11-25 | 5 | Rechazar lote y recibir lote externo (S-2): «Rechazar lote» en Existencias solo para Producción, con confirmación que explica bloqueo, derivados y reservas liberadas, y la incidencia en Incidencias; «Recibir lote externo» (CU11) con referencia y procedencia, que abre el pesaje del lote recibido. Corrección de decimales: la coma ya no se toma como separador de miles («6,2» era 62); una coma decimal se acepta y las mezclas ambiguas se rechazan | Angel Sebastian Eguez Mur |
| v5.2.0 | 2026-11-25 | 5 | Control de frío con contexto de entrega (S-1): elegir lote en cámara o entrega en transporte, acceso para el perfil ENTREGA sin pedir la lista de lotes, columna «Contexto» con el código del pedido y aviso de que un rechazo en transporte bloquea los lotes reservados | Angel Sebastian Eguez Mur |
| v5.1.0 | 2026-11-25 | 5 | Pantallas de Almacén «Pedidos por preparar» (reservar y liberar con motivo; desbloquea preparar la entrega desde la web), «Movimientos» por existencia e «Incidencias» con resolver; el detalle del pedido enlaza a las reservas | Dario Haziel Tambo Parra |
| v4.2.3 | 2026-11-17 | 4 | Corrección: con la API v4.1.1, Ventas revisa conflictos de recepción y descarga la constancia desde el pedido; el comprador la descarga desde «Mis reportes» | Angel Sebastian Eguez Mur |
| v4.2.2 | 2026-11-17 | 4 | Corrección: en ventana angosta los botones «Descargar PDF / Excel» de reportes bajan de línea en vez de salirse de la pantalla | Angel Sebastian Eguez Mur |
| v4.2.1 | 2026-11-17 | 4 | Corrección: el Sprint 4 se integra con `main` (no había entrado porque el PR #3 se fusionó a la rama del Sprint 3) y el menú «Reportes» se adapta al rediseño visual | Angel Sebastian Eguez Mur |
| v4.2.0 | 2026-11-14 | 4 | Reportes por perfil con filtros y descarga PDF/Excel, «Mis reportes» del comprador, constancia de entrega y leyenda fiscal con registro sin proveedor | Angel Sebastian Eguez Mur |
| v3.2.1 | 2026-11-14 | 3 | Corrección: las tablas de saldos, rutas y entregas entran en una ventana angosta sin cortar columnas ni partir importes | Angel Sebastian Eguez Mur |
| v3.2.0 | 2026-11-14 | 3 | Pantallas de saldos y pagos, condición de pago, señas, transportes, rutas, entregas, recepción en el local y revisión de conflictos; deuda y entrega en secciones separadas | Angel Sebastian Eguez Mur |
| v2.2.0 | 2026-11-07 | 2 | Pantallas de sanidad, producción, pesajes, entradas físicas, existencias, control de frío y cargos separados; menú por permiso | Angel Sebastian Eguez Mur |
| v1.0.1 | 2026-11-07 | 1 | Corrección: el esquema de versiones aclara que MENOR es el número de parte y que la etiqueta de cierre del sprint es `vN.4.0` | Dario Haziel Tambo Parra |
| v1.0.0 | 2026-11-06 | 1 | Documentación: convención de versionamiento del repositorio | Dario Haziel Tambo Parra |
| v.0.1.0 | 2026-11-06 | 1 | Pantallas de acceso, usuarios, clientes, clasificaciones, productos, precios, cotizaciones y pedidos, con enlace de decimales independiente de la configuración regional | Dario Haziel Tambo Parra |
