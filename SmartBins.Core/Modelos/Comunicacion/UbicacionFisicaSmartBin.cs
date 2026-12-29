namespace SmartBins.Core.Modelos.Comunicacion;

/// <summary>
/// Coordenadas físicas que el hardware comunica al software. No representan la
/// identidad del bin: un mismo bin puede ocupar otra ubicación más adelante.
/// </summary>
public sealed class UbicacionFisicaSmartBin
{
    public int NumeroEstacion { get; init; }

    public string IdDispositivo { get; init; } = string.Empty;

    public int Slot { get; init; }
}
