#include <WiFi.h>
#include <ArduinoJson.h>

// Completar antes de usar. El ID debe coincidir con App.config.
const char* WIFI_SSID = "REEMPLAZAR";
const char* WIFI_CLAVE = "REEMPLAZAR";
const char* RASPBERRY_IP = "192.168.1.10";
const uint16_t RASPBERRY_PUERTO = 5000;
const char* DISPOSITIVO_ID = "ESP32-001";

// Configurar solamente después de conocer la placa y la salida del sensor.
// pin = -1 desactiva el slot; no se asignan GPIO a ciegas.
struct Slot {
  int numero;
  int pinSensor;
  int nivelPresencia;
  int estadoEstable;
  int ultimaLectura;
  unsigned long cambioMs;
};
Slot slots[] = {{1, -1, LOW, HIGH, HIGH, 0}};
const unsigned long REBOTE_MS = 100;
const unsigned long REINTENTO_MS = 5000;
const unsigned long LATIDO_MS = 20000;
WiFiClient puente;
String entrada;
unsigned long ultimoIntento = 0;
unsigned long ultimoLatido = 0;

void enviarEvento(int slot, const char* tipoEvento) {
  JsonDocument evento;
  evento["id"] = DISPOSITIVO_ID;
  evento["slot"] = slot;
  // Marca de tiempo relativa al arranque; el ESP32 no tiene reloj configurado.
  evento["hora"] = String(millis());
  evento["evento"] = tipoEvento;
  serializeJson(evento, puente);
  puente.print('\n');
}

void conectarPuente() {
  if (puente.connected() || WiFi.status() != WL_CONNECTED || millis() - ultimoIntento < REINTENTO_MS) return;
  ultimoIntento = millis();
  if (!puente.connect(RASPBERRY_IP, RASPBERRY_PUERTO)) return;
  JsonDocument registro;
  registro["tipo"] = "registro";
  registro["id"] = DISPOSITIVO_ID;
  serializeJson(registro, puente);
  puente.print('\n');
  ultimoLatido = millis();
  // Reconectar no representa una nueva toma de componente.
}

void setup() {
  Serial.begin(115200); // Diagnóstico local; no es el enlace PC–Raspberry.
  for (auto &slot : slots) {
    if (slot.pinSensor < 0) continue;
    pinMode(slot.pinSensor, INPUT); // Ajustar al circuito y tipo de sensor real.
    slot.estadoEstable = slot.ultimaLectura = digitalRead(slot.pinSensor);
  }
  WiFi.mode(WIFI_STA);
  WiFi.begin(WIFI_SSID, WIFI_CLAVE);
}

void loop() {
  if (WiFi.status() != WL_CONNECTED && millis() - ultimoIntento >= REINTENTO_MS) {
    ultimoIntento = millis();
    WiFi.reconnect();
  }
  conectarPuente();
  for (auto &slot : slots) {
    if (slot.pinSensor < 0) continue;
    int lectura = digitalRead(slot.pinSensor);
    if (lectura != slot.ultimaLectura) {
      slot.ultimaLectura = lectura;
      slot.cambioMs = millis();
    }
    if (lectura != slot.estadoEstable && millis() - slot.cambioMs >= REBOTE_MS) {
      slot.estadoEstable = lectura;
      // Una activación estable genera una toma; debe desactivarse antes de otra.
      // Se conserva el nombre del protocolo que usa Producción.
      if (puente.connected() && lectura == slot.nivelPresencia)
        enviarEvento(slot.numero, "BOTON_PRESIONADO");
    }
  }
  if (puente.connected() && millis() - ultimoLatido >= LATIDO_MS) {
    puente.print("{\"tipo\":\"latido\"}\n");
    ultimoLatido = millis();
  }
  // Recibe comandos existentes de la aplicación, sin activar salidas no definidas.
  while (puente.connected() && puente.available()) {
    char caracter = puente.read();
    if (caracter == '\n') {
      Serial.print("Comando recibido (sin actuadores configurados): ");
      Serial.println(entrada);
      entrada = "";
    } else if (entrada.length() < 1024) entrada += caracter;
    else { entrada = ""; puente.stop(); }
  }
  delay(10);
}
