# Guía Completa de Funcionamiento, Código y Defensa — 100CIA café · ATLÁNTICO

Esta guía resume **el funcionamiento completo**, **los conceptos teóricos de la asignatura (`/documentos`)**, **la explicación línea por línea del código actual** y **los argumentos técnicos para defender cada decisión en clase**.

---

## 1. Visión General del Proyecto

El sistema implementa una **plataforma distribuida de gestión de pedidos para la cafetería universitaria 100CIA café (UNEATLÁNTICO)** desarrollada en **.NET 10 y C#**, dividida en **4 proyectos** dentro de [SistemasDistrubuidosProyectoFinal.sln](SistemasDistrubuidosProyectoFinal/SistemasDistrubuidosProyectoFinal.sln):

1. **`Compartido`** (`Class Library` → `Compartido.dll`): contiene los contratos de datos (DTOs), el cliente HTTP REST (`CafeteriaApiClient`) y el estilo visual común (`TemaAtlantico`).
2. **`Servidor`** (`ASP.NET Core Web API`): servicio central *stateless* que expone la API REST en `http://localhost:5050`, valida reglas de negocio, controla el stock con exclusión mutua (`lock`) y persiste el estado en `Data/cafeteria_data.json`.
3. **`Cliente`** (`Windows Forms` → `ClienteFrm`): aplicación de escritorio para **Alumnos** y **Profesores** que dibuja la carta oficial de `/images`, permite construir un carrito, enviar pedidos (`POST /api/pedidos`), seguir su estado y cancelar pedidos pendientes.
4. **`Pedidos`** (`Windows Forms` → `PedidosFrm`): panel de cocina que consulta periódicamente al servidor (`GET /api/pedidos` cada 2 s), avisa con un sonido cuando entra un pedido nuevo y permite cambiar su estado (`Pendiente` → `EnPreparacion` → `Listo` → `Entregado` o `Cancelado`).

### Recorrido completo de un pedido (flujo de extremo a extremo)

```mermaid
sequenceDiagram
    participant C as ClienteFrm (WinForms)
    participant API as Servidor REST (:5050)
    participant ST as CafeteriaStore (lock + JSON)
    participant P as PedidosFrm (Cocina)

    C->>API: GET /api/alimentos (cada 3s)
    API->>ST: ObtenerAlimentos() [lock + Clonar]
    ST-->>C: 200 OK + JSON (31 platos)

    Note over C: Usuario elige platos y pulsa "Enviar Pedido"
    C->>API: POST /api/pedidos (JSON cliente + items)
    API->>ST: CrearPedido() [lock] -> valida stock -> descuenta -> guarda .tmp + Move
    ST-->>C: 201 Created + Ticket PED-0001

    Note over P: Timer cada 2s detecta nuevo Max(Id)
    P->>API: GET /api/salud + GET /api/pedidos
    API-->>P: 200 OK + PED-0001 (Pendiente) + aviso sonoro

    Note over P: Cocinero pulsa "1. En Preparación" / "2. Listo"
    P->>API: PATCH /api/pedidos/1/estado {"estado":"Listo"}
    API->>ST: ActualizarEstadoPedido() [lock]
    ST-->>P: 200 OK

    C->>API: GET /api/pedidos (pestaña Mis Pedidos)
    API-->>C: PED-0001 ahora figura "Listo para recoger"
```

---

## 2. Conceptos Teóricos para Entender y Defender el Proyecto

### 2.1 ¿Qué es un Sistema Distribuido? (Tema 2)
Es un conjunto de componentes/procesos independientes conectados en red que coordinan sus acciones mediante **mensajes** y dan al usuario la impresión de ser un único sistema coherente. En nuestro proyecto hay **al menos 3 procesos independientes** (`Servidor`, uno o varios `Cliente` y `Pedidos`) que pueden ejecutarse en la misma máquina o en máquinas distintas de la red del aula (`http://IP_SERVIDOR:5050`).

Tiene **3 consecuencias directas** vistas en clase:
1. **Concurrencia:** varios `Cliente` y `Pedidos` acceden a la vez al mismo catálogo y pedidos → resuelto con `lock (_sync)` en `CafeteriaStore`.
2. **Inexistencia de reloj global:** los relojes de los PCs clientes pueden diferir → todas las marcas temporales (`FechaCreacionUtc`, `FechaActualizacionUtc`) las genera el `Servidor` en **UTC**, y los clientes solo las convierten a hora local al mostrarlas (`.ToLocalTime()`).
3. **Fallos independientes:** si `Cliente` se cierra o pierde red, `Servidor` y `Pedidos` siguen funcionando; si `Servidor` cae, los clientes no se bloquean ni cierran abruptamente, sino que muestran `"Sin conexión"` y capturan las excepciones de red.

#### Las 8 falsas suposiciones de Peter Deutsch (Tema 2) y cómo se contemplan aquí
- *La red es confiable / la latencia es cero:* por eso `CafeteriaApiClient` fija `Timeout = 8s` (`CafeteriaApiClient.cs:14`) y todas las llamadas están envueltas en `try/catch` asíncrono con aviso en barra de estado.
- *La topología no cambia:* tanto `ClienteFrm` como `PedidosFrm` permiten cambiar la URL del servidor en caliente desde la barra superior o mediante la variable de entorno `CAFETERIA_API_URL`.

