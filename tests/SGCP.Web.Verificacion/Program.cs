using System.Security.Claims;
using System.Text.Json;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;

var numero = 0;
void Check(bool cumple, string nombre) { if (!cumple) throw new Exception(nombre); Console.WriteLine($"OK WEB {++numero} · {nombre}"); }
JsonElement Celda(object? valor) => JsonSerializer.SerializeToElement(valor);
var clienteId = Guid.NewGuid(); var entregaId = Guid.NewGuid();
var clientes = new List<ClienteDto> { new() { Id=clienteId, Nombre="Cliente de prueba", IdentificacionFiscal="123456" } };
var anterior = new TablaReporteDto { Titulo="Clientes", Columnas=["Id","Nombre"], Filas=[[Celda(clienteId),Celda("Cliente de prueba")]] };
anterior.Normalizar(clientes);
Check(anterior.Columnas[0]=="Documento (CI/NIT)" && anterior.Filas[0][0].GetString()=="123456", "API anterior: documento sustituye al GUID");
anterior.Normalizar(clientes);
Check(anterior.Filas[0][0].GetString()=="123456", "Normalización idempotente");
var sinDocumento = new TablaReporteDto { Titulo="Clientes", Columnas=["Id"], Filas=[[Celda(Guid.NewGuid())]] };
sinDocumento.Normalizar([]);
Check(sinDocumento.Filas[0][0].GetString()=="Sin registrar", "Nunca se usa GUID como sustituto del documento");
var entregas = new TablaReporteDto { Titulo="Entregas", Columnas=["Pedido","Estado","Entrega"],
    Filas=[[Celda("PED-001"),Celda("ENTREGADA"),Celda(entregaId)],[Celda("PED-002"),Celda("OBSERVADA"),Celda(Guid.NewGuid())]] };
entregas.Normalizar([]);
Check(!entregas.Columnas.Contains("Entrega") && entregas.Filas.All(f=>f.Count==2), "Columna interna eliminada de la tabla visible");
Check(entregas.Constancias?.Count==2 && entregas.Constancias[0]==entregaId && entregas.Constancias[1] is null, "Enlace de constancia conservado solo para entrega confirmada");
var actual = new TablaReporteDto { Titulo="Entregas", Columnas=["Pedido","Estado"], Filas=[[Celda("PED-001"),Celda("ENTREGADA")]], Constancias=[entregaId] };
actual.Normalizar([]);
Check(actual.Constancias![0]==entregaId && actual.Columnas.Count==2, "Contrato nuevo conserva metadatos sin columnas internas");
ClaimsPrincipal Actor(params string[] roles) => new(new ClaimsIdentity(roles.Select(r=>new Claim("rol",r)),"test","name","rol"));
Check(AccesoPerfiles.PuedeGestionar(Actor("ADMINISTRACION"),new UsuarioDto {Roles=[new(){Nombre="VENTAS"}]}), "Web nueva conserva gestión al consumir la API anterior");
Check(!AccesoPerfiles.PuedeGestionar(Actor("ADMINISTRADOR"),new UsuarioDto {Roles=[new(){Nombre="PROPIETARIO"}]}), "Administrador no puede gestionar propietario");
var jsonWeb = new JsonSerializerOptions(JsonSerializerDefaults.Web);
var oferta = JsonSerializer.Deserialize<CotizacionDto>("""{"estado":"PRESENTADA","vigenteHasta":"2026-11-21T12:00:00Z","total":12.50,"detalles":[{"precioUnitario":5,"subtotal":12.50}]}""", jsonWeb)!;
Check(!oferta.PendienteRevision && oferta.Total == 12.50m && oferta.Detalles[0].PrecioUnitario == 5m, "Contrato anterior de cotización preparada conserva sus importes");
var solicitud = JsonSerializer.Deserialize<CotizacionDto>("""{"estado":"BORRADOR","vigenteHasta":null,"total":null,"detalles":[{"precioUnitario":null,"subtotal":null}]}""", jsonWeb)!;
Check(solicitud.PendienteRevision && solicitud.Total is null && solicitud.Detalles[0].PrecioUnitario is null, "Solicitud sin preparar admite fechas e importes pendientes");
solicitud.Detalles = [new() { Cantidad = 2.5m, PrecioReferencia = 5m }];
Check(solicitud.TotalReferencia == 12.50m && solicitud.Total is null, "Precio de catálogo muestra estimación sin convertirla en oferta aceptable");
solicitud.Detalles.Add(new() { Cantidad = 1m });
Check(solicitud.TotalReferencia is null, "Producto sin precio no se suma como si fuera gratuito");
// Sprint 5 · P1 · reservas, incidencias y movimientos
var detA = new DetalleOperativoDto { Id = Guid.NewGuid(), Producto = "Lomo de cerdo", CantidadConfirmada = 5m, Unidad = "kg" };
var detB = new DetalleOperativoDto { Id = Guid.NewGuid(), Producto = "Costilla de cerdo", CantidadConfirmada = 2.5m, Unidad = "kg" };
var pedidoOp = new PedidoOperativoDto { Id = Guid.NewGuid(), Codigo = "PED-001", Detalles = [detA, detB] };
var reservas = new List<ReservaDto> {
    new() { DetallePedidoId = detA.Id, Cantidad = 2m, Estado = "ACTIVA" },
    new() { DetallePedidoId = detA.Id, Cantidad = 3m, Estado = "LIBERADA" },
    new() { DetallePedidoId = detB.Id, Cantidad = 2.5m, Estado = "ACTIVA" } };
var cola = PedidoPorPreparar.Armar([pedidoOp], reservas);
Check(cola[0].Detalles[0].Reservado == 2m && cola[0].Detalles[0].Falta == 3m, "Una reserva liberada no cuenta como reservada");
Check(cola[0].Detalles[1].Completo && !cola[0].Completo, "El pedido queda completo solo cuando todos sus productos están reservados");
var sobre = PedidoPorPreparar.Armar([pedidoOp], [new() { DetallePedidoId = detB.Id, Cantidad = 9m, Estado = "ACTIVA" }]);
Check(sobre[0].Detalles[1].Falta == 0m, "Lo que falta reservar nunca es negativo");
var rechazado = new AnimalDto { Id = Guid.NewGuid(), Identificacion = "CERDO-002" };
var vistaInc = new IncidenciasViewModel { Animales = new() { [rechazado.Id] = rechazado } };
Check(vistaInc.Origen(new IncidenciaDto { AnimalId = rechazado.Id }) == "Animal CERDO-002", "La incidencia muestra el animal por su identificación, no por su GUID");
var incApi = JsonSerializer.Deserialize<IncidenciaDto>("""{"id":"098e7092-907e-4956-9d67-6ed5f294e43d","loteId":null,"animalId":"deaf9920-0ddc-4593-9eef-67fad8531710","motivo":"Fiebre al ingreso","resuelta":false,"resolucion":"","resueltaEn":null}""", jsonWeb)!;
Check(incApi.AnimalId is not null && incApi.LoteId is null && !incApi.Resuelta && incApi.ResueltaEn is null, "Contrato de GET incidencias");
Check(MovimientosViewModel.Tipo("ANULACION_ENTRADA") == "Anulación de entrada" && MovimientosViewModel.Tipo("OTRO") == "OTRO", "Tipos de movimiento legibles, sin perder los desconocidos");
// Sprint 5 · P2 · S-1 · frío sobre un lote o sobre una entrega
List<System.ComponentModel.DataAnnotations.ValidationResult> ErroresFrio(FrioFormViewModel m) => m.Validate(new(m)).ToList();
Check(ErroresFrio(new() { Objetivo = FrioFormViewModel.ObjetivoEntrega }).Any(x => x.MemberNames.Contains(nameof(FrioFormViewModel.EntregaId)))
    && !ErroresFrio(new() { Objetivo = FrioFormViewModel.ObjetivoEntrega, EntregaId = Guid.NewGuid() }).Any(), "Frío en transporte exige la entrega y no pide lote");
Check(ErroresFrio(new() { Objetivo = FrioFormViewModel.ObjetivoLote }).Any(x => x.MemberNames.Contains(nameof(FrioFormViewModel.LoteId)))
    && ErroresFrio(new() { Objetivo = "OTRO", LoteId = Guid.NewGuid() }).Any(), "Frío en cámara exige el lote y no se acepta otro tipo de control");
// Revisión del Sprint 2 · frío de una cámara completa con la hora de inicio de la falla
var lectura = new DateTime(2026, 11, 26, 10, 0, 0);
Check(ErroresFrio(new() { Objetivo = FrioFormViewModel.ObjetivoCamara, Evaluacion = "RECHAZADO", Fecha = lectura }).Any(x => x.MemberNames.Contains(nameof(FrioFormViewModel.InicioFalla)))
    && !ErroresFrio(new() { Objetivo = FrioFormViewModel.ObjetivoCamara, Evaluacion = "RECHAZADO", Fecha = lectura, InicioFalla = lectura.AddHours(-3) }).Any()
    && !ErroresFrio(new() { Objetivo = FrioFormViewModel.ObjetivoCamara, Evaluacion = "APTO", Fecha = lectura }).Any(),
    "Rechazar una cámara completa exige la hora desde la que estuvo fuera de temperatura; una lectura apta no");
Check(ErroresFrio(new() { Objetivo = FrioFormViewModel.ObjetivoLote, LoteId = Guid.NewGuid(), Fecha = lectura, InicioFalla = lectura.AddMinutes(5) }).Any(x => x.MemberNames.Contains(nameof(FrioFormViewModel.InicioFalla))),
    "El inicio de la falla no puede ser posterior a la lectura");
Check(SGCP.Web.Services.Nombres.Responsable([], Guid.NewGuid()) == "Personal del sistema",
    "Un responsable sin nombre conocido no muestra un fragmento de su identificador");
var existenciaApi = JsonSerializer.Deserialize<ExistenciaDto>("""{"id":"098e7092-907e-4956-9d67-6ed5f294e43d","procedencia":"Granja Norte","orden":"OP-0003","ingreso":"2026-11-26T14:00:00Z","ingresoResponsableId":"deaf9920-0ddc-4593-9eef-67fad8531710"}""", jsonWeb)!;
Check(existenciaApi.Procedencia == "Granja Norte" && existenciaApi.Orden == "OP-0003" && existenciaApi.Ingreso is not null && existenciaApi.IngresoResponsableId is not null,
    "Contrato de GET existencias con la procedencia, la orden y quién ingresó el lote a la cámara");
var frioApi = JsonSerializer.Deserialize<MisEntregasDto>("""{"entregas":[{"id":"098e7092-907e-4956-9d67-6ed5f294e43d","version":1,"pedidoId":"deaf9920-0ddc-4593-9eef-67fad8531710","pedido":"PED-018","rutaId":null,"fechaPrevista":"2026-11-25T23:18:13Z","estado":"DESPACHADA","cliente":"Restaurante S5","direccion":"Av. Cañoto 456","telefono":"70011122"}],"detalles":[]}""", jsonWeb)!;
Check(frioApi.Entregas.Single().Pedido == "PED-018" && frioApi.Entregas[0].Cliente == "Restaurante S5", "Contrato de GET mis-entregas para nombrar la entrega controlada");
// Sprint 5 · P2 · decimales: la coma nunca es separador de miles («6,2» no puede volverse 62)
Check(SGCP.Web.Models.EnlaceDecimalInvariante.Leer("6.2") == 6.2m && SGCP.Web.Models.EnlaceDecimalInvariante.Leer("6,2") == 6.2m
    && SGCP.Web.Models.EnlaceDecimalInvariante.Leer(" 10.25 ") == 10.25m && SGCP.Web.Models.EnlaceDecimalInvariante.Leer("-3,5") == -3.5m, "Decimal con punto o con una coma decimal");
