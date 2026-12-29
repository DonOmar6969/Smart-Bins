#!/usr/bin/env python3
"""Puente JSON por líneas entre SmartBins (serial) y ESP32 (TCP)."""
import argparse
import json
import logging
import socket
import threading
import time

import serial

LOG = logging.getLogger("smartbins")
MAX_LINEA = 8192


class Puente:
    def __init__(self, puerto, baudios, host, tcp_puerto):
        self.puerto, self.baudios = puerto, baudios
        self.host, self.tcp_puerto = host, tcp_puerto
        self.serial = None
        self.serial_lock = threading.Lock()
        self.clientes = {}
        self.clientes_lock = threading.Lock()

    def hacia_pc(self, mensaje):
        datos = (json.dumps(mensaje, ensure_ascii=True, separators=(",", ":")) + "\n").encode()
        with self.serial_lock:
            if self.serial is None:
                LOG.warning("Evento descartado: PC desconectada")
                return
            try:
                self.serial.write(datos)
            except serial.SerialException as exc:
                LOG.warning("Error al enviar a PC: %s", exc)

    def atender_esp32(self, conexion, direccion):
        identificador = None
        try:
            conexion.settimeout(60)
            with conexion, conexion.makefile("rb") as entrada:
                while True:
                    linea = entrada.readline(MAX_LINEA + 1)
                    if not linea:
                        break
                    if len(linea) > MAX_LINEA or not linea.endswith(b"\n"):
                        raise ValueError("Mensaje incompleto o demasiado largo")
                    mensaje = json.loads(linea)
                    if not isinstance(mensaje, dict):
                        raise ValueError("Mensaje inválido")
                    if identificador is None:
                        if mensaje.get("tipo") != "registro" or not isinstance(mensaje.get("id"), str) or not mensaje["id"].strip():
                            raise ValueError("Se requiere registro con id")
                        identificador = mensaje["id"]
                        with self.clientes_lock:
                            anterior = self.clientes.get(identificador)
                            self.clientes[identificador] = conexion
                        if anterior:
                            anterior.shutdown(socket.SHUT_RDWR)
                        LOG.info("Conectado %s desde %s", identificador, direccion)
                        continue
                    if mensaje.get("tipo") == "latido":
                        continue
                    if (mensaje.get("id") != identificador or
                        mensaje.get("evento") not in ("BIN_CONECTADO", "BIN_DESCONECTADO", "BOTON_PRESIONADO") or
                        type(mensaje.get("slot")) is not int or mensaje["slot"] < 1 or
                        not isinstance(mensaje.get("hora"), str) or not mensaje["hora"]):
                        LOG.warning("Evento inválido de %s", identificador)
                        continue
                    self.hacia_pc(mensaje)
        except (OSError, ValueError, json.JSONDecodeError) as exc:
            LOG.warning("Conexión ESP32 terminada: %s", exc)
        finally:
            with self.clientes_lock:
                if identificador and self.clientes.get(identificador) is conexion:
                    del self.clientes[identificador]

    def leer_pc(self):
        while True:
            try:
                with serial.Serial(self.puerto, self.baudios, timeout=1, write_timeout=1) as puerto:
                    with self.serial_lock:
                        self.serial = puerto
                    LOG.info("Serial conectado: %s", self.puerto)
                    buffer = bytearray()
                    while True:
                        datos = puerto.read(256)
                        for byte in datos:
                            if byte == 10:
                                if buffer:
                                    self.enviar_comando(bytes(buffer))
                                buffer.clear()
                            elif len(buffer) < MAX_LINEA:
                                buffer.append(byte)
                            else:
                                raise ValueError("Mensaje serial demasiado largo")
            except (serial.SerialException, OSError, ValueError) as exc:
                LOG.warning("Serial desconectado: %s", exc)
            finally:
                with self.serial_lock:
                    self.serial = None
            time.sleep(2)

    def enviar_comando(self, linea):
        try:
            mensaje = json.loads(linea)
            if not isinstance(mensaje, dict) or not isinstance(mensaje.get("id"), str) or not mensaje["id"] or type(mensaje.get("slot")) is not int or mensaje["slot"] < 1 or mensaje.get("comando") not in ("LED_ON", "LED_OFF"):
                raise ValueError("Comando inválido")
            with self.clientes_lock:
                cliente = self.clientes.get(mensaje["id"])
                if cliente is None:
                    LOG.warning("Comando descartado: %s desconectado", mensaje["id"])
                    return
                cliente.sendall(json.dumps(mensaje, separators=(",", ":")).encode() + b"\n")
        except (ValueError, OSError, json.JSONDecodeError) as exc:
            LOG.warning("No se pudo enviar comando: %s", exc)

    def ejecutar(self):
        threading.Thread(target=self.leer_pc, daemon=True).start()
        with socket.create_server((self.host, self.tcp_puerto), reuse_port=False) as servidor:
            LOG.info("Escuchando ESP32 en %s:%s", self.host, self.tcp_puerto)
            while True:
                conexion, direccion = servidor.accept()
                threading.Thread(target=self.atender_esp32, args=(conexion, direccion), daemon=True).start()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--serial", required=True, help="Puerto UART de la Raspberry, por ejemplo /dev/serial0")
    parser.add_argument("--baudios", type=int, default=9600)
    parser.add_argument("--host", default="0.0.0.0")
    parser.add_argument("--tcp-puerto", type=int, default=5000)
    args = parser.parse_args()
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(message)s")
    Puente(args.serial, args.baudios, args.host, args.tcp_puerto).ejecutar()