### 2.2 Arquitectura Cliente-Servidor, 3 Capas y SOA (Tema 3)
- **Cliente-Servidor:** `Servidor` actúa de forma pasiva esperando peticiones HTTP; `Cliente` y `Pedidos` actúan de forma activa consumiendo servicios.
- **Arquitectura en 3 Capas lógicas:**
  1. **Presentación:** `ClienteFrm.cs` y `PedidosFrm.cs` (WinForms). Solo muestran datos y capturan eventos del usuario. No acceden jamás a ficheros ni calculan reglas de negocio finales.
  2. **Negocio / Servicio:** Controladores REST (`AlimentosController`, `PedidosController`) y `CafeteriaStore` (reglas: no pedir sin stock, no modificar pedidos terminales, restaurar stock al cancelar).
  3. **Datos:** Persistencia atómica en `Data/cafeteria_data.json` encapsulada dentro de `CafeteriaStore`.
- **Clientes Ligeros vs. Pesados:** nuestros clientes WinForms son **clientes ligeros en reglas de negocio** (toda la lógica crítica de stock, precios finales y estados reside en el servidor), aunque gestionen una interfaz gráfica rica local.
- **Principios SOA aplicados:** bajo acoplamiento (*loose coupling*), servicios autónomos y **compartición de esquemas/contratos, no de lógica** mediante `Compartido.dll`.

### 2.3 ¿Qué es REST? (Tema 5)
**REST (*Representational State Transfer*)**, definido por Roy Fielding en el año 2000, **no es un protocolo**, sino un **estilo arquitectónico** basado en HTTP que sigue cuatro pilares aplicados al 100 % en este proyecto:

1. **Recursos con URIs claras:**
   - `/api/salud` (estado del servicio)
   - `/api/alimentos` y `/api/alimentos/{id}` (recurso carta)
   - `/api/pedidos` y `/api/pedidos/{id}` (recurso pedidos)
2. **Verbos HTTP estándar con semántica CRUD:**
   - `GET`: lectura sin efectos secundarios (obtener carta o pedidos).
   - `POST`: creación de nuevos recursos (crear alimento o registrar pedido).
   - `PUT`: actualización completa de un recurso existente (editar alimento).
   - `PATCH`: modificación parcial (cambiar disponibilidad o estado de un pedido).
   - `DELETE`: eliminación de un recurso.
3. **Stateless (sin estado de sesión en servidor):** cada petición HTTP contiene toda la información necesaria. El servidor **no guarda** quién tiene abierta la ventana, ni su carrito, ni sesiones en RAM. Si el servidor se reinicia en mitad de una clase, los clientes continúan operando sin perder sesión y el estado real sigue persistido en JSON.
4. **Representación ligera (JSON) + Códigos de estado HTTP reales:**
   - `200 OK` (consulta/actualización correcta)
   - `201 Created` (creación con cabecera `Location`)
   - `204 No Content` (borrado correcto)
   - `400 Bad Request` (datos inválidos)
   - `404 Not Found` (ID inexistente)
   - `409 Conflict` (nombre duplicado, sin stock o transición prohibida).

### 2.4 ¿Qué es SOAP y por qué NO se ha usado SOAP (ni Remoting ni Sockets)?
En los apuntes (Temas 4 y 5) se estudian varias tecnologías distribuidas en .NET. En la defensa puedes explicarlo así:

| Tecnología | Qué es | Por qué **NO** se ha usado en este proyecto |
| :--- | :--- | :--- |
| **SOAP / WCF** | **Protocolo** oficial (W3C) basado en mensajes **XML** pesados (`Envelope`, `Header`, `Body`), contratos WSDL rígidos y generación de proxies WCF (`WS-*`). | 1) Requiere sobrecarga XML y generación de proxies rígidos. 2) WCF clásico es propio de .NET Framework Windows y no está pensado para servicios ligeros modernos en .NET 10 multiplataforma. 3) El requisito explícito es **100 % REST**, mucho más ligero con JSON, fácil de probar con navegador/`curl`/Postman y estándar actual en microservicios. |
| **.NET Remoting** | Antigua API de .NET Framework (`MarshalByRefObject`, `TcpChannel`) con serialización binaria propietaria (similar a Java RMI). | Acopla cliente y servidor exclusivamente a .NET Framework Windows, está obsoleto/eliminado en .NET moderno (.NET Core / .NET 5-10) y rompe la interoperabilidad multiplataforma. |
| **Sockets TCP (`TcpListener`/`TcpClient`)** | Comunicación de bajo nivel enviando bytes ASCII/XML por flujos (`NetworkStream`). | Obliga a reinventar manualmente el protocolo de aplicación, el entramado de mensajes (*framing*), el enrutamiento de operaciones, la gestión de cabeceras y la serialización. HTTP/REST ya resuelve todo eso de forma estándar. |

