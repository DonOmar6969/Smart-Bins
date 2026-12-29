namespace SmartBins.Core.Modelos.Comunicacion;

/// <summary>
/// Estado de la asignación durante la preparación. Un bin detectado todavía
/// requiere confirmación antes de quedar disponible para Producción.
/// </summary>
public enum EstadoPreparacionSmartBin
{
    Detectado,
    Preparado
}
