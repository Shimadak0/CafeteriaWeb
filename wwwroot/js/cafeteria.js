// Utilidades de JavaScript que usa Blazor.
window.cafeteria = {
    // Descarga un archivo generado en el servidor (por ejemplo, el reporte en PDF).
    descargarArchivo: function (nombre, base64, tipo) {
        const bytes = Uint8Array.from(atob(base64), c => c.charCodeAt(0));
        const url = URL.createObjectURL(new Blob([bytes], { type: tipo }));
        const enlace = document.createElement("a");
        enlace.href = url;
        enlace.download = nombre;
        document.body.appendChild(enlace);
        enlace.click();
        enlace.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    },

    // ---- RNF de seguridad: la sesión expira tras N minutos sin actividad ----
    _inactividad: null,
    vigilarInactividad: function (minutos) {
        if (this._inactividad) return; // ya se está vigilando en esta pestaña
        const limite = minutos * 60 * 1000;
        const renovarCada = 4 * 60 * 1000;
        let ultimaActividad = Date.now();
        let ultimaRenovacion = Date.now();

        const marcar = () => { ultimaActividad = Date.now(); };
        ["mousemove", "mousedown", "keydown", "touchstart", "scroll", "click"]
            .forEach(e => window.addEventListener(e, marcar, { passive: true }));

        this._inactividad = setInterval(() => {
            const ahora = Date.now();
            if (ahora - ultimaActividad >= limite) {
                clearInterval(this._inactividad);
                window.location.href = "/cuenta/salir?motivo=inactividad";
                return;
            }
            // Si hubo actividad reciente, renueva la cookie de sesión (expiración deslizante).
            if (ultimaActividad > ultimaRenovacion && ahora - ultimaRenovacion >= renovarCada) {
                ultimaRenovacion = ahora;
                fetch("/cuenta/renovar", { credentials: "same-origin", cache: "no-store" }).catch(() => { });
            }
        }, 15 * 1000);
    },

    // ---- RNF de fiabilidad: el carrito se guarda en el navegador ----
    guardar: function (clave, valor) {
        try {
            if (valor === null || valor === undefined || valor === "") localStorage.removeItem(clave);
            else localStorage.setItem(clave, valor);
        } catch { /* almacenamiento no disponible (modo privado) */ }
    },
    leer: function (clave) {
        try { return localStorage.getItem(clave); } catch { return null; }
    },

    // ---- RF-11: notificaciones en el dispositivo ----
    permisoNotificaciones: function () {
        return ("Notification" in window) ? Notification.permission : "no-soportado";
    },
    pedirPermisoNotificaciones: async function () {
        if (!("Notification" in window)) return "no-soportado";
        return await Notification.requestPermission();
    },
    notificar: function (titulo, mensaje) {
        try {
            if ("vibrate" in navigator) navigator.vibrate([200, 100, 200]);
            if (!("Notification" in window) || Notification.permission !== "granted") return;
            const aviso = new Notification(titulo, { body: mensaje, tag: "cafeitm-" + titulo, lang: "es-MX" });
            aviso.onclick = () => { window.focus(); window.location.href = "/mis-pedidos"; };
        } catch { /* algunos navegadores móviles solo permiten avisos desde un service worker */ }
    }
};

// Botones del aviso de reconexión (sin JavaScript en línea, para respetar la CSP).
document.addEventListener("click", function (e) {
    if (e.target.closest("#cafe-reintentar") && window.Blazor) window.Blazor.reconnect();
    if (e.target.closest("#cafe-recargar")) window.location.reload();
});