**Conclusión de defensa:** REST sobre ASP.NET Core ofrece **interoperabilidad total** (cualquier cliente HTTP/Postman/navegador puede consumir la API), **simplicidad** (menos líneas de código), **formato JSON compacto** y **desacoplamiento total** entre servidor y clientes.

### 2.5 Programación Multihilo / Concurrencia (Tema 4) y Asíncrona (Tema 8)
- **En el `Servidor` (Multihilo con `lock`):** Kestrel (el servidor web de ASP.NET Core) atiende cada petición HTTP en un hilo del *ThreadPool*. Si dos alumnos piden el último bocadillo a la vez, se produciría una **condición de carrera** (*race condition*). Por eso todas las secciones críticas en `CafeteriaStore` están protegidas con `lock (_sync)` (equivalente a `Monitor.Enter`/`Exit` visto en el Tema 4).
- **En `Cliente` y `Pedidos` (`async`/`await`):** Si usáramos llamadas síncronas (`.Result` o `.Wait()`), durante esos milisegundos de red (o hasta 8 s si el servidor está apagado) la ventana de WinForms quedaría congelada ("No responde"). Con `async Task` + `await _http.GetAsync(...)`, el hilo de UI queda libre mientras espera la respuesta de red y se reanuda al completarse la `Task<T>` (Tema 8).

### 2.6 Relación con Cloud Computing (Tema 7)
Al ser `Servidor` un proyecto `net10.0` puro (sin dependencia de `Windows Forms` gracias al multi-targeting de `Compartido`), se puede desplegar tal cual en la nube:
- **IaaS** (ej. máquina virtual EC2 / Azure VM instalando .NET).
- **PaaS** (ej. Azure App Service desplegando el binario de `Servidor` directamente, sin mantener sistema operativo).
- **SaaS** para los usuarios finales si se expusiera la API a clientes web/móvil.

---

## 3. Explicación Línea por Línea de Cada Archivo del Proyecto

### 3.1 `Compartido/Compartido.csproj` (17 líneas)
- **L1-L7:** Define la biblioteca `.dll` con `<TargetFrameworks>net10.0;net10.0-windows</TargetFrameworks>`.
- **L9-L11:** Solo habilita `<UseWindowsForms>true</UseWindowsForms>` cuando se compila para `net10.0-windows` (`Cliente` y `Pedidos`).
- **L13-L15:** Excluye `TemaAtlantico.cs` cuando se compila para `net10.0` (`Servidor`).
- **¿Por qué así y no 3 proyectos copiando archivos o una librería Windows-only?**
  - Si `Compartido` fuera solo `net10.0-windows`, `Servidor` (`net10.0`) no podría referenciarlo sin perder su carácter multiplataforma (Linux/Docker/PaaS).
  - Si no existiera `Compartido`, habría que triplicar DTOs y duplicar `CafeteriaApiClient` y `TemaAtlantico` en `Cliente` y `Pedidos`, violando el principio DRY y aumentando ~400 líneas innecesarias.

---

### 3.2 `Compartido/Modelos.cs` (103 líneas)
- **L6-L17 (`TipoCliente`):** Constantes `Alumno` y `Profesor` y método `Normalizar` que acepta variantes (`"estudiante"`, `"docente"`, espacios o mayúsculas) devolviendo `null` si es inválido.
- **L19-L40 (`EstadoPedido`):** Constantes de la máquina de estados (`Pendiente`, `EnPreparacion`, `Listo`, `Entregado`, `Cancelado`), `Normalizar`, `EsActivo` (L37), `EsTerminal` (L38) y `Legible` (L39, para mostrar texto amigable en la UI sin perder identificadores limpios en JSON).
- **L42-L55 (`CafeteriaFormato`):**
  - **L44:** `CultureInfo("es-ES")` para formatear siempre `7,00 €` con coma decimal independientemente de la configuración regional del SO.
  - **L45 & L48-L54:** `OrdenCategorias` y `NotaCategoria` replican el orden y los textos exactos de la carta física de `/images` (p. ej., *"Hazlas doble de carne por 3,95 €"*, *"Todos nuestros sándwiches van acompañados de patatas fritas"*, *"Exclusivo personal y estudiantes..."*).
- **L57-L95 (`Alimento`, `LineaPedido`, `Pedido`):**
  - **L63, L76, L77, L93:** Todos los precios y totales usan **`decimal`**, nunca `double` o `float`, para evitar errores de redondeo en coma flotante binaria en importes monetarios (como se enfatiza también en el ejercicio de la Calculadora).
  - **L67:** `[JsonIgnore] public bool SePuedePedir => Disponible && Stock > 0;` — propiedad calculada solo en memoria, sin redundancia en el JSON persistido.
  - **L68, L78, L94 (`Clonar()`):** copia profunda de `Alimento` y `Pedido` (incluyendo sus `Items`) para devolver instantáneas seguras fuera del `lock`.
