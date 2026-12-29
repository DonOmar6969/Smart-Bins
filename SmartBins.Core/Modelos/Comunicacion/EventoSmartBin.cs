using System.Text.Json.Serialization;

namespace SmartBins.Core.Modelos.Comunicacion
{
    public sealed class EventoSmartBin
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("slot")]
        public int Slot { get; set; }

        [JsonPropertyName("hora")]
        public string Hora { get; set; } = string.Empty;

        [JsonPropertyName("evento")]
        public string Evento { get; set; } = string.Empty;
    }
}