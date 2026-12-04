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
    }
};