- **L97-L103 (DTOs como `record`):** `AlimentoRequest`, `DisponibilidadRequest`, `CrearPedidoItemRequest`, `CrearPedidoRequest`, `ActualizarEstadoRequest`, `ErrorResponse`, `SaludResponse`.
  - **¿Por qué llevan valores por defecto (`= ""`, `= null`, `= 0`)?** En `System.Text.Json`, si un parámetro de constructor posicional de un `record` no tiene valor por defecto y un cliente (`curl`/Postman) omite un campo opcional como `"descripcion"` o `"notas"`, la deserialización falla antes de llegar al controlador. Con valores por defecto, los campos opcionales pueden omitirse y las validaciones semánticas de `CafeteriaStore` devuelven un `ErrorResponse` claro en español.

---

### 3.3 `Compartido/CafeteriaApiClient.cs` (72 líneas)
- **L7-L10 (`ApiException`):** encapsula el código HTTP (`StatusCode`) y el mensaje legible devuelto por el servidor.
- **L12-L18:** `CafeteriaApiClient` implementa `IDisposable` y mantiene **una única instancia de `HttpClient`** (`_http`) con `Timeout = TimeSpan.FromSeconds(8)` y deserialización JSON *case-insensitive*.
  - **¿Por qué un solo `HttpClient` y no `using var http = new HttpClient()` en cada llamada?** Crear y destruir `HttpClient` en cada petición (cada 2 segundos con el `Timer`) agota los puertos TCP disponibles en Windows (*socket exhaustion*). Reutilizar uno por ventana cliente con `Timeout` de 8 s es la buena práctica oficial de Microsoft Learn (enlazada en el Tema 5).
- **L20-L48:** Métodos asíncronos mapeados 1 a 1 a los endpoints REST (`GET /api/salud`, `GET /api/alimentos`, `POST /api/pedidos`, `GET /api/pedidos` con query string segura mediante `Uri.EscapeDataString`, `PATCH /api/pedidos/{id}/estado`, `CancelarPedidoAsync`, `DELETE /api/pedidos/{id}`).
- **L50-L63 (`EnviarAsync<T>` y `ErrorAsync`):** método genérico centralizado que usa `using var resp = await req;` (libera la respuesta HTTP inmediatamente), deserializa el cuerpo si `IsSuccessStatusCode` o extrae `ErrorResponse.Mensaje` del servidor en caso de error `4xx`/`5xx`.
- **L65-L69 (`NormalizarUrl`):** añade `http://` si el usuario escribe solo `localhost:5050` y elimina barras finales.

---

### 3.4 `Compartido/TemaAtlantico.cs` (131 líneas)
- **L8-L16:** Paleta exacta de `/images`: fondo degradado azul hielo (`FondoTop` `#DCE8F2`, `FondoBottom` `#C8D8E6`), azul del logo (`#2E5E99`), azul Atlántico de títulos (`#164682`), azul marino de cabecera (`#0D2C54`) y tinta oscura (`#181C22`).
- **L18-L23:** Tipografías fieles a la carta impresa:
  - `FuenteCategoria`: `Segoe Print` 14.5pt Bold (estilo manuscrito para *Ensaladas*, *Hamburguesas*, *Bocadillos*, etc.).
  - `FuentePlato`: `Arial` 9.5pt Bold (mayúsculas de platos y precios).
  - `FuenteDescripcion` / `FuenteNota`: `Georgia` 9pt regular e itálica (descripciones y notas al pie).
- **L25-L34 (`AplicarFondoCarta`):** pinta el degradado vertical azul hielo y fuerza repintado al redimensionar.
- **L36-L85 (`CrearHeader` y `CrearLogo100Cia`):** dibuja mediante GDI+ el bloque cuadrado `100 / CIA / café` junto a la insignia `ATLÁNTICO`, usando bloques `using` en todos los `SolidBrush`, `Pen` y `Font` para evitar fugas de recursos GDI al repintar la ventana.
  - **¿Por qué dibujado por código y no en `.resx` con imágenes PNG?** Elimina archivos `.resx` XML de 120 líneas, evita rutas de imágenes rotas al mover el ejecutable y escala nítidamente en pantalla.
- **L87-L130:** Helpers reutilizables `Lbl`, `CrearBoton`, `CrearGrid` (tabla de solo lectura estilizada), `AgregarColumna` y `ColoresEstado` (tabla de colores uniforme para los 5 estados de pedido).

---

### 3.5 `Servidor/Program.cs` (46 líneas)
- **L6-L8:** Si no se especifica URL por configuración (`appsettings.json`), variable de entorno (`ASPNETCORE_URLS`) o argumento `--urls`, arranca escuchando en `http://*:5050` (todas las interfaces de red, no solo `localhost`, para poder conectar desde otros PCs en clase).
- **L10-L12 & L15:** Registra `CafeteriaStore` como **Singleton** (estado único compartido por todas las peticiones), habilita controladores MVC y añade CORS abierto (`AllowAnyOrigin`, útil si en una ampliación se conecta un cliente web).
- **L16-L22:** *Middleware* de logging que mide con `Stopwatch` cada petición HTTP y la imprime en consola (`[HH:mm:ss] POST /api/pedidos -> 201 (4 ms)`), ideal para enseñar en directo el tráfico REST durante la presentación.
- **L24-L31:** Mapea los controladores, expone `GET /api/salud` y una ruta raíz `GET /` con el resumen de endpoints disponibles.
- **L38-L45 (`ToActionResult`):** traduce `ApiResult<T>` a respuestas HTTP estándar (`201 CreatedAtAction`, `204 NoContent`, `200 OK` o el código de error `400`/`404`/`409` con su JSON).

