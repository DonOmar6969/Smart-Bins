using SmartBins.Core.Modelos.Comunicacion;
using SmartBins.Core.Servicios.Comunicacion;

namespace SmartBins.Servicios.Produccion;

/// <summary>
/// Adapta eventos de Smart Bins a la entrada genérica de Producción. Puede
/// restringir cada operación al bin preparado esperado para ignorar botones de
/// otros slots de la misma estación.
/// </summary>
public sealed class SmartBinsStationInputService : IStationInputService, IDisposable
{
    public const string EventoBotonPresionado = "BOTON_PRESIONADO";
    public const string ComandoEncenderLed = "LED_ON";
    public const string ComandoApagarLed = "LED_OFF";

    private readonly IComunicacionSmartBinsService comunicacion;
    private readonly ProtocoloSmartBinsService protocolo;
    private readonly MapeoSmartBinsService mapeo;
    private readonly int numeroEstacion;
    private readonly string? ensamble;
    private readonly bool modoEstricto;
    private AsignacionSmartBin? ubicacionEsperada;
    private int confirmacionFisicaPendiente;
    private bool desechado;

    public SmartBinsStationInputService(
        IComunicacionSmartBinsService comunicacion,
        ProtocoloSmartBinsService protocolo,
        MapeoSmartBinsService mapeo,
        int numeroEstacion,
        string? ensamble = null,
        bool modoEstricto = false)
    {
        this.comunicacion = comunicacion ?? throw new ArgumentNullException(nameof(comunicacion));
        this.protocolo = protocolo ?? throw new ArgumentNullException(nameof(protocolo));
        this.mapeo = mapeo ?? throw new ArgumentNullException(nameof(mapeo));

        if (numeroEstacion <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(numeroEstacion),
                "El número de estación debe ser mayor que cero.");
        }

        this.numeroEstacion = numeroEstacion;
        this.ensamble = string.IsNullOrWhiteSpace(ensamble) ? null : ensamble.Trim();
        this.modoEstricto = modoEstricto;
        this.comunicacion.MensajeRecibido += Comunicacion_MensajeRecibido;
    }

    /// <summary>
    /// Ubicación configurada para la operación en curso. Es null mientras se
    /// mantiene la compatibilidad con los consumidores actuales de entrada WPF.
    /// </summary>
    public AsignacionSmartBin? UbicacionEsperada => ubicacionEsperada;

    /// <summary>
    /// Indica si la vista puede aceptar botón o teclado local para completar.
    /// En producción física la confirmación procede únicamente del Smart Bin.
    /// </summary>
    public bool PermiteEntradaManual => !modoEstricto;

    public event EventHandler? CompletarOperacionSolicitada;

    public event Action<EventoSmartBin>? EventoSmartBinRecibido;

    /// <summary>
    /// Resuelve la ubicación preparada de la parte actual y la deja como única
    /// ubicación autorizada para completar la operación.
    /// </summary>
    public AsignacionSmartBin ConfigurarBinEsperado(string numeroParte)
    {
        // Nunca conserva un slot anterior si la búsqueda de la nueva operación falla.
        Interlocked.Exchange(ref confirmacionFisicaPendiente, 0);
        ubicacionEsperada = null;
        AsignacionSmartBin? asignacion = mapeo.ObtenerAsignacionPreparada(
            numeroParte,
            numeroEstacion,
            ensamble);
        if (asignacion is null)
        {
            throw new InvalidOperationException(
                $"No hay un bin preparado para la parte {numeroParte} en la estación {numeroEstacion}.");
        }

        ubicacionEsperada = asignacion;
        if (modoEstricto)
            Interlocked.Exchange(ref confirmacionFisicaPendiente, 1);
        return asignacion;
    }

    public void LimpiarBinEsperado()
    {
        Interlocked.Exchange(ref confirmacionFisicaPendiente, 0);
        ubicacionEsperada = null;
    }

    public void EncenderLedBinEsperado() => EnviarComandoALaUbicacionEsperada(ComandoEncenderLed);

    public void ApagarLedBinEsperado()
    {
        if (desechado || ubicacionEsperada is null)
            return;

        EnviarComandoALaUbicacionEsperada(ComandoApagarLed);
    }

    public void SolicitarCompletarOperacion()
    {
        if (desechado || modoEstricto)
            return;

        NotificarCompletarOperacion();
    }

    public void Dispose()
    {
        if (desechado)
            return;

        desechado = true;
        comunicacion.MensajeRecibido -= Comunicacion_MensajeRecibido;
        CompletarOperacionSolicitada = null;
        EventoSmartBinRecibido = null;
        LimpiarBinEsperado();
    }

    private void Comunicacion_MensajeRecibido(string mensajeJson)
    {
        if (desechado ||
            !protocolo.IntentarDeserializarEvento(mensajeJson, out EventoSmartBin? eventoSmartBin) ||
            eventoSmartBin is null)
        {
            return;
        }

        if (!mapeo.PerteneceAEstacion(eventoSmartBin.Id, eventoSmartBin.Slot, numeroEstacion))
            return;

        EventoSmartBinRecibido?.Invoke(eventoSmartBin);

        if (!string.Equals(eventoSmartBin.Evento, EventoBotonPresionado, StringComparison.OrdinalIgnoreCase) ||
            !CorrespondeAlBinEsperado(eventoSmartBin))
        {
            return;
        }

        if (modoEstricto &&
            Interlocked.CompareExchange(ref confirmacionFisicaPendiente, 0, 1) != 1)
        {
            return;
        }

        NotificarCompletarOperacion();
    }

    private bool CorrespondeAlBinEsperado(EventoSmartBin evento)
    {
        // Sin una operación configurada mantiene la compatibilidad con las
        // pantallas existentes, salvo cuando Producción exige preparación física.
        if (ubicacionEsperada is null)
            return !modoEstricto;

        return string.Equals(
                   ubicacionEsperada.IdDispositivo,
                   evento.Id,
                   StringComparison.OrdinalIgnoreCase) &&
               ubicacionEsperada.Slot == evento.Slot;
    }

    private void EnviarComandoALaUbicacionEsperada(string comando)
    {
        if (desechado)
            return;

        AsignacionSmartBin asignacion = ubicacionEsperada
            ?? throw new InvalidOperationException("No hay un bin preparado configurado para la operación actual.");

        string mensaje = protocolo.SerializarComando(new ComandoSmartBin
        {
            Id = asignacion.IdDispositivo,
            Slot = asignacion.Slot,
            Comando = comando
        });
        comunicacion.Enviar(mensaje);
    }

    private void NotificarCompletarOperacion() =>
        CompletarOperacionSolicitada?.Invoke(this, EventArgs.Empty);
}
