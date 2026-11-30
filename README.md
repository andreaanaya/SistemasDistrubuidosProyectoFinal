# 100CIA café · ATLÁNTICO — Sistema Distribuido REST (.NET 10 / C#)

Sistema distribuido cliente-servidor **100 % REST / JSON** para la gestión de pedidos de la cafetería universitaria **100CIA café · UNEATLÁNTICO**, adaptado a las buenas prácticas vistas en la asignatura *Sistemas Distribuidos y Programación en Paralelo*.

## 1. Arquitectura y Buenas Prácticas Aplicadas

El proyecto sigue una **arquitectura Cliente-Servidor orientada a servicios (SOA / REST)** en capas, organizada en 4 proyectos dentro de `SistemasDistrubuidosProyectoFinal.sln`:

| Proyecto | Tipo | Responsabilidad |
| :--- | :--- | :--- |
| `Compartido` | Class Library (`.dll`) | Contratos/DTOs comunes (`Alimento`, `Pedido`, `SaludResponse`), cliente HTTP REST (`CafeteriaApiClient` con `HttpClient` + `async`/`await`) y tema visual `TemaAtlantico`. |
| `Servidor` | ASP.NET Core Web API (`net10.0`) | API REST *stateless* en `http://localhost:5050`. Controladores (`AlimentosController`, `PedidosController`), reglas de negocio, control de stock con exclusión mutua (`lock`) y persistencia en `Data/cafeteria_data.json`. |
| `Cliente` | Windows Forms (`net10.0-windows`) | Aplicación `ClienteFrm` para **Alumnos** y **Profesores**: muestra la carta oficial, permite armar el carrito, enviar pedidos (`POST /api/pedidos`), seguir su estado en tiempo real y cancelar pedidos pendientes. |
| `Pedidos` | Windows Forms (`net10.0-windows`) | Panel de cocina `PedidosFrm`: recibe pedidos automáticamente cada 2 s vía REST (`GET /api/pedidos`), notifica nuevos pedidos y cambia su estado (`EnPreparacion` → `Listo` → `Entregado` o `Cancelado` con reposición automática de stock). |

### Principios de clase aplicados
- **Contratos compartidos (Tema 3 - SOA):** Los DTOs y reglas de formato viven en una única biblioteca `Compartido.dll` reutilizada por servidor y clientes, evitando duplicación.
- **Separación en capas (Tema 3):** Presentación (`ClienteFrm`, `PedidosFrm`) → Proxy HTTP (`CafeteriaApiClient`) → Controladores REST → Negocio/Datos (`CafeteriaStore`).
- **Servicio REST Stateless (Tema 5):** Toda la comunicación se realiza mediante HTTP y JSON usando verbos estándar (`GET`, `POST`, `PUT`, `PATCH`, `DELETE`) y recursos claros sin sesión de servidor.
- **Concurrencia segura (Tema 4):** `CafeteriaStore` protege la lectura/escritura de platos, pedidos y disco con `lock (_sync)` ante peticiones concurrentes.
- **Programación asíncrona (Tema 8):** Las llamadas de red en WinForms usan `HttpClient` con `async`/`await` y `Task` para no bloquear el hilo de interfaz gráfica.
- **Convenciones .NET / WinForms:** Formularios sufijados con `*Frm` (`ClienteFrm`, `PedidosFrm`) y configuración externa en `Servidor/appsettings.json` y variable `CAFETERIA_API_URL`.

## 2. Funcionamiento y diagrama de recorrido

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

## 3. Carta Oficial y Diseño Visual

La carta inicial (31 productos en 7 categorías: *Ensaladas*, *Hamburguesas*, *Bocadillos*, *Sándwiches*, *Platos combinados*, *Raciones de patatas* y *Combos del Atlántico*) se siembra automáticamente en el primer arranque desde `CafeteriaStore`.
La interfaz reproduce la carta física de **100CIA café · ATLÁNTICO**: fondo azul hielo degradado (`#DCE8F2` → `#C8D8E6`), tonos azul Atlántico (`#164682`, `#2E5E99`), encabezados manuscritos (`Segoe Print`), nombres en negrita (`Arial Bold`) y descripciones/notas en serif (`Georgia`).

## 4. Endpoints REST del Servidor