---

### 3.6 `Servidor/Controllers/AlimentosController.cs` (33 líneas) y `PedidosController.cs` (31 líneas)
- Ambos usan `[ApiController]` y `[Route("api/...")]` con **inyección de dependencias** mediante constructor primario `(CafeteriaStore store)`.
- **`AlimentosController`:**
  - `GET /api/alimentos` (L11-L13): admite filtros por query string (`categoria`, `soloDisponibles`, `busqueda`).
  - `GET /api/alimentos/{id}` (L15-L16): restricción de ruta `:int`.
  - `POST /api/alimentos` (L18-L23): devuelve `201 Created` con la URI del recurso recién creado (`CreatedAtAction`).
  - `PUT /api/alimentos/{id}` (L25-L26): reemplaza los datos del plato.
  - `PATCH /api/alimentos/{id}/disponibilidad` (L28-L29): cambia solo `Disponible` (y opcionalmente `Stock`) sin exigir reenviar nombre/descripción/precio.
  - `DELETE /api/alimentos/{id}` (L31-L32): devuelve `204 No Content`.
- **`PedidosController`:**
  - `GET /api/pedidos` (L11-L13): filtra opcionalmente por `estado` (incluyendo `"Activos"`) y `tipoCliente`.
  - `GET /api/pedidos/{id}` (L15-L16).
  - `POST /api/pedidos` (L18-L23): crea el ticket y devuelve `201 Created`.
  - `PATCH /api/pedidos/{id}/estado` (L25-L27): actualiza el estado del pedido.
  - `DELETE /api/pedidos/{id}` (L29-L30): elimina del historial.
- **¿Por qué Controladores en vez de Minimal APIs para todo?** Sigue la estructura clásica de ASP.NET Core Web API enseñada en el Tema 5 (enlace a Microsoft Learn de los apuntes) y separa limpiamente las rutas por recurso sin sobrecargar `Program.cs`.

---

### 3.7 `Servidor/Services/CafeteriaStore.cs` (245 líneas)
Es el corazón de la lógica de negocio y persistencia del sistema:

- **L6-L11 (`ApiResult<T>`):** patrón *Result* ligero para comunicar éxito/fallo y código HTTP desde negocio hacia los controladores sin abusar de excepciones para flujos esperados (como "sin stock").
- **L15-L28:** Define `_sync` (objeto candado para `lock`), las listas en memoria `_alimentos` y `_pedidos`, contadores autoincrementales y la ruta `Data/cafeteria_data.json`. En el constructor llama a `CargarOInicializar()`.
- **L30-L44 (`ObtenerSalud`, `ObtenerAlimentos`, `ObtenerAlimentoPorId`):**
  - Entran en `lock (_sync)` y devuelven objetos pasados por `.Clonar()`.
  - **¿Por qué `.Clonar()` dentro del `lock`?** Si devolviéramos la referencia directa al objeto de la lista `_alimentos`, otro hilo podría modificar su `Stock` mientras `System.Text.Json` lo está serializando fuera del `lock`, generando inconsistencias o excepciones de concurrencia.
- **L46-L96 (CRUD de alimentos):**
  - Valida campos obligatorios y no negativos (`ValidarAlimento`, L177-L179).
  - Comprueba unicidad de nombre ignorando mayúsculas/minúsculas (`409 ALIMENTO_DUPLICADO`, L52 y L67).
  - Redondea precios a 2 decimales con `MidpointRounding.AwayFromZero` (`Redondear`, L243 — igual que el estándar bancario/comercial visto en el ejercicio de clase).
- **L98-L118 (`ObtenerPedidos`, `ObtenerPedidoPorId`):**
  - Normaliza filtros y valida valores inválidos con `400 Bad Request`.
  - Ordena los pedidos descendentemente por `Id` (los más recientes arriba).
- **L120-L145 (`CrearPedido` — sección crítica transaccional):**
  - **L122-L124:** Valida fuera del `lock` los datos básicos de entrada (`NombreCliente`, `TipoCliente`, `Items`).
  - **L126:** Agrupa líneas repetidas del mismo `AlimentoId` sumando cantidades (`GroupBy`) para que no pueda burlarse el control de stock pidiendo 2 líneas del mismo plato.
  - **L127-L137 (Fase 1 - Validación atómica):** dentro de `lock (_sync)` verifica que **todos** los platos existan (`404`), estén disponibles (`409`) y tengan stock suficiente (`409`) **antes de descontar nada**. Si el segundo plato falla, el primero no queda descontado.
  - **L138-L144 (Fase 2 - Descuento y creación):** descuenta el stock, congela `PrecioUnitario` y `Subtotal` en cada `LineaPedido` (así un cambio futuro de precio en carta no altera tickets históricos), genera `PED-0001`, calcula el total, persiste en disco (`Guardar()`) y devuelve `201`.
