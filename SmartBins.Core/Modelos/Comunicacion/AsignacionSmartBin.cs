namespace SmartBins.Core.Modelos.Comunicacion;

public sealed class AsignacionSmartBin
{
    /// <summary>
    /// Ensamble al que pertenece la preparación. Conserva el contexto sin
    /// convertir el bin en una ubicación permanente.
    /// </summary>
    public string Ensamble { get; set; } = string.Empty;

    public string IdDispositivo { get; set; } = string.Empty;

    public int NumeroEstacion { get; set; }

    /// <summary>
    /// Identidad permanente del contenedor leída desde su código de barras.
    /// </summary>
    public string BinId { get; set; } = string.Empty;

    public string NumeroParte { get; set; } = string.Empty;

    /// <summary>
    /// Slot físico temporal en el controlador de la estación.
    /// </summary>
    public int Slot { get; set; }

    public EstadoPreparacionSmartBin Estado { get; set; } = EstadoPreparacionSmartBin.Detectado;

    public DateTimeOffset FechaActualizacion { get; set; } = DateTimeOffset.UtcNow;
}