Check(SGCP.Web.Models.EnlaceDecimalInvariante.Leer("1.000,5") is null && SGCP.Web.Models.EnlaceDecimalInvariante.Leer("1,000,5") is null
    && SGCP.Web.Models.EnlaceDecimalInvariante.Leer("1,000.5") is null && SGCP.Web.Models.EnlaceDecimalInvariante.Leer("abc") is null, "Separadores de miles o mezclas ambiguas se rechazan en lugar de multiplicar el número");
// Correcciones de la prueba web del 1 dic 2026
List<System.ComponentModel.DataAnnotations.ValidationResult> ErroresRecepcion(RecepcionFormViewModel m) => m.Validate(new(m)).ToList();
Check(!new RecepcionFormViewModel().Conforme, "H-03 · La casilla «conforme» empieza desmarcada");
Check(ErroresRecepcion(new() { Conforme = true, Observacion = "Faltan 0,4 kg" }).Any(x => x.MemberNames.Contains(nameof(RecepcionFormViewModel.Observacion)))
    && ErroresRecepcion(new() { Conforme = false, Observacion = "" }).Any() && !ErroresRecepcion(new() { Conforme = true }).Any()
    && !ErroresRecepcion(new() { Conforme = false, Observacion = "Faltan 0,4 kg" }).Any(), "H-03 · Conforme no admite observación; no conforme la exige");
var entregado = new PedidoDto { EstadoComercial = "CONFIRMADO", EstadoPreparacion = "PREPARADO", EstadoEntrega = "ENTREGADA", EntregaId = Guid.NewGuid() };
Check(EstadoPedido.Texto(entregado) == "Entregado" && !EstadoPedido.PuedePrepararEntrega(entregado) && !EstadoPedido.PuedeCancelar(entregado),
    "H-05 · Un pedido entregado lo dice y no ofrece preparar otra entrega ni cancelar");
var sinEntrega = new PedidoDto { EstadoComercial = "CONFIRMADO", EstadoPreparacion = "PENDIENTE" };
Check(EstadoPedido.PuedePrepararEntrega(sinEntrega) && EstadoPedido.PuedeCancelar(sinEntrega) && EstadoPedido.Texto(new PedidoDto { EstadoComercial = "CANCELADO", EstadoEntrega = "CANCELADA" }) == "Cancelado",
    "H-05 · Sin entrega se puede preparar; un cancelado se muestra cancelado");
var observado = new PedidoDto { EstadoComercial = "CONFIRMADO", EstadoEntrega = "OBSERVADA", EntregaId = Guid.NewGuid() };
Check(EstadoPedido.PuedeResolver(observado) && EstadoPedido.PuedeResolver(new PedidoDto { EstadoComercial = "CONFIRMADO", EstadoEntrega = "DESPACHADA", EntregaId = Guid.NewGuid() })
    && !EstadoPedido.PuedeResolver(entregado) && EstadoPedido.Texto(observado) == "Entrega observada",
    "H-04 · Resolver se ofrece solo para una entrega observada o despachada");
List<System.ComponentModel.DataAnnotations.ValidationResult> ErroresResolucion(ResolucionFormViewModel m) => m.Validate(new(m)).ToList();
Check(ErroresResolucion(new() { Tipo = ResolucionFormViewModel.Descontar, Saldo = 100 }).Any() && new ResolucionFormViewModel { Tipo = ResolucionFormViewModel.Descontar, Importe = 150, Saldo = 100 }.ErrorDescuento() is not null
    && ErroresResolucion(new() { Tipo = ResolucionFormViewModel.AnularCargo }).Any() && !ErroresResolucion(new() { Tipo = ResolucionFormViewModel.Aceptar }).Any(),
    "H-04 · Descontar exige importe dentro del saldo y anular exige el cargo");
// Recorrido web 15 dic: el saldo no viaja en el formulario; al enlazar vale 0 y no debe frenar un descuento válido.
Check(!ErroresResolucion(new() { Tipo = ResolucionFormViewModel.Descontar, Importe = 19, Motivo = "Faltó costilla" }).Any()
    && new ResolucionFormViewModel { Tipo = ResolucionFormViewModel.Descontar, Importe = 19, Saldo = 697 }.ErrorDescuento() is null
    && new ResolucionFormViewModel { Tipo = ResolucionFormViewModel.Descontar, Importe = 698, Saldo = 697 }.ErrorDescuento() is not null,
    "H-04 · El descuento se compara con el saldo real del pedido, no con el 0 del formulario");
var peticion = JsonSerializer.SerializeToElement(new ResolucionFormViewModel { Tipo = ResolucionFormViewModel.Aceptar, Importe = 5, CargoId = Guid.NewGuid(), Motivo = " Acepta ", VersionActual = 3 }.Peticion());
Check(peticion.GetProperty("Importe").ValueKind == JsonValueKind.Null && peticion.GetProperty("CargoId").ValueKind == JsonValueKind.Null && peticion.GetProperty("Motivo").GetString() == "Acepta",
    "H-04 · Aceptar no manda importe ni cargo aunque el formulario los traiga");
var conRuta = new EntregaDto { Modalidad = "DOMICILIO", RutaId = Guid.NewGuid(), RutaCodigo = "RUT-001", RutaZona = "Centro" };
Check(conRuta.RutaTexto(null) == "Ruta RUT-001 · Centro" && new EntregaDto { Modalidad = "DOMICILIO" }.RutaTexto(null) == "Sin ruta"
    && new EntregaDto { Modalidad = "RETIRO_LOCAL" }.RutaTexto(null) == "En el local", "H-10 · El repartidor ve la ruta de su entrega sin leer la lista de rutas");
ClaimsPrincipal Persona(string rol, params string[] permisos) => new(new ClaimsIdentity(
    permisos.Select(x => new Claim("permiso", x)).Append(new Claim("rol", rol)), "prueba", "name", "rol"));
var repartidorId = Guid.NewGuid();
var suya = new EntregaDto { Estado = "ENTREGADA", ResponsableId = repartidorId };
Check(AccesoConstancia.Puede(Persona("ENTREGA"), repartidorId, suya) && !AccesoConstancia.Puede(Persona("ENTREGA"), Guid.NewGuid(), suya)
    && AccesoConstancia.Puede(Persona("ADMINISTRADOR"), Guid.NewGuid(), suya) && AccesoConstancia.Puede(Persona("VENTAS", "saldos.consultar"), Guid.NewGuid(), suya)
    && !AccesoConstancia.Puede(Persona("ALMACEN"), Guid.NewGuid(), suya), "H-14 · Constancia para su repartidor, el Administrador y quien ve saldos");
Check(AccesoConstancia.Disponible(suya) && !AccesoConstancia.Disponible(new EntregaDto { Estado = "ENTREGADA", ResolucionComercial = "ACEPTAR: ok" }),
    "H-04 · Una entrega resuelta por acuerdo no ofrece constancia de recepción conforme");
var pagoSena = new PagoDto { Tipo = "SENA" };
var aplicada = new SenaDto { Estado = "APLICADA", AplicadaA = "Costilla · pedido PED-001" };
Check(aplicada.Situacion(pagoSena) == "Aplicada a Costilla · pedido PED-001" && !aplicada.PuedeAplicar(pagoSena) && new SenaDto { Estado = "REGISTRADA" }.PuedeAplicar(pagoSena),
    "H-08 · Una seña aplicada dice a qué cargo y no ofrece «Aplicar»");
Check(new SenaDto { ResueltaEn = DateTime.UtcNow }.Situacion(pagoSena) == "Con acuerdo de resolución"
    && new PagoDto { Tipo = "SENA", EstadoSena = "RESUELTA" }.EstadoTexto == "Con acuerdo de resolución"
    && new PagoDto { Tipo = "PAGO" }.EstadoTexto == "Vigente" && new PagoDto { Tipo = "SENA", EstadoSena = "RESUELTA", Anulado = true }.EstadoTexto == "Anulado",
    "H-09 · Una seña con acuerdo tiene el mismo estado en Señas y en Cobranza");
Check(FiltroCotizacion.Opciones.Any(x => x.Valor == FiltroCotizacion.PendienteRevision && x.Texto == "Pendiente de revisión"), "H-11 · El filtro de cotizaciones ofrece «Pendiente de revisión»");
var consultaAud = new AuditoriaFiltroViewModel { Usuario = " ana ", Modulo = "Pedido", Accion = "CANCELAR", Desde = new DateTime(2026, 11, 30), Hasta = new DateTime(2026, 11, 30), TamanoPagina = 7 }.Consulta();
Check(consultaAud.Contains("usuario=ana") && consultaAud.Contains("modulo=Pedido") && consultaAud.Contains("accion=CANCELAR")
    && consultaAud.Contains("desde=2026-11-30T04%3A00%3A00") && consultaAud.Contains("hasta=2026-12-01T04%3A00%3A00") && consultaAud.Contains("tamanoPagina=20")
    && !new AuditoriaFiltroViewModel().Consulta().Contains("usuario"), "H-12 · Filtros de auditoría: día completo en hora de Bolivia, convertido a UTC");
Check(ConfirmarPedidoViewModel.CondicionPropuesta("CREDITO_ACORDADO") == "CREDITO_ACORDADO" && ConfirmarPedidoViewModel.CondicionPropuesta(null) == "CONTADO"
    && ConfirmarPedidoViewModel.CondicionPropuesta("OTRA") == "CONTADO", "M-01 · Confirmar propone la condición habitual del cliente");
var correo = new System.ComponentModel.DataAnnotations.EmailAddressAttribute(); SGCP.Web.Models.MensajesValidacion.Traducir(correo);
var propio = new System.ComponentModel.DataAnnotations.RequiredAttribute { ErrorMessage = "Escribe quién recibe." }; SGCP.Web.Models.MensajesValidacion.Traducir(propio);
Check(correo.FormatErrorMessage("Correo") == "El campo Correo no es un correo válido." && propio.ErrorMessage == "Escribe quién recibe.",
    "M-03 · Mensajes de validación por defecto en español, sin pisar los propios");
// 05-12-2026 · Sesión sin https en una red local: solo "false" la abre; sin llave o mal escrita, protegida.
Check(SGCP.Web.Services.PoliticaSesion.SoloHttps(false, null) && SGCP.Web.Services.PoliticaSesion.SoloHttps(false, "true")
    && SGCP.Web.Services.PoliticaSesion.SoloHttps(false, "flase") && SGCP.Web.Services.PoliticaSesion.SoloHttps(false, ""),
    "Publicada sin la llave (o con un valor que no es false): la cookie exige https");
Check(!SGCP.Web.Services.PoliticaSesion.SoloHttps(false, "false") && !SGCP.Web.Services.PoliticaSesion.SoloHttps(false, " False "),
    "Publicada con Sesion:SoloHttps=false: la cookie anda por http en una red local");
