using System.Text.Json;
using SmartBins.Core.Modelos.Comunicacion;

namespace SmartBins.Core.Servicios.Comunicacion;

/// <summary>
/// Convierte mensajes JSON del puente a modelos del dominio de comunicación.
/// Valida que el protocolo tenga un slot positivo; el rango concreto pertenece
/// a la configuración física del dispositivo, no al protocolo.
/// </summary>
public sealed class ProtocoloSmartBinsService
{
    private static readonly JsonSerializerOptions OpcionesJson = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public bool IntentarDeserializarEvento(
        string? mensajeJson,
        out EventoSmartBin? eventoSmartBin)
    {
        eventoSmartBin = null;

        if (string.IsNullOrWhiteSpace(mensajeJson))
            return false;

        try
        {
            EventoSmartBin? evento = JsonSerializer.Deserialize<EventoSmartBin>(
                mensajeJson,
                OpcionesJson);

            if (evento is null ||
                string.IsNullOrWhiteSpace(evento.Id) ||
                string.IsNullOrWhiteSpace(evento.Hora) ||
                string.IsNullOrWhiteSpace(evento.Evento) ||
                evento.Slot < 1)
            {
                return false;
            }

            eventoSmartBin = evento;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    public string SerializarComando(ComandoSmartBin comandoSmartBin)
    {
        ArgumentNullException.ThrowIfNull(comandoSmartBin);

        if (comandoSmartBin.Slot < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(comandoSmartBin),
                "El slot debe ser mayor que cero.");
        }

        if (string.IsNullOrWhiteSpace(comandoSmartBin.Id))
        {
            throw new ArgumentException(
                "El comando debe indicar el id del Smart Bin.",
                nameof(comandoSmartBin));
        }

        if (string.IsNullOrWhiteSpace(comandoSmartBin.Comando))
        {
            throw new ArgumentException(
                "El comando debe indicar la acción a ejecutar.",
                nameof(comandoSmartBin));
        }

        return JsonSerializer.Serialize(comandoSmartBin, OpcionesJson);
    }
}
