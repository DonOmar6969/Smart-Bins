using SmartBins.Core.Modelos.Comunicacion;

namespace SmartBins.Core.Servicios.Comunicacion;

/// <summary>
/// Separa el mapeo de dominio de la tecnología usada para conservarlo. Producción
/// puede leer la misma fuente de verdad que actualiza Preparado.
/// </summary>
public interface IAlmacenAsignacionesSmartBins
{
    IReadOnlyList<AsignacionSmartBin> Cargar();

    void Guardar(IReadOnlyList<AsignacionSmartBin> asignaciones);
}
