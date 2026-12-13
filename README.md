# DropGlitch

**English** · [Русский](README.ru.md) · [Español](README.es.md) · [中文](README.zh.md)

DropGlitch is a real-time visual instrument for DJs. Pictures, video, and a few generated objects sit in a stack. Effects on that stack — glitches, flares, motion — follow the music as it plays.

**Stack:** Unity 6 (C#). Windows. macOS is not supported yet. The app speaks one language at a time: Russian, English, Spanish, or Chinese. The choice is in Settings.

## What you build

A show is a stack of objects, drawn from back to front. An object is a **picture**, a **sphere**, or a **flow**. A picture can share one frame with the others, or keep its own still or video. Choose that still on the picture, or drag one from the gallery onto the picture or a layer. Each object has its own layers.

A layer is one effect: melt, RGB, slices, invert, contrast, grain, flare, points, split, volume, motion, or camera. Where the effect listens to the music, you drag a band on the live spectrum. The bands are **Bass**, **LowMid**, **HighMid**, and **Treble**. Several layers can share one band: Shift-click it, or press Link on the open layer. The range and envelope stay one. Each layer keeps its own strength. A hide can follow any other hide, and react while that one is working or while it is quiet, so objects can take turns.

A show is saved as a `.dropglitch` project. The gallery holds pictures and video you drop in.

## Sound in

The spectrum is live:

- **Microphone** — the input when there is no loopback
- **System** — on Windows, the machine's output through WASAPI loopback

The captured signal is muted inside the app, so it does not play back out.

## Run

This release runs on Windows. Sound comes from the output: the same signal that reaches the speakers or the headphones. macOS is not supported yet. The rest is coming soon. For now, play on Windows.

Unzip the release and start `DropGlitch.exe`. Play anything and the bars should move. If the output device changes, press **Sound**.

To run it from the project instead:

1. In Unity Hub, **Open** the `DropGlitch` folder. The project uses Unity **6000.7**.
2. Menu **DropGlitch → Play Spectrum Demo**, or open `Assets/Scenes/SpectrumDemo.unity` and press **Play**.
3. Watch the **Game** view. Allow the microphone if the system asks.
4. Play music, or make a sound next to the machine. The bars should move.

### Windows

The app reads the default output device directly (WASAPI loopback): the same sound that reaches the speakers or the headphones. Play anything and the bars should move. If the output device changes, press **Sound**.

## Session logs

Each launch writes its own file. While debugging is on, the log keeps every action: opening a file, layers, a band on the spectrum, sliders, the project. An error is written together with the actions that led to it.

Files live in a `Logs` folder under the application data directory.

- Windows: `%USERPROFILE%\AppData\LocalLow\DropGlitch\DropGlitch\Logs`
- macOS: `~/Library/Application Support/DropGlitch/DropGlitch/Logs`

The name is `session-YYYY-MM-DD_HH-mm-ss.log`. The same path is printed in the Unity console at startup. Files older than a day are deleted on the next launch.

When debugging is finished, set `ErrorsOnly = true` in `Assets/Scripts/SessionLog.cs`. The file then keeps only errors, and each error still carries the actions that led to it.

## Layout

| Path | What it is |
|------|------------|
| `Assets/Scripts/SpectrumDemoBootstrap.cs` | Startup and input modes |
| `Assets/Scripts/DropGlitchAppUI.cs` | The show: objects, layers, gallery, projects, settings |
| `Assets/Scripts/BassGlitchVideo.cs` | Picture, video, and the effect stack |
| `Assets/Scripts/GlitchEffectSet.cs` | Objects, layers, and how a band drives an effect |
| `Assets/Scripts/ShellField.cs` | Sphere |
| `Assets/Scripts/FlowField.cs` | Flow |
| `Assets/Scripts/SystemAudioCapture.cs` | Microphone |
| `Assets/Scripts/WasapiLoopbackTap.cs` | Windows system audio |
| `Assets/Scripts/ExternalLevelsReader.cs` | Levels from the macOS tap or from WASAPI |
| `Assets/Scripts/AudioSpectrumAnalyzer.cs` | FFT into bars and bands |
| `Assets/Scripts/UiText.cs` | Every string the player sees |
| `Assets/Scripts/SessionLog.cs` | Session log |
| `Assets/Scenes/SpectrumDemo.unity` | The scene Play starts from |

## Roadmap

### Next

**Sequences and transitions.** Line up a series of states, and the passage from one state to the next.

**Conditions.** A rule can forbid a layer because of the other layers, including rules that combine. Two cases the rules have to cover:

- layer 1 stays hidden while layer 2 is visible
- layer 1 stays hidden while layer 3 and layer 4 are both visible

### Planned

**3D scenes.** Name a scene object, place 3D models on that scene, and run effects on the models.

**MIDI.** Connect a MIDI device and drive effects from it.

**Live sources.**

- A camera image as an object.
- The microphone as an input you choose for the show. Today it is already the input when there is no loopback.
- Audio captured from DJ software such as Rekordbox and Serato.

### Later

**An AI agent.** Paste a token and control the effects through an agent that uses it.

**Lighting.** Connect lighting devices and keep them in time with the rest of the show.