Check(!SGCP.Web.Services.PoliticaSesion.SoloHttps(true, null) && !SGCP.Web.Services.PoliticaSesion.SoloHttps(true, "true"),
    "Development sigue igual que antes: no exige https");
var errorCampos = SGCP.Web.Services.ApiException.DesdeRespuesta(409, """{"codigo":"CANTIDAD_INVALIDA","mensaje":"Revisa la cantidad del producto Lomo.","detalles":[{"campo":"previsiones[1].productoId","valor":"Lomo","motivo":"Selecciona un producto activo."}]}""");
var estadoCampos = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
SGCP.Web.Services.ErroresFormulario.Agregar(estadoCampos, errorCampos);
Check(errorCampos.Detalles.Count == 1 && estadoCampos["Previsiones[1].ProductoId"]!.Errors[0].ErrorMessage == "Selecciona un producto activo.",
    "Un error de una fila dinámica llega a su índice y campo correctos");
var prefijoCampos = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
prefijoCampos.SetModelValue("Nueva.Importe", "500", "500");
SGCP.Web.Services.ErroresFormulario.Agregar(prefijoCampos, new(400, "SENA", "Revisa la seña.", [new("importe", null, "Supera el saldo.")]));
Check(prefijoCampos["Nueva.Importe"]!.Errors.Count == 1, "Los errores respetan Bind(Prefix=Nueva)");
var reordenado = SGCP.Web.Services.ErroresFormulario.ReordenarAplicaciones(new(409, "SALDO", "Revisa el importe.", [new("Aplicaciones[0].Importe", "250", "Supera el saldo.")]), [2, 4]);
Check(reordenado.Detalles[0].Campo == "Aplicaciones[2].Importe", "Un pago con filas vacías conserva el campo de la fila original");
Check(SGCP.Web.Services.ApiException.DesdeRespuesta(502, "<html>Error de proxy</html>").Estado == 502
    && SGCP.Web.Services.ApiException.DesdeRespuesta(400, """{"codigo":"X","detalles":["legado"]}""").Detalles.Count == 0,
    "Un error antiguo o no JSON conserva el mensaje general sin romper la pantalla");
var tableroContrato = JsonSerializer.Deserialize<TableroDto>("""{"hoy":"2026-12-12","desde":"2026-12-01","hasta":"2026-12-12","cobrado":null,"vendido":null,"porCobrar":null,"senas":null,"inventario":{"kgDisponibles":12.5,"unidadesDisponibles":3,"lotesConStock":2,"lotesBloqueados":0},"serie":null,"pedidosPorEstado":null,"clientesConSaldo":null,"entregasPorRepartidor":null,"alertas":[],"camarasDisponibles":false}""", jsonWeb)!;
Check(tableroContrato.Cobrado is null && tableroContrato.Inventario!.KgDisponibles == 12.5m && tableroContrato.Inventario.UnidadesDisponibles == 3,
    "Contrato del tablero de Almacén sin información financiera y con unidades separadas");
var senaDevuelta = JsonSerializer.Deserialize<SenaDto>("""{"estado":"RESUELTA","resueltaEn":"2026-12-12T16:00:00Z","importeDevuelto":25,"fechaDevolucion":"2026-12-12T15:30:00Z","medioDevolucion":"Transferencia","referenciaDevolucion":"DEV-01","responsableDevolucion":"Ventas"}""", jsonWeb)!;
Check(senaDevuelta.Situacion(null) == "Con devolución registrada" && !senaDevuelta.PuedeAplicar(null) && senaDevuelta.ImporteDevuelto == 25, "Una devolución conserva sus datos y no ofrece aplicar la seña");
Check(new PagoDto { Tipo = "SENA", EstadoSena = "RESUELTA", ImporteDevuelto = 25 }.EstadoTexto == senaDevuelta.Situacion(null), "Cobranza y señas muestran la misma devolución");
Check(new SenaDto { ResueltaEn = DateTime.UtcNow }.Situacion(null) == "Con acuerdo de resolución", "Una seña anterior sin importe devuelto mantiene su situación");
var neto = JsonSerializer.Deserialize<CobradoTablero>("""{"hoy":-25,"medios":[{"medio":"Transferencia","importe":-25}],"entradas":0,"devoluciones":25}""", jsonWeb)!;
Check(neto.Hoy == -25 && neto.Devoluciones == 25 && neto.Entradas == 0, "El tablero admite netos negativos y separa las devoluciones");
var devolucionForm = new ResolucionSenaViewModel { Motivo = "Acuerdo sin devolución" };
var validacionesDevolucion = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
Check(System.ComponentModel.DataAnnotations.Validator.TryValidateObject(devolucionForm, new(devolucionForm), validacionesDevolucion, true), "Un acuerdo sin devolución no exige datos de dinero");
devolucionForm.RegistrarDevolucion = true;
validacionesDevolucion.Clear();
Check(!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(devolucionForm, new(devolucionForm), validacionesDevolucion, true)
    && validacionesDevolucion.SelectMany(v => v.MemberNames).Contains("ImporteDevuelto") && validacionesDevolucion.SelectMany(v => v.MemberNames).Contains("ReferenciaDevolucion"), "Una devolución exige importe y comprobante en el formulario");
devolucionForm.ImporteDevuelto = 25; devolucionForm.MedioDevolucion = "QR"; devolucionForm.ReferenciaDevolucion = "REC-01";
validacionesDevolucion.Clear();
Check(System.ComponentModel.DataAnnotations.Validator.TryValidateObject(devolucionForm, new(devolucionForm), validacionesDevolucion, true), "Formulario completo de devolución válido");
var notaVenta = JsonSerializer.Deserialize<NotaVentaDto>("""{"id":"098e7092-907e-4956-9d67-6ed5f294e43d","numero":1,"codigo":"NV-000001","pedidoId":"deaf9920-0ddc-4593-9eef-67fad8531710","clienteId":"3a5d8f5d-3ef1-4cbe-a6be-a6e0d994c2d1","nombreCliente":"Cliente prueba","total":114,"importeEnLetras":"CIENTO CATORCE 00/100 BOLIVIANOS","pagado":100,"saldo":14,"anulada":false,"lineas":[{"orden":1,"cantidad":1,"unidad":"servicio","concepto":"Faeneo","precioUnitario":114,"subtotal":114}]}""", jsonWeb)!;
Check(notaVenta.Codigo == "NV-000001" && notaVenta.Lineas.Single().Subtotal == 114m && notaVenta.ImporteEnLetras == "CIENTO CATORCE 00/100 BOLIVIANOS",
    "JSON de nota de venta conserva código, líneas e importe en letras");
var recibo = JsonSerializer.Deserialize<ReciboDto>("""{"id":"25435d3b-1f16-4a36-8a41-e128b871d7c0","referencia":"VIC-QR","fecha":"2026-12-15T20:00:00Z","medio":"QR","importe":50,"importeEnLetras":"CINCUENTA 00/100 BOLIVIANOS","tipo":"SENA","nombreCliente":"Cliente prueba","anulado":false,"aplicaciones":[],"saldoActualCliente":100,"pedidoId":"da7fc06d-2ef0-4ad3-a520-6a13d6d9b763","pedidoCodigo":"PED-001","importeDevuelto":20,"fechaDevolucion":"2026-12-15T21:00:00Z","medioDevolucion":"Efectivo","referenciaDevolucion":"DEV-01"}""", jsonWeb)!;
Check(recibo.Tipo == "SENA" && recibo.PedidoCodigo == "PED-001" && recibo.ImporteDevuelto == 20m && recibo.ReferenciaDevolucion == "DEV-01",
    "JSON de recibo de seña conserva el código del pedido (PED-…) y la devolución");
var estadoCuenta = JsonSerializer.Deserialize<EstadoCuentaDto>("""{"clienteId":"3a5d8f5d-3ef1-4cbe-a6be-a6e0d994c2d1","cliente":"Cliente prueba","documentoCliente":"","desde":"2026-12-17","hasta":"2026-12-31","saldoAnterior":200,"movimientos":[{"fecha":"2026-12-17T04:00:00Z","documento":"—","concepto":"Saldo anterior","debe":0,"haber":0,"saldo":200},{"fecha":"2026-12-18T15:00:00Z","documento":"REC-01","concepto":"Pago · Efectivo","debe":0,"haber":100,"saldo":100}],"totalDebe":0,"totalHaber":100,"saldo":100,"saldoEnLetras":"CIEN 00/100 BOLIVIANOS","pedidos":[{"pedidoId":"da7fc06d-2ef0-4ad3-a520-6a13d6d9b763","pedido":"PED-001","notaVenta":"NV-000001","saldo":100,"vencimiento":"2026-12-10T12:00:00Z","vencido":true,"diasAtraso":8}]}""", jsonWeb)!;
Check(estadoCuenta.Movimientos[0].EsSaldoAnterior && !estadoCuenta.Movimientos[1].EsSaldoAnterior && estadoCuenta.SaldoAnterior == 200m && estadoCuenta.Saldo == 100m,
    "JSON de estado de cuenta: la primera línea es «Saldo anterior» y el saldo sigue desde ahí");
