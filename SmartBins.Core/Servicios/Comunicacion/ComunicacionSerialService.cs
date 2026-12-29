using System.IO;
using System.IO.Ports;
using System.Text;

namespace SmartBins.Core.Servicios.Comunicacion
{
    /// <summary>
    /// Canal serial entre la PC y el script puente que se ejecuta en la Raspberry Pi.
    /// Cada mensaje se delimita con salto de linea, igual que SerialPort.WriteLine.
    /// </summary>
    public sealed class ComunicacionSerialService : IComunicacionSmartBinsService
    {
        public const int BaudRatePredeterminado = 9600;

        private const int LongitudMaximaMensaje = 8 * 1024;

        private readonly object sincronizacion = new();
        private readonly SerialPort puerto;
        private readonly StringBuilder bufferEntrada = new();

        private volatile bool estaConectado;
        private bool desechado;

        public event Action<string>? MensajeRecibido;

        public event Action<Exception>? ErrorComunicacion;

        public bool EstaConectado => estaConectado;

        public string NombrePuerto { get; }

        public int BaudRate { get; }

        public ComunicacionSerialService(
            string nombrePuerto,
            int baudRate = BaudRatePredeterminado)
        {
            if (string.IsNullOrWhiteSpace(nombrePuerto))
                throw new ArgumentException(
                    "Debe indicar el nombre del puerto serial.",
                    nameof(nombrePuerto));

            if (baudRate <= 0)
                throw new ArgumentOutOfRangeException(nameof(baudRate));

            NombrePuerto = nombrePuerto;
            BaudRate = baudRate;

            puerto = new SerialPort
            {
                PortName = NombrePuerto,
                BaudRate = BaudRate,
                Parity = Parity.None,
                DataBits = 8,
                StopBits = StopBits.One,
                Handshake = Handshake.None,
                NewLine = "\n",
                Encoding = Encoding.UTF8,
                ReadTimeout = 1000,
                WriteTimeout = 1000
            };

            puerto.DataReceived += Puerto_DataReceived;
        }

        public void Conectar()
        {
            try
            {
                lock (sincronizacion)
                {
                    ComprobarNoDesechado();

                    if (estaConectado)
                        return;

                    puerto.Open();
                    bufferEntrada.Clear();
                    estaConectado = true;
                }
            }
            catch (Exception ex)
            {
                estaConectado = false;
                NotificarError(ex);
                throw;
            }
        }

        public void Desconectar()
        {
            Exception? errorCierre;

            lock (sincronizacion)
            {
                errorCierre = CerrarPuerto();
                bufferEntrada.Clear();
            }

            if (errorCierre is not null)
                NotificarError(errorCierre);
        }

        public void Enviar(string mensaje)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(mensaje);

            Exception? errorEnvio = null;

            lock (sincronizacion)
            {
                ComprobarNoDesechado();

                if (!estaConectado || !puerto.IsOpen)
                {
                    throw new InvalidOperationException(
                        "El puerto serial no esta conectado.");
                }

                try
                {
                    puerto.WriteLine(mensaje);
                }
                catch (Exception ex)
                {
                    errorEnvio = ex;
                    CerrarPuerto();
                }
            }

            if (errorEnvio is null)
                return;

            NotificarError(errorEnvio);
            throw new IOException(
                "No fue posible enviar el mensaje por el puerto serial.",
                errorEnvio);
        }

        public void Dispose()
        {
            Exception? errorCierre;

            lock (sincronizacion)
            {
                if (desechado)
                    return;

                desechado = true;
                puerto.DataReceived -= Puerto_DataReceived;
                errorCierre = CerrarPuerto();
                bufferEntrada.Clear();
            }

            puerto.Dispose();

            if (errorCierre is not null)
                NotificarError(errorCierre);

            MensajeRecibido = null;
            ErrorComunicacion = null;
        }

        private void Puerto_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            List<string>? mensajes = null;
            Exception? errorLectura = null;

            lock (sincronizacion)
            {
                if (!estaConectado)
                    return;

                try
                {
                    bufferEntrada.Append(puerto.ReadExisting());
                    mensajes = ExtraerMensajesCompletos();
                }
                catch (Exception ex)
                {
                    errorLectura = ex;
                    CerrarPuerto();
                }
            }

            if (errorLectura is not null)
            {
                NotificarError(errorLectura);
                return;
            }

            if (mensajes is null)
                return;

            foreach (string mensaje in mensajes)
                NotificarMensaje(mensaje);
        }

        private List<string> ExtraerMensajesCompletos()
        {
            if (bufferEntrada.Length > LongitudMaximaMensaje &&
                bufferEntrada.ToString().IndexOf('\n') < 0)
            {
                bufferEntrada.Clear();
                throw new InvalidDataException(
                    "Se recibio un mensaje serial sin delimitador de fin.");
            }

            var mensajes = new List<string>();
            string contenido = bufferEntrada.ToString();
            int indiceFin;

            while ((indiceFin = contenido.IndexOf('\n')) >= 0)
            {
                string mensaje = contenido[..indiceFin].Trim();
                contenido = contenido[(indiceFin + 1)..];

                if (!string.IsNullOrWhiteSpace(mensaje))
                    mensajes.Add(mensaje);
            }

            bufferEntrada.Clear();
            bufferEntrada.Append(contenido);

            return mensajes;
        }

        private Exception? CerrarPuerto()
        {
            estaConectado = false;

            if (!puerto.IsOpen)
                return null;

            try
            {
                puerto.Close();
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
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
                // Un consumidor no debe detener la lectura del puerto.
                NotificarError(ex);
            }
        }

        private void NotificarError(Exception error)
        {
            try
            {
                ErrorComunicacion?.Invoke(error);
            }
            catch
            {
                // Los eventos de diagnostico no deben propagar fallos al hilo serial.
            }
        }
    }
}
