# CafeteriaWeb · Sistema web de pedidos de la Cafetería ITM Campus 2

Aplicación Blazor Server (.NET 8) con Entity Framework Core y PostgreSQL.

## Cómo ejecutarlo

1. Instala el **.NET 8 SDK** y ten **PostgreSQL** encendido.
2. En `appsettings.json` pon tu usuario y contraseña de PostgreSQL (`ConnectionStrings:Cafeteria`).
   La base `cafeteria_itm` se crea sola.
3. Crea la migración inicial (solo la primera vez):
   ```bash
   dotnet tool install --global dotnet-ef
   dotnet ef migrations add Inicial
   ```
4. Ejecuta `dotnet run` y abre la dirección que aparece en la terminal.

En modo desarrollo se cargan datos de prueba:

| Usuario | Número de control | Contraseña |
| --- | --- | --- |
| Alumno | `24120001` | `Cafe#2026` |
| Personal de cafetería | `CAF001` | `Cafe#2026` |

## Requisitos funcionales y dónde están

| Requisito | Pantalla | Código principal |
| --- | --- | --- |
| RF-01 Inicio de sesión | `/login` | `Pages/Cuenta/Login.razor`, `Program.cs` (`/cuenta/entrar`) |
| RF-02 Registro de usuario | `/registro` | `Pages/Cuenta/Registro.razor`, `UsuarioService` |
| RF-03 Consultar perfil | `/perfil` | `Pages/Perfil.razor` |
| RF-04 Consultar menú | `/menu` | `Pages/Cliente/Menu.razor` |
| RF-05, RF-06, RF-08 Carrito | `/carrito` | `CarritoService`, `Pages/Cliente/Carrito.razor` |
| RF-07 Realizar pedido (folio y comanda) | `/pedido/{id}`, `/admin/comanda/{id}` | `PedidoService.CrearAsync` |
| RF-09 Cancelar pedido | `/pedido/{id}` | `PedidoService.CancelarAsync` |
| RF-10 Historial | `/mis-pedidos` | `PedidoService.ObtenerDeUsuarioAsync` |
| RF-11 Notificaciones | aviso en pantalla y `/mis-pedidos` | `EventosPedidos`, `NotificacionService` |
| RF-12, RF-13, RF-14 Gestión del menú | `/admin/productos` | `ProductoService` |
| RF-15 Reporte de ventas (y PDF) | `/admin/reportes` | `ReporteService`, `ReportePdf` |
| RF-16 Pedidos pendientes | `/admin/pedidos` | `PedidoService.ObtenerActivosAsync`, `EntregarPorFolioAsync` |

## Decisiones técnicas

- **Sesión:** cookie de autenticación que expira tras 20 minutos sin actividad. Como Blazor Server no puede
  escribir cookies desde el circuito, el inicio de sesión genera un token de un solo uso (`TokensInicioSesion`)
  y `/cuenta/entrar` crea la cookie.
- **Contraseñas:** se guardan con hash PBKDF2 (`PasswordHasher`), nunca en texto plano.
- **Roles:** el panel de la cafetería solo se muestra a `PersonalCafeteria` y `AdministradorSistema`.
- **Existencias:** al confirmar un pedido se descuentan con una actualización atómica
  (`ExecuteUpdate ... where CantidadDisponible >= cantidad`), así dos personas no pueden apartar la última pieza.
  Si se cancela, se devuelven.
- **Entrega:** solo se entrega validando el folio en el mostrador (restricción del ERS).
- **Tiempo real:** `EventosPedidos` avisa a las pantallas abiertas cuando cambia un pedido
  (tablero de la cafetería, seguimiento del alumno y notificaciones).
- **Eliminación de productos:** lógica, para no perder el historial ni los reportes.
- **Registro de actividad:** inicios y cierres de sesión, intentos fallidos y cambios de pedido se escriben con `ILogger`.
