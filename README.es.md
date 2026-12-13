# DropGlitch

[English](README.md) · [Русский](README.ru.md) · **Español** · [中文](README.zh.md)

DropGlitch es un instrumento visual en tiempo real para DJs. Imágenes, vídeo y unos pocos objetos generados forman una pila. Los efectos de esa pila — glitches, destellos, movimiento — siguen la música mientras suena.

**Pila:** Unity 6 (C#). Windows. macOS todavía no está soportado. La aplicación habla un idioma a la vez: ruso, inglés, español o chino. La elección está en Ajustes.

## Qué se construye

Un show es una pila de objetos, dibujada de atrás hacia delante. Un objeto es una **imagen**, una **esfera** o un **flujo**. Una imagen puede compartir un cuadro con las demás o guardar su propio archivo, foto o vídeo. Esa imagen se elige en el propio objeto, o se arrastra desde la galería sobre la imagen o una capa. Cada objeto tiene sus capas.

Una capa es un efecto: fundido, RGB, cortes, negativo, contraste, grano, brillos, puntos, ruptura, volumen, movimiento o cámara. Si el efecto escucha la música, se arrastra una banda sobre el espectro en vivo. Las bandas son **Bass**, **LowMid**, **HighMid** y **Treble**. Varias capas pueden compartir una banda: Mayús y clic sobre ella, o el botón Unir en la capa abierta. El rango y la envolvente son uno. Cada capa conserva su propia fuerza. Un ocultar puede seguir a cualquier otro y reaccionar mientras ese está activo o mientras calla, y así los objetos se turnan.

El show se guarda como un proyecto `.dropglitch`. La galería guarda las imágenes y el vídeo que se sueltan ahí.

## De dónde sale el sonido

El espectro es en vivo:

- **Micrófono** — la entrada cuando no hay loopback
- **Sistema** — en Windows, la salida de la máquina por WASAPI loopback

La señal capturada queda en silencio dentro de la aplicación, así que no vuelve a salir.

## Cómo arrancar

Esta versión es para Windows. El sonido sale de la salida: la misma señal que llega a los altavoces o a los auriculares. macOS todavía no está soportado. Lo demás llegará pronto. Por ahora se puede jugar en Windows.

Descomprime la versión y abre `DropGlitch.exe`. Reproduce lo que sea y las barras deben moverse. Si cambia el dispositivo de salida, pulsa **Sonido**.

Para arrancarlo desde el proyecto:

1. En Unity Hub, **Open** de la carpeta `DropGlitch`. El proyecto usa Unity **6000.7**.
2. Menú **DropGlitch → Play Spectrum Demo**, o abre `Assets/Scenes/SpectrumDemo.unity` y pulsa **Play**.
3. Mira la vista **Game**. Permite el micrófono si el sistema lo pide.
4. Pon música o haz un sonido junto a la máquina. Las barras deben moverse.

### Windows

La aplicación lee el dispositivo de salida predeterminado directamente (WASAPI loopback): el mismo sonido que llega a los altavoces o a los auriculares. Reproduce lo que sea y las barras deben moverse. Si cambia el dispositivo de salida, pulsa **Sonido**.

## Registros de sesión

Cada arranque escribe su propio archivo. Con la depuración activa, el registro guarda cada acción: abrir un archivo, capas, una banda en el espectro, deslizadores, el proyecto. Un error se escribe junto con las acciones que lo precedieron.

Los archivos están en una carpeta `Logs` dentro del directorio de datos de la aplicación.

- Windows: `%USERPROFILE%\AppData\LocalLow\DropGlitch\DropGlitch\Logs`
- macOS: `~/Library/Application Support/DropGlitch/DropGlitch/Logs`

El nombre es `session-AAAA-MM-DD_HH-mm-ss.log`. La misma ruta se imprime en la consola de Unity al arrancar. Los archivos de más de un día se borran en el siguiente arranque.

Cuando termine la depuración, pon `ErrorsOnly = true` en `Assets/Scripts/SessionLog.cs`. El archivo guardará solo errores, y cada error seguirá llevando las acciones que llevaron hasta él.

## Estructura

| Ruta | Qué es |
|------|--------|
| `Assets/Scripts/SpectrumDemoBootstrap.cs` | Arranque y modos de entrada |
| `Assets/Scripts/DropGlitchAppUI.cs` | El show: objetos, capas, galería, proyectos, ajustes |
| `Assets/Scripts/BassGlitchVideo.cs` | Imagen, vídeo y la pila de efectos |
| `Assets/Scripts/GlitchEffectSet.cs` | Objetos, capas y cómo una banda mueve un efecto |
| `Assets/Scripts/ShellField.cs` | Esfera |
| `Assets/Scripts/FlowField.cs` | Flujo |
| `Assets/Scripts/SystemAudioCapture.cs` | Micrófono |
| `Assets/Scripts/WasapiLoopbackTap.cs` | Audio del sistema en Windows |
| `Assets/Scripts/ExternalLevelsReader.cs` | Niveles del tap en macOS o de WASAPI |
| `Assets/Scripts/AudioSpectrumAnalyzer.cs` | FFT en barras y bandas |
| `Assets/Scripts/UiText.cs` | Cada texto que ve quien usa la app |
| `Assets/Scripts/SessionLog.cs` | Registro de sesión |
| `Assets/Scenes/SpectrumDemo.unity` | La escena con la que empieza Play |

## Hoja de ruta

### Lo próximo

**Secuencias y transiciones.** Alinear una serie de estados y el paso de uno al siguiente.

**Condiciones.** Una regla puede prohibir una capa por culpa de las demás, también cuando las condiciones se combinan. Dos casos que las reglas tienen que cubrir:

- la capa 1 permanece oculta mientras la capa 2 está visible
- la capa 1 permanece oculta mientras la capa 3 y la capa 4 están visibles a la vez

### Planeado

**Escenas 3D.** Nombrar un objeto de escena, colocar modelos 3D en esa escena y aplicar efectos a los modelos.

**MIDI.** Conectar un dispositivo MIDI y mover los efectos desde él.

**Fuentes en vivo.**

- Una imagen de la cámara como objeto.
- El micrófono como entrada que se elige para el show. Hoy ya es la entrada cuando no hay loopback.
- Audio capturado de software de DJ como Rekordbox y Serato.

### Más adelante

**Un agente de IA.** Pegar un token y controlar los efectos a través de un agente que lo usa.

**Iluminación.** Conectar dispositivos de iluminación y mantenerlos al tiempo con el resto del show.
