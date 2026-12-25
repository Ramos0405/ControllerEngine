# CT3

<img src="docs/logo.png" alt="Logo de CT3" width="420">

Antes se llamaba ControllerEngine. Si ya lo usabas, tus perfiles pasan solos a la versión nueva.

Usa tu DualShock 4 o DualSense en cualquier juego de Windows, por USB o Bluetooth.
Es una alternativa modular a DS4Windows, hecha con C# y .NET 10, con panel de control en español.

El programa lee el mando, aplica tus ajustes y lo presenta al juego como un mando de Xbox 360.

## Funciones

**Puntería y sticks**
- Puntería con giroscopio sumada al stick derecho: siempre, o solo mientras aprietas (o no) un botón. Corrige sola la deriva del sensor.
- Zona muerta, límite exterior y anti-zona muerta, que compensa la zona muerta propia del juego.
- Curvas de respuesta (lineal, potencia, en S, dinámica y escalonada) con editor gráfico, para sticks y gatillos.
- Capa de apuntado (ADS): al mantener L2 baja la sensibilidad del stick y del giroscopio, con transición suave.
- Ayudas de puntería sobre tu propio stick: frenado al soltar, trazo recto y corrección fina al pasarte del blanco.
- Panel con tu mando dibujado y en vivo: pulsa una parte para ajustarla.
- Calibración medida: detecta el centro real de tu stick y calcula la menor zona muerta sin deriva.
- Campo de tiro que mide adquisición, dispersión y consistencia para comparar perfiles.
- Medición de la frecuencia real del mando, con lecturas repetidas y perdidas. Ver [cómo probar 1000 Hz](docs/1000hz.md).
- Perfil shooter listo para usar. Ver la [guía de calibración](docs/calibracion-shooter.md).
- Suavizado anti-jitter (filtro One Euro).

**Botones**
- Remapeo de cualquier botón, incluidos L2 y R2.
- Turbo de 1 a 30 pulsaciones por segundo.
- Macros de hasta 64 pasos: una vez, mientras mantienes el botón o alternando.

**Mando**
- Vibración del juego, con fuerza ajustable.
- Gatillos adaptativos del DualSense (resistencia, disparo o vibración), aunque el juego no los soporte.
- Color de la barra de luz, nivel de batería y aviso con luz roja al 15 % o menos.

**Perfiles**
- Cada perfil guarda todos los ajustes.
- Cambio automático al abrir un juego, y vuelta al perfil anterior al salir.
- Exportar e importar perfiles para compartirlos.

**Panel**
- Vista en vivo de sticks, gatillos y botones.
- Telemetría: frecuencia de lectura, estabilidad y tiempo de proceso.
- Sigue funcionando en la bandeja del sistema, puede iniciarse con Windows y busca actualizaciones.

## Mandos compatibles

| | DualShock 4 | DualSense / Edge |
|---|:---:|:---:|
| USB y Bluetooth | ✓ | ✓ |
| Giroscopio, batería, vibración y luz | ✓ | ✓ |
| Gatillos adaptativos | — | ✓ |

> **Estado:** el DualSense por USB está probado con un mando real (lectura, giroscopio, batería, vibración, luz y
> gatillos adaptativos). Bluetooth y el DualShock 4 solo tienen pruebas automáticas por ahora.

Por ahora se usa un mando a la vez. Si hay varios conectados, tienen prioridad los de USB.

## Instalación

1. Descarga el instalador desde [Releases](https://github.com/Ramos0405/ControllerEngine/releases) y ejecútalo.
2. Abre la pestaña **Componentes**. Si falta algo, la aplicación lo descarga de su página oficial, solo si aceptas:
   - [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases): crea el mando virtual. Es imprescindible.
   - [HidHide](https://github.com/nefarius/HidHide/releases): evita que el juego vea dos mandos a la vez. Recomendado.
3. Conecta el mando por USB o empareja el mando por Bluetooth. Para emparejarlo, mantén **PS + Share** (DualShock 4)
   o **PS + Create** (DualSense) hasta que la luz parpadee, y agrégalo en la configuración de Bluetooth de Windows.

Necesitas Windows 10 u 11 de 64 bits.

### Configurar HidHide

En *HidHide Configuration Client*:

1. En **Applications**, agrega `CT3.exe` (o pulsa *Permitir CT3* en la pestaña *Componentes*). Sin este paso, el programa tampoco verá el mando.
2. En **Devices**, marca tu mando y activa el ocultamiento.
3. Vuelve a conectar el mando.

## Primeros pasos

- **Perfil por juego:** en *Perfiles*, crea un perfil, abre el juego, elígelo en la lista y agrégalo.
- **Giroscopio:** actívalo y deja el mando quieto sobre la mesa un segundo para que se calibre. Si la mira va al revés, usa las casillas de invertir.
- **Anti-zona muerta:** súbela hasta que la mira responda al mínimo toque, sin moverse sola.
- **Macros:** cada paso es botón y milisegundos, separados por `;`. En `Cross 50; - 100; Cross+Circle 80`, el `-` es una pausa y el `+` junta botones.

Algunos juegos en línea prohíben las macros y el turbo. Revisa sus reglas antes de usarlos.

## Solución de problemas

| Problema | Qué revisar |
|---|---|
| «Sin mando» | Que esté encendido, que DS4Windows o Steam no lo estén usando y que `CT3.exe` esté agregado en HidHide. |
| «Mando virtual: no disponible» | Instala ViGEmBus desde *Componentes* y reinicia el programa. |
| El juego recibe cada botón dos veces | Oculta el mando físico con HidHide y desactiva Steam Input para ese juego. |
| La mira se mueve sola | Deja el mando quieto un segundo. Si sigue, sube la zona muerta o baja la anti-zona muerta. |

## Dónde se guarda la configuración

En `%AppData%\CT3\profiles.json`. Si vienes de una versión anterior, tu `config.json` se convierte
en el perfil «Predeterminado». Para usar otra carpeta, define la variable de entorno `CT3_DATA`.

## Desarrollo

Requiere el [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet run --project src/Engine.UI            # aplicación completa
dotnet run --project src/Engine.Host.Console  # motor sin panel, para depurar
dotnet test tests/Engine.Tests                # pruebas
```

La aplicación y la consola no deben ejecutarse a la vez: ambas usan el mando y el mismo canal de comunicación.

| Proyecto | Qué hace |
|---|---|
| `Engine.Core` | Lectura del mando, procesamiento, mando virtual, respuesta al mando y perfiles |
| `src/Engine.Contracts` | Configuración y mensajes compartidos |
| `src/Engine.IPC` | Servicio del motor, canal con el panel y detección del juego abierto |
| `src/Engine.UI` | Aplicación de escritorio (panel y bandeja) |
| `src/Engine.Host.Console` | Motor en consola |
| `tests/Engine.Tests` | Pruebas automáticas |

El recorrido de cada lectura es:

```text
Mando → calibración del giro → centro y zona muerta → suavizado → curvas → gatillos
      → ayudas de puntería → capa ADS → giroscopio → remapeo → turbo → macros → mando Xbox 360 virtual
```

### Crear el instalador

Requiere [Inno Setup](https://jrsoftware.org/isdl.php).

```powershell
powershell -ExecutionPolicy Bypass -File Installer\build-installer.ps1 -Version 0.3.0
```

### Publicar una versión

Al subir una etiqueta `v*` (por ejemplo, `v0.3.0`), GitHub Actions crea el instalador y publica la versión.
Las aplicaciones ya instaladas la ofrecerán como actualización.
