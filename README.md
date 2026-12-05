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
| RF-11 Notificaciones | aviso en pantalla, notificación del sistema en el celular y `/mis-pedidos` | `EventosPedidos`, `NotificacionService`, `cafeteria.js` |
| RF-12, RF-13, RF-14 Gestión del menú | `/admin/productos` | `ProductoService` |
| RF-15 Reporte de ventas (y PDF) | `/admin/reportes` | `ReporteService`, `ReportePdf` |
| RF-16 Pedidos pendientes | `/admin/pedidos` | `PedidoService.ObtenerActivosAsync`, `EntregarPorFolioAsync` |

## Requisitos no funcionales y cómo se cumplen

| RNF (ERS 3.3) | Cómo se cumple | Dónde |
| --- | --- | --- |
| Rendimiento: carga ≤ 3 s, 100 usuarios, transacciones < 1.5 s | Consultas sin seguimiento (`AsNoTracking`), índices en folio, estado y fechas; reserva de existencias en una sola sentencia. Se mide con la prueba de carga. | `pruebas/carga-k6.js` |
| Seguridad: cifrado de credenciales | Hash PBKDF2 con sal (`PasswordHasher`). | `UsuarioService` |
| Seguridad: control de acceso por roles | `[Authorize(Roles = ...)]` en cada página del panel y `AuthorizeRouteView`; la bitácora solo para el administrador del sistema. | `Components/Pages/Admin`, `Routes.razor` |
| Seguridad: sesión de 20 min sin actividad | Cookie con expiración deslizante de 20 min; el navegador cierra la sesión tras 20 min sin mover el mouse ni teclear y renueva la cookie mientras hay actividad. | `Program.cs`, `wwwroot/js/cafeteria.js` |
| Seguridad: integridad / inyección SQL | Entity Framework con consultas parametrizadas; validación de formularios con DataAnnotations; existencias con actualización atómica. | `Services`, `Validation` |
| Seguridad: fuerza bruta | 5 intentos fallidos en 15 min bloquean ese número de control 5 min. | `ProteccionAcceso` |
| Seguridad: registros de actividad | Tabla `Bitacora` con inicios de sesión, fallos, bloqueos, pedidos y cambios al menú; pantalla `/admin/bitacora`. | `BitacoraService` |
| Seguridad: HTTPS y cabeceras | HTTPS en Railway, HSTS, `X-Frame-Options`, `X-Content-Type-Options`, `Referrer-Policy`. | `Program.cs` |
| Fiabilidad: cortes de red < 2 min | El servidor conserva la sesión de Blazor 3 min, el carrito también se guarda en el navegador y se recupera al recargar; aviso de reconexión en español. | `CarritoService`, `MainLayout`, `App.razor` |
| Fiabilidad: tasa de errores | Errores de negocio con mensajes claros, transacciones en pedidos; la prueba de carga exige < 0.2 % de fallos. | `PedidoService`, `pruebas/carga-k6.js` |
| Disponibilidad 99 % | Despliegue en Railway con Docker; ruta `/salud` para que el hosting verifique app y base de datos. | `Dockerfile`, `Program.cs` |
| Mantenibilidad: código modular | Capas separadas: `Models`, `Data`, `Services`, `Components`. | Todo el proyecto |
| Mantenibilidad: reportes automáticos | Cada semana y cada mes se genera solo un PDF con ventas y estadísticas de acceso. | `ReportesAutomaticos.cs`, `/admin/reportes` |
| Portabilidad | Web responsiva (Bootstrap), .NET 8 y PostgreSQL multiplataforma, imagen Docker. | `Dockerfile` |
| Privacidad y español | Aviso de privacidad obligatorio al registrarse; toda la interfaz en español. | `/privacidad` |

> Nota para el ERS: en 3.1.3 dice **SQL Server**, pero el sistema usa **PostgreSQL** (Supabase). Conviene actualizar esa sección.

Usuario de prueba adicional: `ADMIN01` / `Cafe#2026` (administrador del sistema, ve la bitácora).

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