- **L147-L175 (`ActualizarEstadoPedido`, `EliminarPedido`, `RestaurarStock`):**
  - **L155:** Impide modificar pedidos ya terminales (`Entregado` o `Cancelado`), devolviendo `409 ESTADO_FINAL` (evita restaurar stock dos veces cancelando un pedido ya cancelado).
  - **L157 & L169:** Si se cancela un pedido (o se elimina mientras sigue activo), `RestaurarStock` devuelve automáticamente las unidades al catálogo.
- **L181-L235 (`CargarOInicializar` y `SembrarCartaOficial`):**
  - Si existe `Data/cafeteria_data.json` válido, restaura platos, pedidos y contadores `NextAlimentoId`/`NextPedidoId`.
  - Si no existe (primer arranque o tras borrarlo para reiniciar la demo), siembra los **31 productos exactos** de las fotos de `/images` y guarda el archivo.
- **L237-L241 (`Guardar` — escritura atómica):**
  - Escribe primero en `cafeteria_data.json.tmp` y luego reemplaza con `File.Move(tmp, _archivoDatos, overwrite: true)`.
  - **¿Por qué así y no `File.WriteAllText(_archivoDatos, ...)` directo?** Si el proceso se interrumpe mientras escribe directamente sobre el JSON principal, el fichero queda truncado a medias y se pierde toda la carta y pedidos. Con archivo temporal + renombrado atómico del sistema de archivos, o queda la versión anterior intacta o la nueva completa.

---

### 3.8 `Cliente/ClienteFrm.cs` (266 líneas) y `Cliente/Program.cs` (11 líneas)
- **`Program.cs`:** Punto de entrada STA (`[STAThread]`) estándar de WinForms que arranca `new ClienteFrm()`.
- **`ClienteFrm.cs`:**
  - **L7-L12 (`LineaCarrito`):** clase interna que representa una línea en el carrito local con cálculo de `Subtotal`.
  - **L14-L20:** Instancia `CafeteriaApiClient`, un `Timer` cada **3.000 ms**, el catálogo cacheado, el carrito local, `_misPedidosIds` (para distinguir los pedidos creados desde esa ventana) y `_firmaCatalogo`.
  - **L36-L46:** Lee la URL inicial de `CAFETERIA_API_URL` (por defecto `http://localhost:5050`), configura tamaño mínimo/inicial y construye interfaz y eventos.
  - **L48-L100 (`ConstruirUi`):**
    - Pestaña 1 (`Carta y Pedido`): izquierda con combo de categoría + botón Actualizar + `_panelCarta` scrollable; derecha con formulario (`Alumno`/`Profesor`, `Nombre:*`, `Aula/Grupo` o `Despacho`, `Notas`), grid del carrito y botones `+1`, `-1`, `Quitar`, `Vaciar`, `Total` y `Enviar Pedido`.
    - Pestaña 2 (`Mis Pedidos`): filtro `"Solo pedidos de esta ventana"`, tabla de pedidos con celdas coloreadas por estado y botón `Cancelar Pedido` (habilitado únicamente si `Estado == Pendiente`).
  - **L102-L116 (`ConfigurarEventos`):** eventos asíncronos (`Load`, `Timer.Tick`, `Click`, `KeyDown`), limpieza en `FormClosed` (`_timer.Dispose()`, `_api.Dispose()`), cambio dinámico de etiqueta `Aula / Grupo:` ↔ `Despacho:` según sea `Alumno` o `Profesor` (L111).
  - **L132-L145 (`CargarCatalogoAsync`):**
    - Actualiza los objetos `Alimento` referenciados en `_carrito` para reflejar cambios de stock en tiempo real (L140).
    - Compara `_firmaCatalogo` (`Id:Nombre:Precio:Stock:Disponible`): **solo reconstruye los controles visuales de la carta si algo ha cambiado** (L138, L142). Sin esta comprobación, el `Timer` cada 3 s destruiría y recrearía los paneles continuamente haciendo parpadear la pantalla y perdiendo la posición del scroll.
  - **L147-L188 (`RenderizarCarta` y `CrearFilaPlato`):** agrupa los platos según `CafeteriaFormato.OrdenCategorias`, pinta encabezados en `Segoe Print`, notas de categoría en `Georgia` itálica, nombres y precios en `Arial` negrita, descripciones en `Georgia` y botón `Añadir +` (o `Agotado` deshabilitado).
  - **L190-L213:** lógica local de carrito (añadir, `+1`, `-1`, impedir superar `Stock` visible) + actualización inmediata de total.
  - **L215-L235 (`EnviarPedidoAsync`):** deshabilita `_btnEnviar` durante la petición (`finally` lo vuelve a habilitar) para evitar envíos duplicados por doble clic, llama a `POST /api/pedidos`, guarda el ID en `_misPedidosIds`, limpia carrito y notas, refresca catálogo/pedidos y muestra el número de ticket.
  - **L237-L263:** carga y renderizado de pedidos + cancelación vía `PATCH /api/pedidos/{id}/estado`.

---