Check(estadoCuenta.Pedidos.Single() is { Vencido: true, DiasAtraso: 8, NotaVenta: "NV-000001" }, "JSON de estado de cuenta trae los pedidos vencidos con sus días de atraso");
var culturaPrevia = System.Globalization.CultureInfo.CurrentCulture;
System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("es-BO");
var rango = (string)typeof(SGCP.Web.Controllers.EstadoCuentaController).GetMethod("Rango", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
    .Invoke(null, [new DateOnly?(new DateOnly(2026, 12, 17)), new DateOnly?(new DateOnly(2026, 12, 31))])!;
System.Globalization.CultureInfo.CurrentCulture = culturaPrevia;
Check(rango == "?desde=2026-12-17&hasta=2026-12-31", "El estado de cuenta envía las fechas a la API como yyyy-MM-dd aunque la cultura sea es-BO");
Check(typeof(SGCP.Web.Controllers.EstadoCuentaController).GetMethod("Mio") is not null, "Existe «Mi estado de cuenta» para el comprador");
// Sprint 6 · Observaciones de la defensa
var pedidoS6 = JsonSerializer.Deserialize<PedidoDto>("""{"id":"da7fc06d-2ef0-4ad3-a520-6a13d6d9b763","codigo":"PED-009","descuentoFidelidad":5,"detalles":[{"id":"3a5d8f5d-3ef1-4cbe-a6be-a6e0d994c2d1","productoId":"098e7092-907e-4956-9d67-6ed5f294e43d","producto":"Pierna","cantidadConfirmada":10,"cantidadAcordada":10,"reservado":4,"falta":6,"unidad":"kg","estado":"PENDIENTE"}]}""", jsonWeb)!;
Check(pedidoS6.DescuentoFidelidad == 5m && pedidoS6.Detalles[0].Reservado == 4m && pedidoS6.Detalles[0].Falta == 6m && pedidoS6.Detalles[0].Id != Guid.Empty,
    "JSON del pedido trae lo reservado, lo que falta y el descuento por fidelidad");
var quitada = new DetalleOperativoDto { Id = Guid.NewGuid(), Producto = "Pierna", CantidadConfirmada = 2m, Unidad = "kg", Estado = "CANCELADO" };
var colaS6 = PedidoPorPreparar.Armar([new PedidoOperativoDto { Id = Guid.NewGuid(), Codigo = "PED-010", Detalles = [detB, quitada] }],
    [new() { DetallePedidoId = detB.Id, Cantidad = 2.5m, Estado = "ACTIVA" }]);
Check(colaS6[0].Detalles.Count == 1 && colaS6[0].Completo, "Una línea quitada del pedido no se prepara ni impide que el pedido esté completo");
var confirmado = new PedidoConfirmadoDto { Codigo = "PED-011", DescuentoFidelidad = 5m, Lineas = [new() { Producto = "Pierna", Unidad = "kg", Falta = 6m }, new() { Producto = "Lomo", Unidad = "kg", Falta = 0m }] };
var textoConfirmado = SGCP.Web.Controllers.PedidosController.MensajeConfirmado(confirmado);
Check(textoConfirmado.Contains("Queda por producir: Pierna 6 kg") && !textoConfirmado.Contains("Lomo") && textoConfirmado.Contains("5 % de descuento"),
    "Al confirmar, el mensaje dice qué falta producir y el descuento por fidelidad");
var venta = new VentaRapidaViewModel { ClienteId = Guid.NewGuid(), Modalidad = "CONTADO", PagaTodo = false, SeLlevaAhora = false, GarantiaImporte = 50m, Vencimiento = new DateTime(2026, 12, 20, 10, 0, 0),
    Lineas = [new() { ProductoId = Guid.NewGuid(), Cantidad = 2m }, new() { ProductoId = Guid.NewGuid() }, new() { Cantidad = 3m }] };
var cuerpo = JsonSerializer.SerializeToElement(venta.Peticion(), jsonWeb);
Check(cuerpo.GetProperty("lineas").GetArrayLength() == 1 && cuerpo.GetProperty("garantia").ValueKind == JsonValueKind.Null
    && cuerpo.GetProperty("vencimiento").ValueKind == JsonValueKind.Null && cuerpo.GetProperty("pago").ValueKind == JsonValueKind.Null,
    "Venta directa al contado: solo las filas completas, sin garantía ni vencimiento ni pago vacío");
venta.Modalidad = "CREDITO_ACORDADO"; venta.GarantiaDescripcion = "Cheque"; venta.PagoImporte = 20m;
cuerpo = JsonSerializer.SerializeToElement(venta.Peticion(), jsonWeb);
Check(cuerpo.GetProperty("garantia").GetProperty("importe").GetDecimal() == 50m && cuerpo.GetProperty("vencimiento").GetDateTime() == new DateTime(2026, 12, 20, 14, 0, 0)
    && cuerpo.GetProperty("pago").GetProperty("medio").GetString() == "Efectivo",
    "Venta directa a crédito: garantía, pago inicial y vencimiento de Bolivia convertido a UTC");
var mostrador = new VentaRapidaViewModel { ClienteId = Guid.NewGuid(), Modalidad = "CONTADO", FechaEntrega = new DateTime(2026, 12, 20, 10, 0, 0),
    Lineas = [new() { ProductoId = Guid.NewGuid(), Cantidad = 1m }] };
cuerpo = JsonSerializer.SerializeToElement(mostrador.Peticion(), jsonWeb);
Check(cuerpo.GetProperty("seLlevaAhora").GetBoolean() && cuerpo.GetProperty("fechaEntrega").ValueKind == JsonValueKind.Null
    && cuerpo.GetProperty("pago").GetProperty("todo").GetBoolean(),
    "Venta en mostrador al contado: se lo lleva ahora, sin fecha de entrega, y la API cobra el total exacto");
cuerpo = JsonSerializer.SerializeToElement(mostrador.Peticion(cobra: false), jsonWeb);
Check(cuerpo.GetProperty("pago").ValueKind == JsonValueKind.Null, "Quien no puede registrar pagos no manda el cobro de la venta directa");
var vrNota = SGCP.Web.Controllers.VentasRapidasController.Mensaje(new VentaRapidaRealizadaDto { Pedido = "PED-013", Total = 100m, Pagado = 100m, Saldo = 0m, Modalidad = "CONTADO",
    NotaVentaId = Guid.NewGuid(), NotaVenta = "NV-000009", Lineas = [new() { Producto = "Lomo", Unidad = "kg", Falta = 0m }] });
Check(vrNota.Contains("NV-000009"), "Venta en mostrador: el mensaje nombra la nota de venta emitida al instante");
var notaCredito = JsonSerializer.Deserialize<NotaVentaDto>("""{"codigo":"NV-000010","total":100,"condicion":"CREDITO_ACORDADO","pagadoAlEmitir":30,"saldoAlEmitir":70,"vencimiento":"2026-12-30T04:00:00Z"}""", jsonWeb)!;
Check(notaCredito.Credito && notaCredito.SaldoAlEmitir == 70m && notaCredito.PagadoAlEmitir == 30m,
    "La nota de venta a crédito trae lo pagado a cuenta y el saldo al momento de entregar");
var clientePortal = JsonSerializer.Deserialize<ClienteDto>("""{"nombre":"Ana","correo":"ana@correo.bo","cuentaPortal":"ana.p"}""", jsonWeb)!;
Check(clientePortal.CuentaPortal == "ana.p" && clientePortal.Correo == "ana@correo.bo", "La ficha del cliente sabe si ya tiene cuenta en el portal");
Check(TextosSprint6.WhatsApp("700-11111", "Hola") == "https://wa.me/59170011111?text=Hola" && TextosSprint6.WhatsApp("+591 70011111") == "https://wa.me/59170011111"
    && TextosSprint6.WhatsApp("123") is null, "Enlace de WhatsApp con el 591 de Bolivia; sin enlace para un teléfono inválido");
var vrTexto = SGCP.Web.Controllers.VentasRapidasController.Mensaje(new VentaRapidaRealizadaDto { Pedido = "PED-012", Total = 300m, Pagado = 20m, Saldo = 280m, Modalidad = "CREDITO_ACORDADO",
    Lineas = [new() { Producto = "Costilla", Unidad = "kg", Falta = 0m }] });
Check(vrTexto.Contains("crédito por Bs 280") && vrTexto.Contains("Todo quedó reservado"), "El mensaje de la venta directa resume pago, crédito y reserva");
// Sprint 6 · Venta directa a un cliente nuevo y seguimiento del pedido
var primeraVez = new VentaRapidaViewModel { ClienteId = Guid.NewGuid(), ClienteEsNuevo = true, NuevoNombre = "  Juana Rojas ", NuevoTelefono = "71234567",
    NuevoTipo = "Consumidor final", NuevoTipoDocumento = "CI", NuevoDocumento = "", Lineas = [new() { ProductoId = Guid.NewGuid(), Cantidad = 1m }] };
cuerpo = JsonSerializer.SerializeToElement(primeraVez.Peticion(), jsonWeb);
var nuevo = cuerpo.GetProperty("clienteNuevo");
Check(cuerpo.GetProperty("clienteId").ValueKind == JsonValueKind.Null && nuevo.GetProperty("nombre").GetString() == "Juana Rojas"
    && nuevo.GetProperty("tipo").GetString() == "Consumidor final" && nuevo.GetProperty("tipoDocumento").GetString() == "SIN_ESPECIFICAR",
    "Venta directa a un cliente nuevo: se manda su ficha mínima y no un cliente elegido; sin documento no se marca CI");
primeraVez.ClienteEsNuevo = false;
cuerpo = JsonSerializer.SerializeToElement(primeraVez.Peticion(), jsonWeb);
Check(cuerpo.GetProperty("clienteId").ValueKind == JsonValueKind.String && cuerpo.GetProperty("clienteNuevo").ValueKind == JsonValueKind.Null,
    "Con «Cliente registrado» se manda solo el cliente elegido");
var seguimiento = JsonSerializer.Deserialize<SeguimientoDto>("""{"pedido":"PED-020","codigoSeguimiento":"7KQ2MX9PRD","cliente":"Juana Rojas","estado":"Listo para recoger","pasos":[{"clave":"CONFIRMADO","estado":"HECHO"},{"clave":"PREPARACION","estado":"HECHO"},{"clave":"LISTO","estado":"ACTUAL"},{"clave":"ENTREGADO","estado":"PENDIENTE"}],"lineas":[]}""", jsonWeb)!;
var waSeguimiento = TextosSprint6.MensajeSeguimiento(seguimiento, "https://sgcp.bo/Seguimiento/7KQ2MX9PRD");
Check(TextosSprint6.CodigoSeguimiento("7KQ2MX9PRDTA4HZW") == "7KQ2-MX9P-RDTA-4HZW" && TextosSprint6.CodigoSeguimiento("7KQ2MX9PRD") == "7KQ2M-X9PRD" && waSeguimiento.StartsWith("Hola Juana Rojas, tu pedido PED-020 está listo: puedes pasar a recogerlo")
    && waSeguimiento.Contains("https://sgcp.bo/Seguimiento/7KQ2MX9PRD"),
    "El mensaje de seguimiento por WhatsApp dice en qué paso va el pedido y lleva su enlace");
seguimiento.Pasos[2].Estado = "HECHO"; seguimiento.Pasos[3].Estado = "HECHO";
Check(TextosSprint6.MensajeSeguimiento(seguimiento, "x").Contains("ya fue entregado") && !TextosSprint6.MensajeSeguimiento(seguimiento, "x").Contains("!."),
    "Entregado: el mensaje agradece la compra, sin doble puntuación");
// Sprint 6 · QR del seguimiento y «Avisar al cliente»
var qr = TextosSprint6.Qr("https://sgcp.bo/Seguimiento/7KQ2MX9PRDTA4HZW", "QR <de> prueba").ToString()!;
Check(qr.StartsWith("<svg class=\"qr\"") && qr.Contains("viewBox=\"0 0 37 37\"") && qr.Contains("<path fill=\"#000\" d=\"M") && qr.Contains("QR &lt;de&gt; prueba")
    && qr == TextosSprint6.Qr("https://sgcp.bo/Seguimiento/7KQ2MX9PRDTA4HZW", "QR <de> prueba").ToString(),
    "El QR del enlace de seguimiento sale como SVG con su margen, estable y con el título escapado");
var entregaAviso = JsonSerializer.Deserialize<EntregaDto>("""{"id":"25435d3b-1f16-4a36-8a41-e128b871d7c0","pedidoCodigo":"PED-020","cliente":"Juana Rojas","codigoSeguimiento":"7KQ2MX9PRDTA4HZW","clienteId":"0577b668-50a5-433b-9f5c-329fcf8ecc65"}""", jsonWeb)!;
var notaQr = JsonSerializer.Deserialize<NotaVentaDto>("""{"codigo":"NV-000015","codigoSeguimiento":"7KQ2MX9PRDTA4HZW","lineas":[]}""", jsonWeb)!;
Check(entregaAviso.CodigoSeguimiento == "7KQ2MX9PRDTA4HZW" && entregaAviso.ClienteId is not null && notaQr.CodigoSeguimiento == "7KQ2MX9PRDTA4HZW",
    "La entrega y la nota de venta traen el código de seguimiento para avisar al cliente e imprimir el QR");
// Sprint 6 · Numeración automática
var registrado = JsonSerializer.Deserialize<PagoRegistradoDto>("""{"id":"25435d3b-1f16-4a36-8a41-e128b871d7c0","referencia":"REC-007","importe":120,"aplicaciones":[],"repetido":true}""", jsonWeb)!;
Check(registrado.Referencia == "REC-007" && registrado.Importe == 120m && registrado.Repetido, "La respuesta del pago trae el número de recibo REC generado por el sistema");
var reciboConComprobante = JsonSerializer.Deserialize<ReciboDto>("""{"referencia":"REC-008","medio":"QR","comprobante":"QR-55","importe":10,"aplicaciones":[]}""", jsonWeb)!;
Check(reciboConComprobante.Referencia == "REC-008" && reciboConComprobante.Comprobante == "QR-55", "El recibo separa el número del sistema y el comprobante del banco");
var formPago1 = new PagoFormViewModel(); var formPago2 = new PagoFormViewModel();
Check(formPago1.ClaveOperacion != Guid.Empty && formPago1.ClaveOperacion != formPago2.ClaveOperacion && formPago1.Medio == "Efectivo" && formPago1.Comprobante is null,
    "Cada formulario de pago lleva su propia clave para que un doble clic no cobre dos veces");
Check(typeof(SGCP.Web.Models.ViewModels.SenaFormViewModel).GetProperty("ReferenciaUnica") is null && typeof(SGCP.Web.Models.ViewModels.SenaFormViewModel).GetProperty("ClaveOperacion") is not null,
    "La seña ya no pide escribir la referencia a mano");
// Sprint 6 · Menú en el orden del pedido: cada perfil ve exactamente las mismas opciones que antes de reordenarlo.
string[] todosPermisos = ["usuarios.consultar", "usuarios.administrar", "auditoria.consultar", "clientes.consultar", "clientes.administrar", "catalogo.consultar",
    "catalogo.administrar", "costos.consultar", "costos.administrar", "cotizaciones.consultar", "cotizaciones.solicitar", "cotizaciones.administrar",
    "cotizaciones.responder", "pedidos.consultar", "pedidos.administrar", "operacion.consultar", "precios.consultar", "produccion.consultar",
    "produccion.administrar", "inventario.consultar", "inventario.administrar", "frio.administrar", "cargos.administrar", "pagos.administrar",
    "saldos.consultar", "entregas.administrar", "entregas.revisar", "entregas.atender", "entregas.repartir", "reportes.consultar", "fiscal.administrar", "registros.eliminar"];
string[] financieros = ["cargos.administrar", "pagos.administrar", "saldos.consultar"];
var perfiles = new Dictionary<string, string[]>
{
    ["SUPERADMIN"] = [.. todosPermisos.Where(x => x != "entregas.repartir")],
    ["ADMINISTRADOR"] = ["usuarios.consultar", "usuarios.administrar", "clientes.consultar", "clientes.administrar", "catalogo.consultar", "catalogo.administrar",
        "costos.consultar", "precios.consultar", "pedidos.consultar", "operacion.consultar", "produccion.consultar", "produccion.administrar", "inventario.consultar",
        "inventario.administrar", "frio.administrar", "entregas.administrar", "entregas.revisar", "entregas.atender", "reportes.consultar"],
    ["FINANZAS"] = [.. financieros, "clientes.consultar", "catalogo.consultar", "pedidos.consultar", "precios.consultar", "reportes.consultar"],
    ["VENTAS"] = ["clientes.consultar", "clientes.administrar", "catalogo.consultar", "costos.consultar", "precios.consultar", "cotizaciones.consultar",
        "cotizaciones.administrar", "cotizaciones.responder", "pedidos.consultar", "pedidos.administrar", "cargos.administrar", "pagos.administrar",
        "saldos.consultar", "reportes.consultar", "entregas.revisar", "entregas.atender", "fiscal.administrar"],
    ["PRODUCCION"] = ["operacion.consultar", "catalogo.consultar", "catalogo.administrar", "produccion.consultar", "produccion.administrar", "inventario.consultar", "reportes.consultar"],
    ["ALMACEN"] = ["operacion.consultar", "catalogo.consultar", "produccion.consultar", "inventario.consultar", "inventario.administrar", "frio.administrar", "reportes.consultar"],
    ["ENTREGA"] = ["entregas.repartir", "entregas.atender", "frio.administrar", "reportes.consultar"],
    ["COMPRADOR"] = ["catalogo.consultar", "precios.consultar", "cotizaciones.consultar", "cotizaciones.solicitar", "cotizaciones.responder", "pedidos.consultar", "reportes.consultar"]
};
// Las opciones y permisos del menú antes de ordenarlo (web v6.1.4).
(string Ruta, Func<Func<string, bool>, bool, bool> Ver)[] menuAnterior =
[
    ("/Usuarios", (p, c) => p("usuarios.consultar")), ("/Clientes", (p, c) => p("clientes.consultar")), ("/Productos", (p, c) => p("catalogo.consultar")),
    ("/Precios", (p, c) => p("costos.consultar")), ("/Cotizaciones", (p, c) => p("cotizaciones.consultar")), ("/Pedidos", (p, c) => p("pedidos.consultar")),
    ("/VentasRapidas", (p, c) => p("pedidos.administrar")), ("/Fidelidad", (p, c) => p("clientes.consultar")),
    ("/Sanidad", (p, c) => p("produccion.consultar")), ("/Produccion", (p, c) => p("produccion.consultar")), ("/PorProducir", (p, c) => p("produccion.consultar")),
    ("/Incidencias", (p, c) => p("inventario.consultar")), ("/Almacen/Existencias", (p, c) => p("inventario.consultar")),
    // Sprint 6 · «Stock bajo» se suma con el mismo permiso que Existencias.
    ("/Almacen/StockBajo", (p, c) => p("inventario.consultar")),
    // Sprint 6 · Ofertas y cupones con el permiso de costos; «Avísame» y «Atención» para el personal de clientes y para el comprador.
    ("/Promociones", (p, c) => p("costos.consultar")), ("/Mensajes", (p, c) => p("clientes.consultar") && !c), ("/Negocio", (p, c) => p("saldos.consultar") && !c), ("/MiCuenta", (p, c) => true), ("/Avisos", (p, c) => (p("clientes.consultar") && !c) || c), ("/Atencion", (p, c) => (p("clientes.consultar") && !c) || c),
    ("/Almacen/Pesajes", (p, c) => p("inventario.administrar")), ("/Camaras", (p, c) => p("inventario.consultar")),
    ("/Almacen/Pedidos", (p, c) => p("inventario.consultar") && p("operacion.consultar")), ("/Frio", (p, c) => p("frio.administrar")),
    ("/Cobranza", (p, c) => p("saldos.consultar")), ("/NotasVenta", (p, c) => p("saldos.consultar")), ("/Seguimientos", (p, c) => p("saldos.consultar")),
    ("/Recordatorios", (p, c) => p("saldos.consultar")), ("/Entregas", (p, c) => p("entregas.atender")), ("/Rutas", (p, c) => p("entregas.administrar")),
    ("/Transportes", (p, c) => p("entregas.administrar")), ("/Recepciones/Conflictos", (p, c) => p("entregas.revisar")),
    ("/Reportes", (p, c) => p("reportes.consultar")), ("/EstadoCuenta/Mio", (p, c) => c), ("/Auditoria", (p, c) => p("auditoria.consultar")),
    ("/Papelera", (p, c) => p("registros.eliminar"))
];
ClaimsPrincipal Perfil(string rol, string[] permisos) => new(new ClaimsIdentity(
    [new Claim("rol", rol), .. permisos.Select(x => new Claim("permiso", x))], "Prueba", "name", "rol"));
var diferencias = new List<string>();
foreach (var (rol, permisos) in perfiles)
{
    var usuario = Perfil(rol, permisos);
    var antes = menuAnterior.Where(x => x.Ver(p => permisos.Contains(p), rol == "COMPRADOR")).Select(x => x.Ruta).OrderBy(x => x).ToList();
    var ahora = MenuPrincipal.Secciones(usuario, "Inicio", "Index").SelectMany(x => x.Opciones).Select(x => x.Ruta).ToList();
    if (!antes.SequenceEqual(ahora.OrderBy(x => x)) || ahora.Distinct().Count() != ahora.Count)
        diferencias.Add($"{rol}: antes {string.Join(",", antes)} · ahora {string.Join(",", ahora.OrderBy(x => x))}");
}
Check(diferencias.Count == 0, "Ningún perfil gana ni pierde opciones al reordenar el menú (8 perfiles) " + string.Join(" | ", diferencias));
var menuVentas = MenuPrincipal.Secciones(Perfil("VENTAS", perfiles["VENTAS"]), "Almacen", "Pedidos");
Check(string.Join(" → ", menuVentas.Where(x => x.Paso is not null).Select(x => $"{x.Paso} {x.Titulo}"))
        == "1 USUARIOS Y CLIENTES → 2 CATÁLOGO Y PRECIOS → 3 VENTAS → 4 PREPARACIÓN Y ENTREGA → 5 COBRO"
    && menuVentas.SelectMany(x => x.Opciones).Count(x => x.Activa) == 0,
    "El menú de Ventas sigue el recorrido del pedido y se numera solo con las secciones que ve");
var menuAlmacen = MenuPrincipal.Secciones(Perfil("ALMACEN", perfiles["ALMACEN"]), "Almacen", "Reservar").SelectMany(x => x.Opciones).Where(x => x.Activa).ToList();
var menuComprador = MenuPrincipal.Secciones(Perfil("COMPRADOR", perfiles["COMPRADOR"]), "EstadoCuenta", "Mio");
Check(menuAlmacen.Count == 1 && menuAlmacen[0].Ruta == "/Almacen/Pedidos"
    && menuComprador.Select(x => x.Titulo).SequenceEqual(["CATÁLOGO", "MIS COMPRAS", "PAGOS", "CONSULTAS", "MI CUENTA"])
    && menuComprador.SelectMany(x => x.Opciones).Single(x => x.Activa).Ruta == "/EstadoCuenta/Mio",
    "En Almacén se marca la opción correcta; el comprador ve Catálogo, Mis compras, Pagos y Consultas");
// Sprint 6 · QR del producto, trazabilidad y buscador.
var idRef = Guid.NewGuid();
string Enlace(string tipo) => new ResultadoBusquedaDto { Tipo = tipo, Id = idRef }.Enlace;
Check(Enlace("LOTE") == "/Almacen/Lote/" + idRef && Enlace("PEDIDO") == "/Pedidos/Detalle/" + idRef && Enlace("NOTA_VENTA") == "/NotasVenta/Detalle/" + idRef
    && Enlace("PRODUCTO") == "/Productos/Detalle/" + idRef && Enlace("ORDEN") == "/Produccion/Detalle/" + idRef && Enlace("ANIMAL") == "/Sanidad/Detalle/" + idRef
    && Enlace("COTIZACION") == "/Cotizaciones/Detalle/" + idRef && Enlace("CLIENTE") == "/Clientes/Detalle/" + idRef && Enlace("OTRO") == "/",
    "Cada resultado del buscador abre su ficha en la web");
var trazaLote = JsonSerializer.Deserialize<LoteTrazabilidadDto>("""{"id":"9aee8c23-313b-49a6-8c28-60fc5a1f52f7","codigo":"L-7","estado":"APTO","unidad":"kg","producto":{"id":"7df1ec39-d5c0-4596-840a-de3d204e49be","codigo":"CHO","nombre":"Chorizo"},"orden":{"id":"80fc0350-470d-4869-a537-ad6ee8e5daa9","codigo":"OP-3","tipo":"DERIVADOS","estado":"CERRADA","animal":{"id":"4eb39800-c287-41ad-8771-336b6095426e","identificacion":"CERDO-9","ultimoControl":"APTO"}},"hechoCon":[{"loteId":"bf5574f8-b8e2-4aaa-be2b-3ff4fdb841fb","lote":"L-1","producto":"Carne","cantidad":3.5,"unidad":"kg"}],"reservas":[{"pedido":"PED-9","cliente":null,"notaVenta":"NV-000002","estado":"CONSUMIDA"}],"fisico":4,"disponible":2.5,"veReservas":true}""", jsonWeb)!;
Check(trazaLote.Producto.Nombre == "Chorizo" && trazaLote.Orden?.Animal?.Identificacion == "CERDO-9" && trazaLote.HechoCon.Single().Lote == "L-1"
    && trazaLote.Reservas.Single().Cliente is null && trazaLote.Reservas.Single().NotaVenta == "NV-000002" && trazaLote.Disponible == 2.5m && trazaLote.Existencias.Count == 0,
    "La trazabilidad del lote se lee completa de la API: producto, orden, animal, insumos y a qué pedido fue (sin el cliente si el perfil no lo ve)");
var conInventario = Perfil("ALMACEN", perfiles["ALMACEN"]);
var sinInventario = Perfil("VENTAS", perfiles["VENTAS"]);
var loteId = Guid.NewGuid();
Check(TextosSprint6.EnlaceLote(conInventario, loteId, "L<1>").ToString() == $"<a class=\"enlace-lote\" href=\"/Almacen/Lote/{loteId}\">L&lt;1&gt;</a>"
    && TextosSprint6.EnlaceLote(sinInventario, loteId, "L-1").ToString() == "L-1" && TextosSprint6.EnlaceLote(conInventario, null, null).ToString() == "—",
    "El código de un lote es un enlace a su trazabilidad solo para quien consulta inventario");
Check(MenuPrincipal.Secciones(conInventario, "Almacen", "Lote").SelectMany(x => x.Opciones).Single(x => x.Activa).Ruta == "/Almacen/Existencias",
    "La ficha del lote marca Existencias en el menú");
var verPublico = typeof(SGCP.Web.Controllers.ProductoPublicoController).GetMethod("Ver")!;
Check(typeof(SGCP.Web.Controllers.ProductoPublicoController).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), true).Length == 1
    && verPublico.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.HttpGetAttribute), true).Cast<Microsoft.AspNetCore.Mvc.HttpGetAttribute>().Single().Template == "/p/{id:guid}"
    && typeof(SGCP.Web.Controllers.BuscarController).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true).Length == 1,
    "El QR del producto abre /p/{id} sin iniciar sesión; el buscador pide sesión");
