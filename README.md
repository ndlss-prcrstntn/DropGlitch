# DropGlitch

Визуализатор для диджеев: эффекты, глитчи и вспышки синхронизируются с музыкой в реальном времени — поверх видео или как самостоятельные визуалы.

**Стек:** Unity (C#), macOS + Windows, подписка (позже).

## Сейчас: live spectrum

При Play рисуется спектр + уровни **Bass / LowMid / HighMid / Treble** с живого входа:

- **Microphone** — по умолчанию, если нет loopback
- **PC / System** — системный звук через BlackHole / Stereo Mix / VB-Cable

### Как запустить

1. Unity Hub → **Open** → папка `DropGlitch` (Unity **2022.3 LTS** или новее).
2. Меню **DropGlitch → Play Spectrum Demo** (или сцена `Assets/Scenes/SpectrumDemo.unity` → **Play**).
3. Смотри вкладку **Game**, разреши микрофон если OS спросит.
4. Поговори / постучи рядом с ноутом — полосы должны двигаться.

### Системный звук

Unity не берёт system audio напрямую. Нужен loopback-вход (`★` в списке устройств).

#### macOS

1. [BlackHole](https://existential.audio/blackhole/)
2. Audio MIDI Setup → **Multi-Output Device** (Speakers + BlackHole)
3. Multi-Output как выход системы
4. В DropGlitch выбери **BlackHole**

#### Windows

- **Stereo Mix**, или [VB-Audio Cable](https://vb-audio.com/Cable/) / VoiceMeeter

Захваченный сигнал в приложении **заглушен**, чтобы не было эха.

## Структура

| Путь | Назначение |
|------|------------|
| `Assets/Scripts/SpectrumDemoBootstrap.cs` | старт, режимы ввода, UI устройств |
| `Assets/Scripts/SystemAudioCapture.cs` | захват mic / loopback |
| `Assets/Scripts/AudioSpectrumAnalyzer.cs` | FFT → полосы и bands |
| `Assets/Scripts/SpectrumFft.cs` | FFT для PCM |
| `Assets/Scripts/FrequencyBarVisualizer.cs` | отрисовка спектра |
| `Assets/Scenes/SpectrumDemo.unity` | стартовая сцена |

## Roadmap

### v0.1 — оверлеи на видео от баса

- загрузка MP4
- глитчи / вспышки от баса

### Дальше

- нативный WASAPI / ScreenCaptureKit без виртуального кабеля
- эффекты по частотам, 3D, пресеты, подписка