### 3.9 `Pedidos/PedidosFrm.cs` (180 líneas) y `Pedidos/Program.cs` (11 líneas)
- **`PedidosFrm.cs`:**
  - **L9-L12:** `Timer` de auto-actualización cada **2.000 ms** (más rápido que en `Cliente` porque es el monitor de cocina), más `_ultimoMaxId` y `_inicioOk` para detectar cuándo entra un pedido nuevo.
  - **L42-L82 (`ConstruirUi`):** cabecera Atlantic, barra de filtros (`Estado`, `Tipo`, checkbox `Auto-actualizar (2s)`, botón `Actualizar`), tabla principal de pedidos a la izquierda y panel `Detalle del Pedido` a la derecha con los 5 botones de acción (`1. En Preparación`, `2. Listo para Recoger`, `3. Entregado`, `Cancelar Pedido`, `Eliminar del Historial`).
  - **L103-L120 (`CargarPedidosAsync`):**
    - **L107-L109:** Lanza simultáneamente `ObtenerSaludAsync()` y `ObtenerPedidosAsync(...)` antes de esperarlas (`await saludTask; await pedidosTask;`), aprovechando la asincronía en paralelo para reducir latencia total.
    - **L112-L114:** Si ya pasó la carga inicial (`_inicioOk`) y el mayor `Id` recibido supera `_ultimoMaxId`, reproduce `SystemSounds.Asterisk.Play()` para alertar a cocina sin necesidad de estar mirando la pantalla.
  - **L122-L141 (`RenderizarPedidos`):** usa la bandera `_actualizandoGrid` durante `Rows.Clear()` y el rellenado de filas para evitar disparos innecesarios de `SelectionChanged` en cada refresco, conservando la fila seleccionada (`selId`).
  - **L143-L162 (`MostrarDetalle`):** rellena el detalle del pedido seleccionado y habilita solo las transiciones válidas según el estado actual (por ejemplo, `En Preparación` solo si está `Pendiente`; `Cancelar` solo si `EstadoPedido.EsActivo`).
  - **L164-L177:** ejecuta `PATCH /api/pedidos/{id}/estado` y `DELETE /api/pedidos/{id}` pidiendo confirmación antes de cancelar o eliminar.

---

## 4. Resumen de Decisiones ("Por qué así y no de otra manera")

| Decisión tomada | Alternativa descartada | Por qué nuestra elección es mejor para defenderla |
| :--- | :--- | :--- |
| **4 proyectos con `Compartido.dll`** | 3 proyectos duplicando DTOs, `HttpClient` y tema visual | Aplica el principio SOA de compartir contratos/esquemas, elimina ~400 líneas duplicadas y evita desincronización entre cliente y servidor. |
| **REST + JSON (`ASP.NET Core`)** | SOAP/WCF, `.NET Remoting` o Sockets TCP | REST es estándar abierto, *stateless*, ligero en JSON, multiplataforma en .NET 10, sin proxies XML rígidos y fácilmente verificable con `curl` o navegador. |
| **Persistencia JSON atómica (`.tmp` + `Move`)** | SQL Server / SQLite externo o solo RAM | Cero dependencias externas ni instalación de BD en los ordenadores del aula; sobrevive a reinicios del servidor y protege contra corrupción al escribir. |
| **`lock (_sync)` en `CafeteriaStore`** | Colecciones sin sincronizar | Kestrel es multihilo; `lock` garantiza exclusión mutua ante pedidos concurrentes sin caer en complejidad de bases de datos distribuidas. |
| **Validación en servidor + cliente** | Validar stock solo en `ClienteFrm` | En sistemas distribuidos el estado cambia entre clientes: el servidor es la única fuente de verdad y garantiza que nunca quede stock negativo. |
| **Polling (`Timer` 2s/3s) sobre REST** | WebSockets / SignalR | Mantiene la arquitectura **100 % REST puro** y *stateless* (sin conexiones persistentes ni estado de suscriptores en servidor) con un código mínimo y comprensible. |
| **`async`/`await` con `HttpClient` único** | Llamadas síncronas o `new HttpClient()` por petición | Mantiene la UI fluida incluso si el servidor tarda o está caído, y evita el agotamiento de sockets TCP en Windows. |
| **Separar `PedidosFrm` solo para cocina** | Meter un editor CRUD completo de platos en la UI | Mantiene el proyecto simple (~1.129 líneas `.cs` / 1.356 totales), evita complejidad innecesaria y demuestra la gestión del catálogo directamente mediante los endpoints REST (`POST`/`PUT`/`PATCH`/`DELETE /api/alimentos`). |
| **Estética fiel a `/images` en WinForms** | Grid genérico sin identidad visual | Respeta tipografía (`Segoe Print`, `Arial Bold`, `Georgia`) y paleta (`#DCE8F2`–`#C8D8E6`, `#164682`, `#2E5E99`) de la carta real de `100CIA café · ATLÁNTICO`. |

---

## 5. Posibles Preguntas del Profesor en la Defensa (y cómo responderlas)

1. **¿Dónde se ve que el sistema es *stateless*?**
   - *Respuesta:* En `Servidor` no existe `Session`, cookies ni listas de clientes conectados. Cada petición `GET`, `POST`, `PATCH` o `DELETE` es autocontenida. Si cierro y vuelvo a abrir `Servidor` en medio de la demo, los pedidos y el stock se cargan desde `cafeteria_data.json` y tanto `Cliente` como `Pedidos` siguen trabajando automáticamente sin volver a "iniciar sesión".

