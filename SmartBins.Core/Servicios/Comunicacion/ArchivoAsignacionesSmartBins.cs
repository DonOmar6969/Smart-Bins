using System.Text.Json;
using System.IO;
using SmartBins.Core.Modelos.Comunicacion;

namespace SmartBins.Core.Servicios.Comunicacion;

/// <summary>
/// Persistencia local sencilla para que un reinicio de Preparado no borre el
/// mapeo que después consulta Producción. Puede sustituirse por una tabla sin
/// cambiar MapeoSmartBinsService.
/// </summary>
public sealed class ArchivoAsignacionesSmartBins : IAlmacenAsignacionesSmartBins
{
    private static readonly JsonSerializerOptions OpcionesJson = new()
    {
        WriteIndented = true
    };

    private readonly string rutaArchivo;

    public ArchivoAsignacionesSmartBins(string rutaArchivo)
    {
        if (string.IsNullOrWhiteSpace(rutaArchivo))
            throw new ArgumentException("La ruta del archivo es obligatoria.", nameof(rutaArchivo));

        this.rutaArchivo = rutaArchivo;
    }

    public IReadOnlyList<AsignacionSmartBin> Cargar()
    {
        if (!File.Exists(rutaArchivo))
            return Array.Empty<AsignacionSmartBin>();

        string json = File.ReadAllText(rutaArchivo);
        if (string.IsNullOrWhiteSpace(json))
            return Array.Empty<AsignacionSmartBin>();

        return JsonSerializer.Deserialize<List<AsignacionSmartBin>>(json, OpcionesJson)
            ?? new List<AsignacionSmartBin>();
    }

    public void Guardar(IReadOnlyList<AsignacionSmartBin> asignaciones)
    {
        ArgumentNullException.ThrowIfNull(asignaciones);

        string? directorio = Path.GetDirectoryName(rutaArchivo);
        if (!string.IsNullOrWhiteSpace(directorio))
            Directory.CreateDirectory(directorio);

        string json = JsonSerializer.Serialize(asignaciones, OpcionesJson);
        File.WriteAllText(rutaArchivo, json);
    }
}
