# Preparar SmartBins con SQLite

Las dos aplicaciones deben estar en la misma carpeta para compartir `Datos` e `Imagenes`.
En una computadora con el SDK de .NET 10, desde la raíz del repositorio, publica
ambas aplicaciones en una carpeta nueva (ejemplo para Windows de 64 bits):

```powershell
dotnet publish SmartBins.csproj -c Release -r win-x64 --self-contained true -o output/SmartBinsPortable
dotnet publish SmartBins.Preparacion/SmartBins.Preparacion.csproj -c Release -r win-x64 --self-contained true -o output/SmartBinsPortable
```

Con ambas aplicaciones cerradas, copia las carpetas `Datos` e `Imagenes` de
`SmartBins_migrado` dentro de `output/SmartBinsPortable`, junto a los ejecutables.
La ruta final de la base debe ser `SmartBinsPortable/Datos/SmartBins.db` y las
imágenes deben quedar en `SmartBinsPortable/Imagenes`. No reemplaces una base
sin antes guardar una copia. En una instalación nueva sin archivo de base, la
aplicación crea una base vacía al abrirse.

Copia la carpeta completa a la otra computadora. Ejecuta las aplicaciones desde
esa carpeta, en una ubicación con permisos de escritura. Cierra ambas antes de
hacer una copia de seguridad o mover la carpeta. Conserva SQL Server como respaldo
hasta comprobar inventario, imágenes, ensambles, secuencias y preparación. La
migración existente debe validarse con los datos reales antes de usarla en producción.