2. **¿Qué ocurre si dos alumnos piden la última unidad de *Ensalada 100CIA* exactamente al mismo tiempo?**
   - *Respuesta:* Ambas peticiones llegan por HTTP en hilos distintos de ASP.NET Core, pero al entrar en `CafeteriaStore.CrearPedido` (`CafeteriaStore.cs:127`) quedan serializadas por `lock (_sync)`. La primera que entra encuentra `Stock == 1`, lo descuenta a `0` y guarda. Cuando entra la segunda, lee `Stock == 0` y devuelve `409 Conflict` (`SIN_STOCK`). Nunca se vende por debajo de 0.

3. **¿Por qué usan `PATCH` para estado/disponibilidad y `PUT` para actualizar un alimento?**
   - *Respuesta:* Por semántica REST: `PUT /api/alimentos/{id}` reemplaza todos los atributos editables del alimento (`AlimentoRequest`), mientras que `PATCH /api/alimentos/{id}/disponibilidad` y `PATCH /api/pedidos/{id}/estado` modifican parcialmente un único subconjunto de propiedades sin obligar al cliente a enviar todo el recurso.

4. **¿Por qué usan `async`/`await` en `ClienteFrm` y `PedidosFrm`?**
   - *Respuesta:* Porque WinForms ejecuta la interfaz gráfica en un único hilo STA (*UI Thread*). Las operaciones HTTP son operaciones de E/S de red bloqueantes. Usando `async`/`await` con `HttpClient`, liberamos el hilo de interfaz mientras el socket espera la respuesta, evitando que la ventana se congele.

5. **¿Cómo saben que no hay fugas de puertos o de memoria con un `Timer` cada 2 segundos?**
   - *Respuesta:* Porque `CafeteriaApiClient` reutiliza un único `HttpClient` por formulario (en vez de instanciar uno cada 2 segundos), dispone todas las respuestas `HttpResponseMessage` (`using var resp`) y libera tanto `_timer` como `_api` en el evento `FormClosed`. Además, en `ClienteFrm` usamos `_firmaCatalogo` para no recrear controles WinForms innecesariamente cuando el catálogo no ha cambiado.

6. **Si quisiéramos escalar este sistema a varios servidores detrás de un balanceador en Cloud, ¿qué habría que cambiar?**
   - *Respuesta:* La API REST ya es *stateless*, así que bastaría con sustituir la persistencia local en archivo JSON (`CafeteriaStore`) por una base de datos compartida (p. ej. SQL Server / PostgreSQL en PaaS) y desplegar `Servidor` (`net10.0`) en múltiples instancias en la nube (Azure App Service / AWS ECS).

---

## 6. Demostración de Interoperabilidad (`cliente_web.html`)

Para demostrar en clase la **independencia de tecnología y plataforma** propia de los sistemas distribuidos y REST (Temas 2, 3 y 5), se incluye el archivo independiente [cliente_web.html](cliente_web.html) en la raíz de `pyCafeteria` (sin librerías externas ni código C#).

### Cómo funciona y qué demuestra en la defensa
- **Tecnología distinta:** está escrito en **HTML5 + CSS3 + JavaScript puro (`fetch()` nativo)** ejecutándose en cualquier navegador web (Chrome, Edge, Firefox), mientras que el servidor está en **C# / ASP.NET Core (.NET 10)** y cocina en **Windows Forms**.
- **Sin `Compartido.dll`:** no usa ningún ensamblado `.NET` ni stubs SOAP/WSDL; consume directamente los mismos contratos JSON sobre HTTP gracias a que `Servidor/Program.cs` habilita CORS (`AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()`).
- **Misma estética y funcionalidad completa de pedidos:**
  - Carga la carta oficial con `GET /api/alimentos` y `GET /api/salud`.
  - Permite filtrar por categoría/búsqueda, añadir platos al carrito, elegir `Alumno`/`Profesor`, enviar pedidos vía `POST /api/pedidos`, seguir el estado en tiempo real y cancelar pedidos pendientes vía `PATCH /api/pedidos/{id}/estado`.
  - Incluye en el pie de página un **visor de la última petición REST** (`Última petición REST: POST /api/pedidos -> HTTP 201`) para enseñarlo en vivo durante la exposición.

### Guion de prueba rápida en clase
1. Arrancar `Servidor` (`http://localhost:5050`) y `Pedidos` (`PedidosFrm` en C# WinForms).
2. Abrir `cliente_web.html` haciendo doble clic en el navegador.
3. Hacer un pedido desde el navegador web → el pedido aparece al instante en `PedidosFrm` (C# WinForms) y el stock se descuenta también si se tiene abierto `ClienteFrm` (C# WinForms).
4. Cambiar el estado en `PedidosFrm` a **En preparación** / **Listo para recoger** → en la pestaña **Mis Pedidos (En vivo)** de `cliente_web.html` el estado cambia automáticamente sin recargar la página.

