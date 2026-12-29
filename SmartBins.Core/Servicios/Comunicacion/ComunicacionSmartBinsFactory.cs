using SmartBins.Core.Modelos.Comunicacion;

namespace SmartBins.Core.Servicios.Comunicacion;

/// <summary>
/// Crea el transporte de Smart Bins a partir de su configuración, sin exponer
/// detalles seriales a las aplicaciones cliente.
/// </summary>
public sealed class ComunicacionSmartBinsFactory
{
    public IComunicacionSmartBinsService Crear(
        ConfiguracionTransporteSmartBins configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);

        return configuracion.Modo switch
        {
            ModoTransporteSmartBins.Simulada => new ComunicacionSimuladaService(),
            ModoTransporteSmartBins.Serial => new ComunicacionSerialService(
                configuracion.PuertoSerial,
                configuracion.BaudRate),
            _ => throw new ArgumentOutOfRangeException(
                nameof(configuracion),
                configuracion.Modo,
                "El modo de transporte no es compatible.")
        };
    }
}