| Recurso | Método | Ruta | Uso |
| :--- | :--- | :--- | :--- |
| Raíz / Salud | `GET` | `/` y `/api/salud` | Resumen de endpoints, disponibilidad y contadores de pedidos |
| Alimentos | `GET` | `/api/alimentos` | Lista la carta (filtros opcionales: `categoria`, `soloDisponibles`, `busqueda`) |
| Alimentos | `GET` | `/api/alimentos/{id}` | Consulta un alimento por ID |
| Alimentos | `POST` | `/api/alimentos` | Da de alta un nuevo alimento en la carta |
| Alimentos | `PUT` | `/api/alimentos/{id}` | Actualiza nombre, categoría, descripción, precio, stock o disponibilidad |
| Alimentos | `PATCH` | `/api/alimentos/{id}/disponibilidad` | Activa/desactiva un plato y actualiza stock opcionalmente |
| Alimentos | `DELETE` | `/api/alimentos/{id}` | Elimina un alimento de la carta |
| Pedidos | `GET` | `/api/pedidos` | Lista pedidos (filtros opcionales: `estado`, `tipoCliente`) |
| Pedidos | `GET` | `/api/pedidos/{id}` | Obtiene el detalle de un pedido |
| Pedidos | `POST` | `/api/pedidos` | Crea un pedido (`Alumno` o `Profesor`), valida y descuenta stock |
| Pedidos | `PATCH` | `/api/pedidos/{id}/estado` | Cambia estado (`Pendiente`, `EnPreparacion`, `Listo`, `Entregado`, `Cancelado`) |
| Pedidos | `DELETE` | `/api/pedidos/{id}` | Elimina un pedido (restaura stock si seguía activo) |

## 5. Cómo Ejecutar y Presentar en Clase

### Requisitos
- **.NET 10 SDK** (o superior) en Windows (para `Servidor` multiplataforma y clientes `WinForms`).

### Arranque rápido (3 terminales desde `SistemasDistrubuidosProyectoFinal`)
```powershell
# 1. Iniciar primero el Servidor REST (http://localhost:5050)
dotnet run --project Servidor/Servidor.csproj

# 2. Iniciar el Panel de Cocina
dotnet run --project Pedidos/Pedidos.csproj

# 3. Iniciar uno o varios Clientes (Alumnos / Profesores)
dotnet run --project Cliente/Cliente.csproj
```
*(También puede abrirse `SistemasDistrubuidosProyectoFinal.sln` en Visual Studio y configurar inicio múltiple con `Servidor`, `Pedidos` y `Cliente`.)*

### Guion recomendado para la demo en clase
1. **Arrancar `Servidor`**: mostrar en consola los logs HTTP con tiempos de respuesta y abrir `http://localhost:5050/api/salud` en el navegador.
2. **Abrir `Cliente` y `Pedidos` en paralelo**: en `Cliente`, seleccionar **Alumno** o **Profesor**, añadir platos de la carta oficial y pulsar **Enviar Pedido**.
3. **Ver recepción en tiempo real**: `Pedidos` detecta automáticamente el nuevo ticket (con aviso sonoro) y muestra su detalle.
4. **Ciclo de estados REST**: en `Pedidos`, avanzar el pedido a **1. En Preparación** y **2. Listo para Recoger**; en la pestaña **Mis Pedidos** de `Cliente` el estado se actualiza automáticamente.
5. **Prueba de concurrencia / stock y cancelación**: cancelar un pedido pendiente desde `Cliente` o `Pedidos` y comprobar que el stock vuelve a restaurarse en la carta.
6. **Gestión de la carta vía REST** (Postman / `curl` / PowerShell):
```powershell
# Crear un nuevo plato por REST (POST /api/alimentos)
curl -X POST http://localhost:5050/api/alimentos -H "Content-Type: application/json" -d "{\"nombre\":\"CAFE CON LECHE\",\"categoria\":\"Bebidas\",\"precio\":1.60,\"stock\":20}"

# Marcar un plato como no disponible (PATCH /api/alimentos/1/disponibilidad)
curl -X PATCH http://localhost:5050/api/alimentos/1/disponibilidad -H "Content-Type: application/json" -d "{\"disponible\":false}"
```
*(Para reiniciar los datos de demostración a la carta inicial, basta con borrar `Servidor/Data/cafeteria_data.json` antes de arrancar el servidor.)*
