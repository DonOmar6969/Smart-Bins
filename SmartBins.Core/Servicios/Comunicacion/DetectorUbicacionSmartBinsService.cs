using SmartBins.Core.Modelos.Comunicacion;

namespace SmartBins.Core.Servicios.Comunicacion;

/// <summary>
/// Traduce eventos de comunicación a detecciones físicas configuradas. Es el
/// adaptador que permite sustituir la simulación por el ESP32 sin tocar WPF.
/// </summary>
public sealed class DetectorUbicacionSmartBinsService : IDetectorUbicacionBin, IDisposable
{
    public const string EventoBinConectado = "BIN_CONECTADO";
    public const string EventoBinDesconectado = "BIN_DESCONECTADO";

    private readonly IComunicacionSmartBinsService comunicacion;
    private readonly ProtocoloSmartBinsService protocolo;
    private readonly MapeoSmartBinsService mapeo;
    private bool desechado;

    public DetectorUbicacionSmartBinsService(
        IComunicacionSmartBinsService comunicacion,
        ProtocoloSmartBinsService protocolo,
        MapeoSmartBinsService mapeo)
    {
        this.comunicacion = comunicacion ?? throw new ArgumentNullException(nameof(comunicacion));
        this.protocolo = protocolo ?? throw new ArgumentNullException(nameof(protocolo));
        this.mapeo = mapeo ?? throw new ArgumentNullException(nameof(mapeo));
        this.comunicacion.MensajeRecibido += Comunicacion_MensajeRecibido;
    }

    public event Action<UbicacionFisicaSmartBin>? UbicacionDetectada;

    public event Action<UbicacionFisicaSmartBin>? UbicacionDesconectada;

    public event Action<string>? ErrorDetectandoUbicacion;

    public void Dispose()
    {
        if (desechado)
            return;

        desechado = true;
        comunicacion.MensajeRecibido -= Comunicacion_MensajeRecibido;
        UbicacionDetectada = null;
        UbicacionDesconectada = null;
        ErrorDetectandoUbicacion = null;
    }

    private void Comunicacion_MensajeRecibido(string mensajeJson)
    {
        if (desechado || !protocolo.IntentarDeserializarEvento(mensajeJson, out EventoSmartBin? evento) || evento is null)
            return;

        if (!string.Equals(evento.Evento, EventoBinConectado, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(evento.Evento, EventoBinDesconectado, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ConfiguracionEstacionSmartBins? configuracion = mapeo.ObtenerConfiguracion(evento.Id, evento.Slot);
        if (configuracion is null)
        {
            NotificarError($"La ubicación {evento.Id} / slot {evento.Slot} no está configurada para Preparado.");
            return;
        }

        var ubicacion = new UbicacionFisicaSmartBin
        {
            NumeroEstacion = configuracion.NumeroEstacion,
            IdDispositivo = configuracion.IdDispositivo,
            Slot = evento.Slot
        };

        if (string.Equals(evento.Evento, EventoBinConectado, StringComparison.OrdinalIgnoreCase))
            UbicacionDetectada?.Invoke(ubicacion);
        else
            UbicacionDesconectada?.Invoke(ubicacion);
    }

    private void NotificarError(string mensaje)
    {
        try
        {
            ErrorDetectandoUbicacion?.Invoke(mensaje);
        }
        catch
        {
            // Los callbacks de diagnóstico no deben detener el flujo físico.
        }
    }
}
