using System.Text.Json;
using System.Threading.Tasks;
using SmartBins.Core.Modelos.Comunicacion;

namespace SmartBins.Core.Servicios.Comunicacion
{
    /// <summary>
    /// Implementacion para desarrollar sin Raspberry Pi ni ESP32.
    /// No interpreta protocolos: las pruebas deciden que mensajes inyectar.
    /// </summary>
    public sealed class ComunicacionSimuladaService : IComunicacionSmartBinsService
    {
        private readonly object sincronizacion = new();
        private readonly List<string> mensajesEnviados = new();

        private bool desechado;

        public event Action<string>? MensajeRecibido;

        public event Action<Exception>? ErrorComunicacion;

        public bool EstaConectado { get; private set; }

        /// <summary>
        /// Copia de los mensajes enviados, util para pruebas y pantallas de diagnostico.
        /// </summary>
        public IReadOnlyList<string> MensajesEnviados
        {
            get
            {
                lock (sincronizacion)
                    return mensajesEnviados.ToArray();
            }
        }

        public void Conectar()
        {
            lock (sincronizacion)
            {
                ComprobarNoDesechado();
                EstaConectado = true;
            }
        }

        public void Desconectar()
        {
            lock (sincronizacion)
                EstaConectado = false;
        }

        public void Enviar(string mensaje)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(mensaje);

            lock (sincronizacion)
            {
                ComprobarNoDesechado();

                if (!EstaConectado)
                {
                    throw new InvalidOperationException(
                        "La comunicacion simulada no esta conectada.");
                }

                mensajesEnviados.Add(mensaje);
            }
        }

        /// <summary>
        /// Inyecta una respuesta que habria llegado desde el puente serial.
        /// </summary>
        public async Task SimularMensajeRecibido(
            string mensaje,
            int retrasoMs = 300)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(mensaje);
            ArgumentOutOfRangeException.ThrowIfNegative(retrasoMs);

            await Task.Delay(retrasoMs);

            lock (sincronizacion)
            {
                if (!EstaConectado || desechado)
                    return;
            }

            NotificarMensaje(mensaje);
        }

        /// <summary>
        /// Permite que una pantalla de diagnóstico simule el evento de dominio
        /// sin construir JSON ni conocer el protocolo de transporte.
        /// </summary>
        public Task SimularEventoAsync(EventoSmartBin evento, int retrasoMs = 0)
        {
            ArgumentNullException.ThrowIfNull(evento);
            return SimularMensajeRecibido(JsonSerializer.Serialize(evento), retrasoMs);
        }

        public void Dispose()
        {
            lock (sincronizacion)
            {
                if (desechado)
                    return;

                EstaConectado = false;
                desechado = true;
                mensajesEnviados.Clear();
            }

            MensajeRecibido = null;
            ErrorComunicacion = null;
        }

        private void ComprobarNoDesechado()
        {
            ObjectDisposedException.ThrowIf(desechado, this);
        }

        private void NotificarMensaje(string mensaje)
        {
            try
            {
                MensajeRecibido?.Invoke(mensaje);
            }
            catch (Exception ex)
            {
                try
                {
                    ErrorComunicacion?.Invoke(ex);
                }
                catch
                {
                    // La simulacion no debe fallar por un evento de diagnostico.
                }
            }
        }
    }
}
