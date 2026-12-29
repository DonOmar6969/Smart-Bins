using SmartBins.Core.Modelos.Comunicacion;

namespace SmartBins.Core.Servicios.Comunicacion;

/// <summary>
/// Abstrae la detección física. Preparado sólo recibe coordenadas de estación,
/// dispositivo y slot, sin importar si llegaron de GPIO, conector o simulación.
/// </summary>
public interface IDetectorUbicacionBin
{
    event Action<UbicacionFisicaSmartBin>? UbicacionDetectada;

    event Action<UbicacionFisicaSmartBin>? UbicacionDesconectada;

    event Action<string>? ErrorDetectandoUbicacion;
}
