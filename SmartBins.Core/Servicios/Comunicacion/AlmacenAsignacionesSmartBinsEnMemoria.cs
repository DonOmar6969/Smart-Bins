using SmartBins.Core.Modelos.Comunicacion;

namespace SmartBins.Core.Servicios.Comunicacion;

/// <summary>
/// Almacén reutilizable para pruebas y ejecución sin infraestructura externa.
/// </summary>
public sealed class AlmacenAsignacionesSmartBinsEnMemoria : IAlmacenAsignacionesSmartBins
{
    private List<AsignacionSmartBin> asignaciones = new();

    public IReadOnlyList<AsignacionSmartBin> Cargar() =>
        asignaciones.Select(MapeoSmartBinsService.Copiar).ToArray();

    public void Guardar(IReadOnlyList<AsignacionSmartBin> asignaciones)
    {
        ArgumentNullException.ThrowIfNull(asignaciones);
        this.asignaciones = asignaciones.Select(MapeoSmartBinsService.Copiar).ToList();
    }
}
