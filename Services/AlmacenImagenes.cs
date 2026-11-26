using Microsoft.AspNetCore.Components.Forms;

namespace CafeteriaWeb.Services;

/// <summary>
/// Guarda imágenes subidas (fotos de productos y de perfil) en wwwroot/img.
/// </summary>
public class AlmacenImagenes(IWebHostEnvironment entorno)
{
    public const long TamanoMaximo = 2 * 1024 * 1024; // 2 MB
    private static readonly string[] Extensiones = [".jpg", ".jpeg", ".png", ".webp"];

    /// <param name="carpeta">"productos" o "usuarios".</param>
    /// <returns>Ruta pública de la imagen, por ejemplo /img/productos/abc.png</returns>
    public async Task<string> GuardarAsync(IBrowserFile archivo, string carpeta)
    {
        var extension = Path.GetExtension(archivo.Name).ToLowerInvariant();
        if (!Extensiones.Contains(extension))
            throw new InvalidOperationException("Solo se permiten imágenes JPG, PNG o WEBP.");
        if (archivo.Size > TamanoMaximo)
            throw new InvalidOperationException("La imagen no puede pesar más de 2 MB.");

        var directorio = Path.Combine(entorno.WebRootPath, "img", carpeta);
        Directory.CreateDirectory(directorio);

        var nombre = $"{Guid.NewGuid():N}{extension}";
        var rutaFisica = Path.Combine(directorio, nombre);

        await using var origen = archivo.OpenReadStream(TamanoMaximo);
        await using var destino = File.Create(rutaFisica);
        await origen.CopyToAsync(destino);

        return $"/img/{carpeta}/{nombre}";
    }
}
