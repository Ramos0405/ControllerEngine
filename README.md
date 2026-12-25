# ControllerEngine

Motor de controladores para DualShock 4 y DualSense en Windows, con panel de control.
Alternativa modular a DS4Windows, hecha con C# y .NET 10.

## Qué hace

- Lee el mando por USB o Bluetooth (HidSharp), con batería y giroscopio.
- Lo emula como un mando Xbox 360 virtual (ViGEm) y devuelve la vibración del juego al mando.
- Puntería por giroscopio con calibración automática, sumada al stick derecho.
- Zona muerta, anti-zona muerta, curvas de respuesta y suavizado anti-jitter.
- Remapeo (incluidos L2/R2), turbo y macros.
- Gatillos adaptativos del DualSense y color de la barra de luz.
- Perfiles con cambio automático según el juego abierto; se pueden exportar e importar.
- Panel con vista en vivo, editor de curvas y telemetría (Avalonia).

## Requisitos

- Windows 10/11 de 64 bits
- [ViGEmBus](https://github.com/nefarius/ViGEmBus) (mando virtual)
- [HidHide](https://github.com/nefarius/HidHide) (recomendado, evita la doble entrada)
- SDK de .NET 10 para compilar

## Estructura

| Proyecto | Qué hace |
|---|---|
| `Engine.Contracts` | Configuración y mensajes compartidos |
| `Engine.Core` | Lectura HID, pipeline y mando virtual |
| `Engine.IPC` | Servicio del motor y canal con el panel |
| `Engine.UI` | Aplicación de escritorio (panel + bandeja) |
| `Engine.Host.Console` | Motor sin interfaz, para depurar |

## Ejecutar

```powershell
dotnet run --project src/Engine.UI
```

## Pruebas

```powershell
dotnet test tests/Engine.Tests
```

## Configuración

Los perfiles se guardan en `%AppData%\ControllerEngine\profiles.json`. Un `config.json` de una versión
anterior se convierte en el perfil «Predeterminado». La variable `CONTROLLERENGINE_DATA` permite usar otra carpeta.

## Crear el instalador

Requiere [Inno Setup](https://jrsoftware.org/isdl.php).

```powershell
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
```

## HidHide

Agrega `ControllerEngine.exe` a la pestaña **Applications** de HidHide, o el programa no verá el mando.