// Sprint 6 · stock mínimo.
var stockBajo = System.Text.Json.JsonSerializer.Deserialize<List<ProductoStockBajoDto>>("""
[{"productoId":"b7bcd540-fe2b-4ca0-8a4b-8502a9551c39","codigo":"DEMO-PIE","nombre":"Pierna","unidad":"kg","minimo":10.0,"fisico":0,"reservado":0,"disponible":0,"falta":10.0,"enProduccion":4.5,"agotado":true}]
""", new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
var producto = System.Text.Json.JsonSerializer.Deserialize<ProductoDto>("""{"id":"b7bcd540-fe2b-4ca0-8a4b-8502a9551c39","nombre":"Pierna","stockMinimo":12.5}""",
    new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
Check(stockBajo.Single().Agotado && stockBajo[0].Falta == 10m && stockBajo[0].EnProduccion == 4.5m && producto.StockMinimo == 12.5m,
    "La lista de stock bajo y el mínimo del producto se leen de la API");
var menuStock = MenuPrincipal.Secciones(conInventario, "Almacen", "StockBajo").SelectMany(x => x.Opciones).ToList();
Check(menuStock.Single(x => x.Activa).Ruta == "/Almacen/StockBajo" && !MenuPrincipal.Secciones(sinInventario, "Inicio", "Index").SelectMany(x => x.Opciones).Any(x => x.Ruta == "/Almacen/StockBajo"),
    "«Stock bajo» aparece en Almacén para quien consulta inventario y se marca al abrirlo; Ventas no lo ve");
var rangoMinimo = typeof(SGCP.Web.Models.ViewModels.ProductoFormViewModel).GetProperty("StockMinimo")!.GetCustomAttributes(typeof(System.ComponentModel.DataAnnotations.RangeAttribute), true).Cast<System.ComponentModel.DataAnnotations.RangeAttribute>().Single();
Check(typeof(SGCP.Web.Controllers.ContadoresController).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true).Length == 1
    && !rangoMinimo.IsValid(-1m) && rangoMinimo.IsValid(0m) && rangoMinimo.IsValid(null),
    "Los contadores del menú piden sesión; el stock mínimo es opcional y no admite negativos");
// Sprint 6 · fotos y tienda pública.
var idA = Guid.NewGuid(); var idB = Guid.NewGuid();
var seleccion = SGCP.Web.Controllers.SeleccionTienda.Leer($"{idA}:1.5,{idB}:3,{idA}:9,basura,{Guid.NewGuid()}:-2,{Guid.NewGuid()}:abc");
Check(seleccion.Count == 2 && seleccion[0] == (idA, 1.5m) && seleccion[1] == (idB, 3m) && SGCP.Web.Controllers.SeleccionTienda.Leer(null).Count == 0
    && SGCP.Web.Controllers.SeleccionTienda.Leer(string.Join(",", Enumerable.Range(0, 40).Select(_ => Guid.NewGuid() + ":1"))).Count == 30,
    "«Mi selección» llega a la solicitud de cotización con sus cantidades; lo repetido, negativo o ilegible se descarta");
var negocio = new SGCP.Web.Models.NegocioOpciones { WhatsApp = "59170000000" };
Check(negocio.TieneWhatsApp && negocio.WhatsAppVisible == "70000000" && negocio.EnlaceWhatsApp("Hola & chau") == "https://wa.me/59170000000?text=Hola%20%26%20chau"
    && !new SGCP.Web.Models.NegocioOpciones().TieneWhatsApp && !new SGCP.Web.Models.NegocioOpciones { WhatsApp = "+591 700" }.TieneWhatsApp,
    "El WhatsApp del negocio se configura; sin número válido la tienda no ofrece WhatsApp");
var productoTienda = System.Text.Json.JsonSerializer.Deserialize<ProductoPublicoDto>($$"""{"id":"{{idA}}","nombre":"Costilla","precio":45,"disponible":true,"fotos":["{{idB}}"],"clasificacionId":"{{idA}}"}""",
    new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
Check(productoTienda.Fotos.Single() == idB && productoTienda.ClasificacionId == idA,
    "La tienda lee de la API las fotos del producto y su clasificación");
bool Anonimo(Type t, string? metodo = null) => (metodo is null ? t : (System.Reflection.MemberInfo)t.GetMethods().First(m => m.Name == metodo))
    .GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), true).Length == 1;
