# SmartBins: Raspberry Pi y ESP32

Arquitectura: PC SmartBins ⇄ serial UART ⇄ Raspberry Pi ⇄ Wi‑Fi/TCP ⇄ ESP32-C5 ⇄ sensores y actuadores. Los programas son una base de integración: todavía no hay sensores ni actuadores configurados y no se han probado con placas físicas.

## Conexión PC–Raspberry

Con la Raspberry y el adaptador apagados, conectar TX del adaptador USB‑serial al RX UART de la Raspberry, RX del adaptador al TX de la Raspberry y GND a GND. Verificar el pinout de la Raspberry y que la interfaz UART use señales de **3,3 V**; no conectar señales de 5 V a sus GPIO ni alimentar la Raspberry desde el pin de alimentación del adaptador. Activar la UART de la Raspberry y desactivar la consola de inicio de sesión serial. Identificar el dispositivo correcto en Linux (por ejemplo, `/dev/serial0`) y el puerto COM en Windows.

En la PC, configurar el puerto COM real y 9600 baudios en los archivos `SmartBins.Preparacion/App.config` y, para producción, `App.config`. Producción está inicialmente en modo `Simulada`; para usar hardware hay que configurar `Serial` y las estaciones físicas. Preparado ya está configurado en `Serial`.

## Raspberry

Instalar Python 3 y pySerial en un entorno apropiado para la distribución. Después ejecutar:

```sh
python3 -m pip install pyserial
python3 hardware/raspberry/puente.py --serial /dev/serial0 --baudios 9600
```

El puente escucha conexiones TCP en el puerto 5000. PC y Raspberry intercambian JSON UTF-8, un mensaje por línea. Los ESP32 se registran con su ID y el puente dirige los comandos al dispositivo correspondiente. Se recomienda asignar a la Raspberry una dirección IP fija o una reserva DHCP y restringir el puerto a la red confiable de dispositivos: esta versión no cifra ni autentica las conexiones.

## ESP32-C5

Instalar en Arduino IDE un paquete Arduino-ESP32 que incluya ESP32-C5 y la biblioteca ArduinoJson 7. Abrir `esp32/SmartBinsESP32/SmartBinsESP32.ino`, seleccionar la placa correcta y completar SSID, contraseña, IP de la Raspberry e ID del ESP32. El ID debe coincidir con la configuración de la estación en Preparado. Conectar el ESP32 a la misma red Wi‑Fi que la Raspberry.

La tabla `slots` incluye un ejemplo desactivado (`pinSensor = -1`). Una vez definido el sensor y su circuito, asignar un GPIO disponible y el nivel de presencia (`LOW` o `HIGH`), así como el modo de entrada adecuado. Añadir una fila por slot. No se deben asignar pines sin revisar el esquema específico de la placa, los pines reservados y el arranque. Comprobar que las señales del sensor sean compatibles con 3,3 V. `hora` contiene milisegundos desde el arranque, no una hora real.

Cada fila de `slots` representa un sensor de toma de un bin. Cuando su señal pasa al nivel de activación y permanece estable, el ESP32 envía `BOTON_PRESIONADO` con el ID del dispositivo y el número del slot. Se conserva ese nombre por compatibilidad con Producción; no requiere un botón físico. El sensor debe desactivarse antes de generar otra toma, y reconectar el ESP32 no genera tomas. Producción comprueba que el dispositivo y el slot correspondan al bin esperado.

Este sensor de toma no indica por sí mismo que el bin esté colocado. La detección de colocación usada en Preparado (`BIN_CONECTADO` y `BIN_DESCONECTADO`) queda pendiente de definir por separado. La implementación actual no define salidas de actuadores; los comandos `LED_ON` y `LED_OFF` se registran por el puerto de diagnóstico y no accionan hardware.

## Limitaciones de esta primera versión

- No hay confirmación de entrega ni cola persistente: si un equipo está desconectado, se pueden perder eventos o comandos. No se repiten tomas al reconectar.
- Conectar y validar primero un solo sensor y slot. Ajustar los tiempos y niveles al sensor real antes de ampliar el montaje.
- El protocolo de aplicación no informa al operador si un comando llegó al actuador. No utilizar esta versión para controlar procesos físicos sin verificar el comportamiento completo.
