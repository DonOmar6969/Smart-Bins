using System;

namespace SmartBins.Core.Servicios.Comunicacion
{
    /// <summary>
    /// Abstrae el canal entre la aplicacion y el puente de Smart Bins.
    /// Las implementaciones no tienen conocimiento de ventanas ni controles WPF.
    /// </summary>
    public interface IComunicacionSmartBinsService : IDisposable
    {
        /// <summary>
        /// Ocurre cuando el puente entrega un mensaje completo.
        /// En comunicaciones de entrada/salida el evento puede ejecutarse en un
        /// hilo que no es el de la interfaz; el consumidor WPF debe usar su
        /// Dispatcher antes de modificar controles visuales.
        /// </summary>
        event Action<string>? MensajeRecibido;

        /// <summary>
        /// Informa errores de apertura, lectura, escritura o cierre sin acoplar
        /// a los consumidores a una tecnologia de transporte concreta.
        /// </summary>
        event Action<Exception>? ErrorComunicacion;

        bool EstaConectado { get; }

        void Conectar();

        void Desconectar();

        void Enviar(string mensaje);
    }
}