string? Politica(string metodo) => typeof(SGCP.Web.Controllers.ProductosController).GetMethods().Single(m => m.Name == metodo)
    .GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true).Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().SingleOrDefault()?.Policy;
bool SoloPost(string metodo) => typeof(SGCP.Web.Controllers.ProductosController).GetMethods().Single(m => m.Name == metodo)
    .GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.HttpPostAttribute), true).Length == 1;
Check(Anonimo(typeof(SGCP.Web.Controllers.TiendaController)) && Anonimo(typeof(SGCP.Web.Controllers.InicioController), "Index")
    && new[] { "SubirFotos", "QuitarFoto", "PortadaFoto" }.All(m => Politica(m) == "catalogo.administrar" && SoloPost(m)),
    "La portada y la tienda se ven sin cuenta; subir, quitar u ordenar fotos pide administrar el catálogo y solo por POST");
// Sprint 6 · ofertas y cupones, «Avísame cuando vuelva» y atención a clientes.
var json = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
var idProducto = Guid.NewGuid();
var pCupon = System.Text.Json.JsonSerializer.SerializeToElement(new SGCP.Web.Controllers.PromocionFormViewModel
    { Tipo = "CUPON", Nombre = " Campaña ", Codigo = " parrilla10 ", ProductoId = idProducto, Porcentaje = 10, Desde = new DateTime(2026, 12, 20), Hasta = new DateTime(2026, 12, 27), UsosMaximos = 50 }.Peticion(), json);
var pOferta = System.Text.Json.JsonSerializer.SerializeToElement(new SGCP.Web.Controllers.PromocionFormViewModel
    { Tipo = "OFERTA", Nombre = "Costilla", Codigo = "NOVA", ProductoId = idProducto, Porcentaje = 15, Desde = new DateTime(2026, 12, 20), Hasta = new DateTime(2026, 12, 20), UsosMaximos = 3 }.Peticion(), json);
Check(pCupon.GetProperty("codigo").GetString() == "PARRILLA10" && pCupon.GetProperty("productoId").ValueKind == System.Text.Json.JsonValueKind.Null && pCupon.GetProperty("nombre").GetString() == "Campaña"
    && pCupon.GetProperty("usosMaximos").GetInt32() == 50
    && pOferta.GetProperty("codigo").ValueKind == System.Text.Json.JsonValueKind.Null && pOferta.GetProperty("productoId").GetGuid() == idProducto
    && pOferta.GetProperty("usosMaximos").ValueKind == System.Text.Json.JsonValueKind.Null
    && pOferta.GetProperty("desde").GetDateTime() == new DateTime(2026, 12, 20, 4, 0, 0) && pOferta.GetProperty("hasta").GetDateTime() == new DateTime(2026, 12, 21, 3, 59, 59),
    "Un cupón lleva su código en mayúsculas y no un producto; una oferta lleva el producto, y sus fechas cubren el día entero en hora de Bolivia");
var opcionesVentas = MenuPrincipal.Secciones(Perfil("VENTAS", perfiles["VENTAS"]), "Atencion", "Index").SelectMany(x => x.Opciones).ToList();
var opcionesComprador = MenuPrincipal.Secciones(Perfil("COMPRADOR", perfiles["COMPRADOR"]), "Avisos", "Index").SelectMany(x => x.Opciones).ToList();
Check(opcionesVentas.Any(x => x.Ruta == "/Promociones" && x.Nombre == "Ofertas y cupones") && opcionesVentas.Single(x => x.Activa).Nombre == "Atención a clientes"
    && opcionesVentas.Any(x => x.Nombre == "Lo que esperan")
    && opcionesComprador.Single(x => x.Activa).Nombre == "Mis avisos" && opcionesComprador.Any(x => x.Nombre == "Atención") && !opcionesComprador.Any(x => x.Ruta == "/Promociones"),
    "Ventas ve «Ofertas y cupones», «Lo que esperan» y «Atención a clientes»; el comprador ve «Mis avisos» y «Atención», no las promociones");
