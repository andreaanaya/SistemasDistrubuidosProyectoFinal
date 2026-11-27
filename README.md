# Servicio de Gestión de Alimentos y Pedidos para Cafetería (.NET 8 / C# / REST)

Sistema distribuido compuesto por tres proyectos independientes en **.NET 8** y **C#** que se comunican exclusivamente mediante **HTTP/REST** y **JSON**:

1. **`Servidor`** (`ASP.NET Core Web API` - `net8.0`)
   - Centraliza el catálogo de alimentos, el control de stock y la gestión de pedidos de alumnos y profesores.
   - Escucha por defecto en `http://localhost:5050` (configurable con `--urls` o `ASPNETCORE_URLS`).
   - Persiste el estado en `Data/cafeteria_data.json` e inicializa automáticamente una carta de ejemplo en el primer arranque.
2. **`Cliente`** (`Windows Forms` - `net8.0-windows`)
   - Aplicación de pedidos para **Alumnos** y **Profesores**.
   - Permite consultar la carta de alimentos, filtrar por categoría/disponibilidad, añadir productos al carrito, indicar tipo de solicitante (`Alumno` o `Profesor`), aula/despacho y notas, enviar el pedido vía `POST /api/pedidos` y consultar/cancelar el estado de los pedidos en tiempo real.
3. **`Pedidos`** (`Windows Forms` - `net8.0-windows`)
   - Panel de cocina / recepción de pedidos y gestión de la carta.
   - Muestra automáticamente los pedidos realizados desde `Cliente` (actualización automática cada 2 segundos vía REST), permite avanzar su estado (`Pendiente` → `EnPreparacion` → `Listo` → `Entregado` o `Cancelado` con restauración automática de stock) y crear, editar, activar/desactivar o eliminar alimentos.

## Endpoints REST del Servidor

| Recurso | Método | Ruta | Descripción |
| :--- | :--- | :--- | :--- |
| Estado | `GET` | `/api/salud` | Estado del servicio y contadores en tiempo real |
| Alimentos | `GET` | `/api/alimentos` | Lista alimentos (filtros opcionales: `categoria`, `soloDisponibles`, `busqueda`) |
| Alimentos | `GET` | `/api/alimentos/{id}` | Obtiene un alimento por su identificador |
| Alimentos | `POST` | `/api/alimentos` | Crea un nuevo alimento en la carta |
| Alimentos | `PUT` | `/api/alimentos/{id}` | Actualiza los datos, precio o stock de un alimento |
| Alimentos | `PATCH` | `/api/alimentos/{id}/disponibilidad` | Activa/desactiva disponibilidad (y stock opcional) |
| Alimentos | `DELETE` | `/api/alimentos/{id}` | Elimina un alimento de la carta |
| Pedidos | `GET` | `/api/pedidos` | Lista pedidos (filtros opcionales: `estado`, `tipoCliente`, `nombreCliente`) |
| Pedidos | `GET` | `/api/pedidos/{id}` | Obtiene el detalle de un pedido |
| Pedidos | `POST` | `/api/pedidos` | Registra un pedido (`Alumno` o `Profesor`) y descuenta stock |
| Pedidos | `PATCH` | `/api/pedidos/{id}/estado` | Cambia estado (`Pendiente`, `EnPreparacion`, `Listo`, `Entregado`, `Cancelado`) |
| Pedidos | `DELETE` | `/api/pedidos/{id}` | Elimina un pedido del historial (restaura stock si estaba activo) |

## Ejecución

### Desde Visual Studio
1. Abre la solución `SistemasDistrubuidosProyectoFinal.sln`.
2. Configura múltiples proyectos de inicio (`Servidor`, `Pedidos`, `Cliente`) con `Servidor` primero, o inicia primero `Servidor` y luego `Pedidos` y `Cliente`.

### Desde terminal
En tres consolas separadas desde la raíz del repositorio:

```powershell
# Terminal 1: Servidor REST
dotnet run --project Servidor/Servidor.csproj

# Terminal 2: Panel de pedidos (cafetería)
dotnet run --project Pedidos/Pedidos.csproj

# Terminal 3: Cliente (alumnos y profesores)
dotnet run --project Cliente/Cliente.csproj
```