T? Atributo<T>(Type t, string? metodo = null) where T : Attribute => (metodo is null ? t : (System.Reflection.MemberInfo)t.GetMethods().First(m => m.Name == metodo && m.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.HttpPostAttribute), true).Length == 1))
    .GetCustomAttributes(typeof(T), true).Cast<T>().FirstOrDefault();
Check(Atributo<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(typeof(SGCP.Web.Controllers.PromocionesController))?.Policy == "costos.consultar"
    && Atributo<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(typeof(SGCP.Web.Controllers.PromocionesController), "Index")?.Policy == "costos.administrar"
    && Atributo<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(typeof(SGCP.Web.Controllers.PromocionesController), "Estado")?.Policy == "costos.administrar"
    && Atributo<Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute>(typeof(SGCP.Web.Controllers.AvisosController), "Pedir") is not null
    && Atributo<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(typeof(SGCP.Web.Controllers.AvisosController), "Cancelar")?.Roles == "COMPRADOR"
    && Atributo<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(typeof(SGCP.Web.Controllers.AvisosController), "Avisado")?.Policy == "clientes.administrar"
    && Atributo<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(typeof(SGCP.Web.Controllers.AtencionController), "Index")?.Roles == "COMPRADOR"
    && Atributo<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(typeof(SGCP.Web.Controllers.AtencionController), "Atender")?.Policy == "clientes.administrar",
    "Crear o pausar promociones pide administrar costos; «Avísame» se pide desde la tienda (sin sesión lleva a iniciarla); marcar avisado y atender piden administrar clientes");
var productoOferta = System.Text.Json.JsonSerializer.Deserialize<ProductoPublicoDto>($$$"""{"id":"{{{idA}}}","nombre":"Costilla","precio":45,"oferta":{"porcentaje":15,"hasta":"2026-12-28T03:59:59Z","nombre":"Fin de semana"}}""", json)!;
var confirmadoPromo = System.Text.Json.JsonSerializer.Deserialize<PedidoConfirmadoDto>("""{"descuento":{"tipo":"CUPON","importe":48,"detalle":"Cupón PARRILLA20 (20 %)"}}""", json)!;
Check(productoOferta.Oferta?.Porcentaje == 15m && productoOferta.Precio == 45m && confirmadoPromo.Descuento?.Tipo == "CUPON" && confirmadoPromo.Descuento.Importe == 48m,
    "La tienda muestra la oferta junto al precio base y la confirmación del pedido dice qué descuento ganó");
// Sprint 6 · plantillas de WhatsApp, «Por avisar» y «Cómo va tu negocio».
var seguimientoPrueba = new SeguimientoDto { Cliente = "Ana", Pedido = "PED-9", CodigoSeguimiento = "ABCDEFGHJK",
    Pasos = [new PasoSeguimientoDto { Clave = "ENTREGADO", Estado = "HECHO" }] };
Check(TextosSprint6.MensajeSeguimiento(seguimientoPrueba, "https://x/S") == "Hola Ana, tu pedido PED-9 ya fue entregado. ¡Gracias por tu compra! Puedes seguirlo aquí: https://x/S (código ABCDE-FGHJK)."
    && TextosSprint6.MensajeSeguimiento(seguimientoPrueba, "https://x/S", "{cliente}: {pedido} {estado} {enlace} {desconocida}") == "Ana: PED-9 ya fue entregado. ¡Gracias por tu compra! https://x/S {desconocida}"
    && SGCP.Web.Services.PlantillasMensajes.Aplicar("Hola {cliente}, {producto}", new Dictionary<string, string> { ["cliente"] = "Luis" }) == "Hola Luis, {producto}",
    "El aviso del pedido sale de la plantilla del negocio; las variables se reemplazan y lo desconocido queda como está");
var opcionesFinanzas = MenuPrincipal.Secciones(Perfil("FINANZAS", perfiles["FINANZAS"]), "Negocio", "Index").SelectMany(x => x.Opciones).ToList();
Check(opcionesFinanzas.Single(x => x.Activa).Nombre == "Cómo va tu negocio" && opcionesFinanzas.Any(x => x.Ruta == "/Mensajes" && x.Nombre == "Por avisar")
    && !MenuPrincipal.Secciones(Perfil("ALMACEN", perfiles["ALMACEN"]), "Inicio", "Index").SelectMany(x => x.Opciones).Any(x => x.Ruta is "/Negocio" or "/Mensajes")
    && !opcionesComprador.Any(x => x.Ruta is "/Negocio" or "/Mensajes"),
    "«Cómo va tu negocio» lo ve quien maneja dinero y «Por avisar» quien atiende clientes; Almacén y el comprador no");
Check(Atributo<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(typeof(SGCP.Web.Controllers.MensajesController))?.Policy == "clientes.consultar"
    && Atributo<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(typeof(SGCP.Web.Controllers.MensajesController), "Plantillas")?.Policy == "clientes.administrar"
    && Atributo<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(typeof(SGCP.Web.Controllers.MensajesController), "Restaurar")?.Policy == "clientes.administrar"
    && Atributo<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(typeof(SGCP.Web.Controllers.NegocioController))?.Policy == "saldos.consultar"
    && Atributo<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(typeof(SGCP.Web.Controllers.MensajeEnviadoController)) is { Policy: null },
    "Cambiar plantillas pide administrar clientes; el registro de lo enviado basta con la sesión (el repartidor también avisa)");
var negocioPrueba = System.Text.Json.JsonSerializer.Deserialize<NegocioDto>("""{"meses":[{"mes":"2026-12","nombre":"dic 2026","vendido":120.5,"cobrado":100}],"resumen":{"mes":"2026-12","variacion":-12.5,"texto":"Resumen"},"sinMovimiento":[{"producto":"Manteca","stock":8}]}""", json)!;
var pendientePrueba = System.Text.Json.JsonSerializer.Deserialize<List<PendienteMensajeDto>>("""[{"clave":"COBRO_VENCIDO","referencia":"x","enlaceWhatsApp":"https://wa.me/591","ir":"/Pedidos"}]""", json)!;
Check(negocioPrueba.Meses.Single().Vendido == 120.5m && negocioPrueba.Resumen.Variacion == -12.5m && negocioPrueba.SinMovimiento.Single().Stock == 8
    && pendientePrueba.Single().EnlaceWhatsApp == "https://wa.me/591",
    "La web lee de la API los 12 meses, el resumen, lo que no se mueve y lo que falta avisar");
// Sprint 6 · «Mi cuenta», cancelar una solicitud y «quiero recibir ofertas».
string[] Roles(Type t, string metodo) => t.GetMethods().First(m => m.Name == metodo && m.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.HttpPostAttribute), true).Length == 1)
    .GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true).Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>()
    .Select(x => x.Roles ?? x.Policy ?? "").ToArray();
var cuentaCtl = typeof(SGCP.Web.Controllers.MiCuentaController);
Check(Atributo<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(cuentaCtl) is { Policy: null, Roles: null }
    && Roles(cuentaCtl, "Ofertas").Contains("COMPRADOR") && Roles(cuentaCtl, "Eliminar").Contains("COMPRADOR")
    && Roles(cuentaCtl, "Clave").Length == 0 && Roles(cuentaCtl, "CerrarSesiones").Length == 0
    && Roles(typeof(SGCP.Web.Controllers.CotizacionesController), "Cancelar") is var cancelar && cancelar.Contains("COMPRADOR") && cancelar.Contains("cotizaciones.solicitar"),
    "«Mi cuenta» (sesiones y contraseña) es para todos; recibir ofertas, eliminar la cuenta y cancelar una solicitud, solo para el comprador");
var ultimas = perfiles.Keys.Select(r => MenuPrincipal.Secciones(Perfil(r, perfiles[r]), "MiCuenta", "Index").Last()).ToList();
Check(ultimas.All(x => x.Titulo == "MI CUENTA" && x.Opciones.Single() is { Ruta: "/MiCuenta", Activa: true }),
    "Todos los perfiles, también el comprador, tienen «Mi cuenta» al final del menú");
var cuentaPrueba = System.Text.Json.JsonSerializer.Deserialize<CuentaDto>("""{"login":"ana","comprador":true,"recibeOfertas":true,"recibeOfertasDesde":"2026-12-21T12:00:00Z","sesiones":[{"dispositivo":"Chrome en Windows","actual":true},{"dispositivo":"Safari en iPhone","actual":false}]}""", json)!;
var clientePrueba = System.Text.Json.JsonSerializer.Deserialize<ClienteDto>("""{"nombre":"Ana","recibeOfertas":true}""", json)!;
Check(cuentaPrueba.Sesiones.Count(x => x.Actual) == 1 && cuentaPrueba.Sesiones[1].Dispositivo == "Safari en iPhone" && cuentaPrueba.RecibeOfertas
    && clientePrueba.RecibeOfertas && !new RegistroViewModel().RecibirOfertas && !new ActivarCuentaViewModel().RecibirOfertas,
    "La web lee las sesiones y el permiso de ofertas; al crear la cuenta, recibir ofertas empieza sin marcar");
Check(FiltroCotizacion.Opciones.Any(x => x.Valor == "CANCELADA") && SGCP.Web.Models.ViewModels.Reportes.Estados("COTIZACIONES").Contains("CANCELADA")
    && new SGCP.Web.Controllers.EliminarCuentaViewModel().Entiendo == false
    && new SGCP.Web.Controllers.EliminarCuentaViewModel { Clave = "x" } is var sinMarcar
    && !System.ComponentModel.DataAnnotations.Validator.TryValidateObject(sinMarcar, new(sinMarcar), null, true)
    && new SGCP.Web.Controllers.EliminarCuentaViewModel { Clave = "x", Entiendo = true } is var marcada
    && System.ComponentModel.DataAnnotations.Validator.TryValidateObject(marcada, new(marcada), null, true),
    "Las cotizaciones canceladas por el cliente se pueden filtrar; eliminar la cuenta exige marcar «Entiendo»");
Check(Textos.Estado("PENDIENTE_ACUERDO")=="Pendiente de acuerdo" && Textos.Estado("FABRICACION")=="Fabricación" && Textos.Estado("CARNE_FRESCA")=="Carne fresca"
    && Textos.Estado("CONTADO")=="Contado" && Textos.Estado(null)=="—", "Los estados internos se muestran en texto para personas");
Check(Textos.Unidad(15,"unidad")=="unidades" && Textos.Unidad(1,"unidad")=="unidad" && Textos.Unidad(2.5m,"kg")=="kg", "«unidad» va en plural y kg no cambia");
Check(Textos.Accion("INICIAR_SESION")=="Iniciar sesión" && Textos.Accion("REGISTRAR_PAGO REC-003")=="Registrar pago REC-003"
    && Textos.Modulo("ClasificacionProducto")=="Clasificaciones", "Auditoría: acciones y módulos legibles, con los códigos intactos");
Check(new AuditoriaFiltroViewModel { Accion = " registrar pago " }.Consulta().Contains("accion=REGISTRAR_PAGO")
    && new AuditoriaFiltroViewModel { Accion = "sesión" }.Consulta().Contains("accion=SESION"), "El filtro de acción busca como guarda la API, sin tildes");
// Sprint 6 · Catálogo sin señal
var precioSinSenal = System.Text.Json.JsonSerializer.Deserialize<PrecioDto>("""{"precioVenta":50,"vigenteDesde":"2026-12-22T17:00:00Z","registradoEn":"2026-12-22T17:00:00Z","escritoEn":"2026-12-22T14:00:00Z","registradoPor":"Lucía Méndez"}""", json)!;
var precioAnterior = System.Text.Json.JsonSerializer.Deserialize<PrecioDto>("""{"precioVenta":45,"vigenteDesde":"2026-12-01T12:00:00Z"}""", json)!;
Check(precioSinSenal.EscritoEn < precioSinSenal.RegistradoEn && precioSinSenal.RegistradoPor == "Lucía Méndez" && precioAnterior.EscritoEn is null && precioAnterior.RegistradoEn is null,
    "El historial de precios lee cuándo se escribió sin señal, cuándo llegó y quién; la API anterior sigue funcionando");
var productoVersion = System.Text.Json.JsonSerializer.Deserialize<ProductoDto>("""{"nombre":"Costilla","version":4}""", json)!;
var formProducto = System.Text.Json.JsonSerializer.Deserialize<ProductoFormViewModel>(System.Text.Json.JsonSerializer.Serialize(productoVersion), json)!;
Check(productoVersion.Version == 4 && formProducto.VersionBase is null && new ProductoFormViewModel().VersionBase is null,
    "La versión del producto se lee; el formulario la manda como «versionBase» solo al editar (un producto nuevo va sin ella)");
var solicitudCambio = System.Text.Json.JsonSerializer.Deserialize<CotizacionDto>("""{"estado":"BORRADOR","cambiosDePrecio":[{"producto":"Costilla","antes":45,"ahora":50,"desde":"2026-12-22T17:00:00Z"}]}""", json)!;
var solicitudVieja = System.Text.Json.JsonSerializer.Deserialize<CotizacionDto>("""{"estado":"BORRADOR"}""", json)!;
Check(solicitudCambio.CambiosDePrecio.Single() is { Producto: "Costilla", Antes: 45m, Ahora: 50m } && solicitudVieja.CambiosDePrecio.Count == 0,
    "Ventas ve en la solicitud qué precios cambiaron desde que el cliente pidió; sin el dato (API anterior), no se muestra aviso");
// Sprint 6 · Correcciones de la API (v6.1.19)
var saldoNeto = System.Text.Json.JsonSerializer.Deserialize<SaldoCargoDto>("""{"tipo":"PRODUCTO","importe":84,"aplicado":0,"saldo":71.4,"descontado":12.6}""", json)!;
var saldoViejo = System.Text.Json.JsonSerializer.Deserialize<SaldoCargoDto>("""{"tipo":"PRODUCTO","importe":84,"aplicado":0,"saldo":84}""", json)!;
Check(saldoNeto.Descontado == 12.6m && saldoNeto.Saldo == 71.4m && saldoViejo.Descontado == 0,
    "Cobranza lee cuánto le resta el descuento a cada producto; con la API anterior no muestra la columna");
var confirmadoApi = System.Text.Json.JsonSerializer.Deserialize<PedidoConfirmadoDto>("""{"codigo":"PED-010","condicionRegistrada":true}""", json)!;
var confirmadoViejo = System.Text.Json.JsonSerializer.Deserialize<PedidoConfirmadoDto>("""{"codigo":"PED-010"}""", json)!;
Check(confirmadoApi.CondicionRegistrada && !confirmadoViejo.CondicionRegistrada,
    "Al confirmar al contado, la web no registra la condición si la API ya lo hizo; con la API anterior la registra ella");
var cuponPeticion = System.Text.Json.JsonSerializer.Serialize(new SGCP.Web.Controllers.PromocionFormViewModel { Tipo = "CUPON", Nombre = "Grande", Codigo = "x90", Porcentaje = 90, Desde = DateTime.Today, Hasta = DateTime.Today, ConfirmarMargenNoPositivo = true }.Peticion(), json);
Check(cuponPeticion.Contains("\"confirmarMargenNoPositivo\":true") && cuponPeticion.Contains("\"codigo\":\"X90\"")
    && System.Text.Json.JsonSerializer.Serialize(new SGCP.Web.Controllers.PromocionFormViewModel { Nombre = "x", Desde = DateTime.Today, Hasta = DateTime.Today }.Peticion(), json).Contains("\"confirmarMargenNoPositivo\":false"),
    "La promoción manda la confirmación de vender sin ganancia solo si se marcó la casilla");
// Sprint 6 · Barrido de la web fusionada (22 dic)
var borrada = System.Text.Json.JsonSerializer.Deserialize<PapeleraElementoDto>("""{"tipo":"Usuario","codigo":"","restaurable":false}""", json)!;
var vieja = System.Text.Json.JsonSerializer.Deserialize<PapeleraElementoDto>("""{"tipo":"Producto","codigo":"MAT-01"}""", json)!;
Check(!borrada.Restaurable && vieja.Restaurable,
    "La papelera no ofrece restaurar una cuenta que borró su titular; con la API anterior todo se puede restaurar como antes");
ClaimsPrincipal Con(params string[] permisos) => new(new ClaimsIdentity(permisos.Select(x => new Claim("permiso", x)), "prueba"));
var idPedido = Guid.NewGuid();
Check(Enlaces.Pedido(Con("pedidos.consultar"), idPedido, "PED-001").ToString()!.Contains($"href=\"/Pedidos/Detalle/{idPedido}\"")
    && Enlaces.Pedido(Con("inventario.consultar"), idPedido, "PED-001", "strong") is var texto && Html(texto) == "<span class=\"strong\">PED-001</span>"
    && Html(Enlaces.Cotizacion(Con("pedidos.consultar"), Guid.NewGuid(), "COT-<1>")) == "<span>COT-&lt;1&gt;</span>",
    "Un pedido o una cotización es enlace solo para quien puede abrirlo; para el resto, el código como texto (escapado)");
Check(Reportes.Texto("PENDIENTE_PESAJE") == "Falta el pesaje" && Reportes.Texto("CREDITO") == "Crédito" && Reportes.Texto("EN_REVISION_NUEVA") == "En revision nueva"
    && Reportes.Texto("PED-001") == "PED-001" && Reportes.Texto("María Quispe") == "María Quispe"
    && Reportes.Celda("Estado", System.Text.Json.JsonDocument.Parse("\"PENDIENTE_ACUERDO\"").RootElement) == "Pendiente de acuerdo"
    && Reportes.Celda("Código", System.Text.Json.JsonDocument.Parse("\"CARC\"").RootElement) == "CARC",
    "Los reportes muestran estados y modalidades en palabras; códigos, números y nombres quedan como están");
// Sprint 6 · Filtros y paginación en todas las listas
Microsoft.AspNetCore.Http.HttpRequest Url(string consulta) { var c = new Microsoft.AspNetCore.Http.DefaultHttpContext(); c.Request.QueryString = new Microsoft.AspNetCore.Http.QueryString(consulta); return c.Request; }
var estado = FiltrosLista.DeCodigos("estado", "Estado", "Todos", ["ACTIVA", "PAUSADA"]);
var filtro = FiltroLista.Leer(Url("?busqueda=%20Maria%20&estado=PAUSADA&tamanoPagina=10&pagina=2&clienteId=abc&tipo=VENTAS"), selects: estado);
Check(filtro.Busqueda == "Maria" && filtro.Valor("estado") == "PAUSADA" && filtro.TamanoPagina == 10 && filtro.Pagina == 2 && filtro.Activo
    && filtro.Conservar.Count == 2 && filtro.Conservar["clienteId"] == "abc" && filtro.Coincide("María Quispe") && !filtro.Coincide("Pedro")
    && estado.Opciones.Select(x => x.Texto).SequenceEqual(["Activa", "Pausada"]),
    "Los filtros se leen de la URL, buscan sin distinguir tildes ni mayúsculas y conservan los demás parámetros (cliente, tipo de reporte)");
var malo = FiltroLista.Leer(Url("?tamanoPagina=7&pagina=-3&estado=INVENTADO&desde=2026-12-31&hasta=2026-01-01"), selects: FiltrosLista.SiNo("estado", "E", "T", "S", "N"));
Check(malo.TamanoPagina == 20 && malo.Pagina == 1 && malo.Valor("estado") is null && malo.Desde == new DateOnly(2026, 1, 1) && malo.Hasta == new DateOnly(2026, 12, 31),
    "Un tamaño de página raro vuelve a 20, una página negativa a la 1, un estado inventado se ignora y un rango al revés se ordena");
var pagina = FiltroLista.Leer(Url("?tamanoPagina=10&pagina=9")).Paginar(Enumerable.Range(1, 25), 25);
Check(pagina.Paginacion.Pagina == 3 && pagina.Paginacion.TotalPaginas == 3 && pagina.Elementos.SequenceEqual([21, 22, 23, 24, 25]) && !pagina.SinResultados,
    "25 registros a 10 por página son 3 páginas; pedir la 9 muestra la última, no una lista vacía");
var sub = FiltroLista.Sub(Url("?ltbusqueda=lot-2&busqueda=otra&lttamanoPagina=10"), "lt", new[] { "LOT-1", "LOT-2", "LOT-20" }, x => [x]);
var nada = FiltroLista.Sub(Url("?ltbusqueda=zz"), "lt", new[] { "LOT-1" }, x => [x]);
Check(sub.Elementos.SequenceEqual(["LOT-2", "LOT-20"]) && sub.Filtro.Conservar["busqueda"] == "otra" && sub.Filtro.Ancla == "lista-lt" && sub.Filtro.TamanoInicial == 10
    && nada.SinResultados && nada.HayRegistros,
    "Una lista de una ficha filtra con su propio prefijo, no toca los filtros de las otras listas y distingue «nada coincide» de «no hay nada»");
var fechas = FiltroLista.Leer(Url("?desde=2026-12-22&hasta=2026-12-22"));
Check(fechas.EnRango(new DateTime(2026, 12, 23, 3, 30, 0, DateTimeKind.Utc)) && !fechas.EnRango(new DateTime(2026, 12, 23, 4, 30, 0, DateTimeKind.Utc)) && !fechas.EnRango(null),
    "Las fechas se comparan en días de Bolivia: las 23:30 del 22 en Bolivia todavía son el 22");
Check(filtro.ParaApi() == "pagina=2&tamanoPagina=10&busqueda=Maria" && Reportes.Texto("ALMACEN") == "Almacén" && Reportes.Texto("DESHABILITADO") == "Deshabilitado",
    "La búsqueda, la página y el tamaño pasan a la API tal cual; los roles y estados de usuario se leen en palabras");
static string Html(Microsoft.AspNetCore.Html.IHtmlContent c) { using var w = new StringWriter(); c.WriteTo(w, System.Text.Encodings.Web.HtmlEncoder.Default); return w.ToString(); }
Console.WriteLine($"RESULTADO WEB: {numero} comprobaciones de compatibilidad correctas.");
if (args.Contains("--seguimientos")) await SeguimientosIntegracion.Ejecutar();
