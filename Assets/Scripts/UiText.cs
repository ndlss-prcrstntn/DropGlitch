using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Every string the running app shows. Order in each row: ru, en, es, zh.
/// A new control or message needs a row here before it appears in the UI.
/// </summary>
public static class UiText
{
    public const string Ru = "ru";
    public const string En = "en";
    public const string Es = "es";
    public const string Zh = "zh";

    public static readonly string[] Codes = { Ru, En, Es, Zh };
    public static readonly string[] NativeNames = { "Русский", "English", "Español", "中文" };

    static readonly Dictionary<string, string[]> Rows = new Dictionary<string, string[]>
    {
        { "pick_language", A("Выбери язык", "Choose a language", "Elige un idioma", "选择语言") },
        { "analyzer_missing", A("DropGlitch: нет анализатора — смотри консоль.", "DropGlitch: analyzer missing — check the console.", "DropGlitch: falta el analizador — mira la consola.", "DropGlitch：没有分析器 — 请看控制台。") },
        { "spectrum_title", A("DropGlitch — спектр", "DropGlitch — spectrum", "DropGlitch — espectro", "DropGlitch — 频谱") },
        { "file", A("Файл…", "File…", "Archivo…", "文件…") },
        { "gallery", A("Галерея", "Gallery", "Galería", "图库") },
        { "gallery_on", A("Галерея ●", "Gallery ●", "Galería ●", "图库 ●") },
        { "project", A("Проект", "Project", "Proyecto", "项目") },
        { "settings", A("Настройки", "Settings", "Ajustes", "设置") },
        { "language", A("Язык", "Language", "Idioma", "语言") },
        { "add_object", A("+ объект", "+ object", "+ objeto", "+ 对象") },
        { "add_layer", A("+ слой", "+ layer", "+ capa", "+ 图层") },
        { "back", A("назад", "back", "atrás", "返回") },
        { "sketch", A("набросок", "sketch", "boceto", "草稿") },
        { "sketch_note", A("Порядок слоёв здесь не считается", "Layer order is ignored here", "El orden de capas no cuenta", "这里不计图层顺序") },
        { "density", A("Плотность", "Density", "Densidad", "密度") },
        { "scale", A("Масштаб", "Scale", "Escala", "缩放") },
        { "shared_frame", A("общий кадр", "shared frame", "cuadro común", "共用画面") },
        { "shared", A("общий", "shared", "común", "共用") },
        { "horiz", A("Гориз", "Horiz", "Horiz", "水平") },
        { "vert", A("Верт", "Vert", "Vert", "垂直") },
        { "speed", A("Скорость", "Speed", "Velocidad", "速度") },
        { "force", A("Сила", "Force", "Fuerza", "力度") },
        { "wind", A("Ветер", "Wind", "Viento", "风速") },
        { "aim", A("Куда", "Aim", "Hacia", "方向") },
        { "edge", A("Край", "Edge", "Borde", "边缘") },
        { "hold", A("Месте", "Hold", "Quieto", "停住") },
        { "along", A("По траектории", "Along path", "Por la ruta", "沿轨迹") },
        { "decay", A("Возвр", "Return", "Vuelta", "回落") },
        { "gate", A("Порог", "Gate", "Umbral", "门槛") },
        { "atk", A("Atk", "Atk", "Ataque", "起音") },
        { "sens", A("Sens", "Sens", "Sens", "灵敏") },
        { "drag_band", A("протяни интервал", "drag a band", "arrastra una banda", "拖出频段") },
        { "invert", A("Инверсия", "Invert", "Invertir", "反相") },
        { "light", A("Свет", "Light", "Clara", "亮") },
        { "dark", A("Тёмные", "Dark", "Oscura", "暗") },
        { "outward", A("Наружу", "Out", "Fuera", "向外") },
        { "inward", A("Внутрь", "In", "Dentro", "向内") },
        { "mixed", A("Смесь", "Mix", "Mixto", "混合") },
        { "mode", A("Режим", "Mode", "Modo", "模式") },
        { "still", A("Статика", "Still", "Fija", "静止") },
        { "band", A("Интервал", "Band", "Banda", "频段") },
        { "depth", A("Глубина", "Depth", "Profundidad", "深度") },
        { "spectrum", A("Спектр", "Spectrum", "Espectro", "光谱") },
        { "gradient", A("Градиент", "Gradient", "Degradado", "渐变") },
        { "color", A("Цвет", "Color", "Color", "颜色") },
        { "hue_from", A("От", "From", "Desde", "从") },
        { "hue_to", A("До", "To", "Hasta", "到") },
        { "bw", A("Ч/Б", "B&W", "B/N", "黑白") },
        { "bw_level", A("Уровень", "Threshold", "Nivel", "阈值") },
        { "far", A("Даль", "Far", "Lejos", "远") },
        { "keep_flying", A("Не останавливаться", "Keep flying", "Sin parar", "不停") },
        { "delete_ask", A("Удалить «{0}» вместе со слоями?", "Delete “{0}” and its layers?", "¿Borrar «{0}» con sus capas?", "删除「{0}」及其图层？") },
        { "delete", A("Удалить", "Delete", "Borrar", "删除") },
        { "cancel", A("Отмена", "Cancel", "Cancelar", "取消") },
        { "front", A("Прямо", "Front", "Frente", "正视") },
        { "white", A("Белое", "White", "Blanco", "白") },
        { "black", A("Чёрное", "Black", "Negro", "黑") },
        { "paper_white", A("Фон белый", "White bg", "Fondo blanco", "白底") },
        { "paper_black", A("Фон чёрный", "Black bg", "Fondo negro", "黑底") },
        { "fullscreen", A("Полный экран", "Full screen", "Pantalla", "全屏") },
        { "sound", A("Звук", "Sound", "Sonido", "声音") },
        { "capture_restarted", A("Захват перезапущен", "Capture restarted", "Captura reiniciada", "采集已重启") },
        { "tap_restarted", A("Audio tap перезапущен", "Audio tap restarted", "Audio tap reiniciado", "音频采集已重启") },
        { "no_file", A("нет файла", "no file", "sin archivo", "无文件") },
        { "open_hint", A("Открой картинку или видео: «Файл»", "Open a picture or video: File", "Abre una imagen o un vídeo: Archivo", "打开图片或视频：用「文件」") },
        { "no_signal", A("Нет сигнала — включи звук в системе", "No signal — play audio on the system", "Sin señal — reproduce audio en el sistema", "无信号 — 请播放系统声音") },
        { "no_signal_mac", A("Нет сигнала спектра — проверь audio tap / BlackHole", "No spectrum — check audio tap / BlackHole", "Sin espectro — revisa audio tap / BlackHole", "无频谱 — 检查 audio tap / BlackHole") },
        { "add_layer_first", A("Сначала добавь слой", "Add a layer first", "Primero añade una capa", "请先添加图层") },
        { "move_no_band", A("Движению не нужен интервал", "Motion does not use a band", "El movimiento no usa banda", "运动不需要频段") },
        { "snap_no_band", A("Расщеплению не нужен интервал", "Split does not use a band", "La ruptura no usa banda", "碎裂不需要频段") },
        { "static_no_band", A("Статике не нужен интервал", "Still volume does not use a band", "El volumen fijo no usa banda", "静态体积不需要频段") },
        { "no_file_picked", A("Файл не выбран", "No file picked", "Ningún archivo elegido", "未选择文件") },
        { "open_failed", A("Не удалось открыть файл", "Could not open the file", "No se pudo abrir el archivo", "无法打开文件") },
        { "in_gallery", A("Файл в галерее", "Added to gallery", "En la galería", "已加入图库") },
        { "gallery_count", A("В галерее: {0}", "In gallery: {0}", "En la galería: {0}", "图库中：{0}") },
        { "no_media", A("Нет подходящих файлов", "No matching files", "No hay archivos válidos", "没有合适的文件") },
        { "gallery_drop", A("Добавь картинки и перетащи их на объект или слой", "Add pictures, then drag one onto an object or a layer", "Añade imágenes y arrástralas a un objeto o a una capa", "加入图片，再拖到对象或图层上") },
        { "drop_on_layer", A("Перетащи картинку на объект или слой", "Drag the picture onto an object or a layer", "Arrastra la imagen a un objeto o a una capa", "把图片拖到对象或图层上") },
        { "pick_image", A("Выбрать изображение", "Choose an image", "Elegir imagen", "选择图片") },
        { "choose_image", A("Выбрать…", "Choose…", "Elegir…", "选择…") },
        { "layer_frame", A("кадр объекта", "object frame", "cuadro del objeto", "对象画面") },
        { "layer_clear", A("сбросить", "clear", "quitar", "清除") },
        { "gallery_objects", A("Объекты", "Objects", "Objetos", "对象") },
        { "preset_name", A("Название", "Name", "Nombre", "名称") },
        { "name_needed", A("Нужно название", "Give it a name", "Ponle un nombre", "需要名称") },
        { "preset_added", A("Объект добавлен", "Object added", "Objeto añadido", "已添加对象") },
        { "file_open", A("Этот файл сейчас открыт", "This file is open", "Este archivo está abierto", "这个文件正在使用") },
        { "remove_failed", A("Не удалось убрать файл", "Could not remove the file", "No se pudo quitar el archivo", "无法移除文件") },
        { "removed", A("Убрано из галереи", "Removed from gallery", "Quitado de la galería", "已从图库移除") },
        { "untitled", A("без имени", "untitled", "sin nombre", "未命名") },
        { "save", A("Сохранить", "Save", "Guardar", "保存") },
        { "save_as", A("Сохранить как…", "Save as…", "Guardar como…", "另存为…") },
        { "open", A("Открыть…", "Open…", "Abrir…", "打开…") },
        { "recent", A("Последний", "Recent", "Reciente", "最近") },
        { "new_item", A("Новый", "New", "Nuevo", "新建") },
        { "saved", A("Сохранено", "Saved", "Guardado", "已保存") },
        { "not_saved", A("Не сохранено", "Not saved", "No se guardó", "未保存") },
        { "default_project", A("проект.dropglitch", "project.dropglitch", "proyecto.dropglitch", "项目.dropglitch") },
        { "no_recent", A("Нет сохранённого проекта", "No saved project", "No hay proyecto guardado", "没有已保存的项目") },
        { "new_project", A("Новый проект", "New project", "Proyecto nuevo", "新项目") },
        { "project_missing", A("Файл проекта не найден", "Project file not found", "No se encontró el proyecto", "找不到项目文件") },
        { "project_failed", A("Не удалось открыть проект", "Could not open the project", "No se pudo abrir el proyecto", "无法打开项目") },
        { "pick_media_first", A("Сначала выбери медиафайл.", "Pick a media file first.", "Primero elige un archivo.", "请先选择媒体文件。") },
        { "open_project", A("Открыть проект", "Open project", "Abrir proyecto", "打开项目") },
        { "save_project", A("Сохранить проект", "Save project", "Guardar proyecto", "保存项目") },
        { "add_gallery", A("Добавить в галерею", "Add to gallery", "Añadir a la galería", "添加到图库") },
        { "bad_format", A("Непонятный формат устройства вывода.", "Playback format is not usable.", "El formato de salida no sirve.", "播放格式无法使用。") },
        { "no_device", A("Нет устройства вывода. Подключи колонки или наушники.", "No playback device. Plug in speakers or headphones.", "No hay salida de audio. Conecta altavoces o auriculares.", "没有播放设备。请接上音箱或耳机。") },
        { "device_gone", A("Устройство вывода отключилось.", "The playback device disconnected.", "La salida de audio se desconectó.", "播放设备已断开。") },
        { "format_refused", A("Устройство вывода отказало в формате loopback.", "The playback device refused loopback.", "La salida rechazó el loopback.", "播放设备拒绝了环回格式。") },
        { "audio_service", A("Служба аудио Windows не запущена.", "The Windows audio service is not running.", "El servicio de audio de Windows no está en marcha.", "Windows 音频服务未运行。") },
        { "loopback_fail", A("Не удалось открыть loopback ({0}).", "Could not open loopback ({0}).", "No se pudo abrir el loopback ({0}).", "无法打开环回（{0}）。") },
        { "wasapi_subtype", A("Субформат WASAPI не PCM и не float.", "WASAPI subtype is not PCM or float.", "El subformato WASAPI no es PCM ni float.", "WASAPI 子格式不是 PCM 也不是 float。") },
        { "wasapi_tag", A("Формат WASAPI {0} не поддерживается.", "WASAPI format {0} is not supported.", "El formato WASAPI {0} no está soportado.", "不支持 WASAPI 格式 {0}。") },
        { "fx_melt", A("Плавка", "Melt", "Fundido", "融化") },
        { "fx_rgb", A("RGB", "RGB", "RGB", "RGB") },
        { "fx_slice", A("Резы", "Slices", "Cortes", "切割") },
        { "fx_invert", A("Негатив", "Invert", "Negativo", "负片") },
        { "fx_grade", A("Контраст", "Contrast", "Contraste", "对比") },
        { "fx_noise", A("Зерно", "Grain", "Grano", "颗粒") },
        { "fx_wave", A("Блики", "Flare", "Brillos", "闪光") },
        { "fx_points", A("Точки", "Points", "Puntos", "点") },
        { "fx_snap", A("Расщепление", "Split", "Ruptura", "碎裂") },
        { "fx_extrude", A("Объём", "Volume", "Volumen", "体积") },
        { "fx_move", A("Движение", "Motion", "Movimiento", "运动") },
        { "fx_camera", A("Камера", "Camera", "Cámara", "相机") },
        { "fx_hide", A("Скрытие", "Hide", "Ocultar", "显隐") },
        { "hide_bind", A("Привязать", "Link", "Unir", "连接") },
        { "hide_works", A("работает", "on", "activo", "生效") },
        { "hide_idle", A("молчит", "off", "quieto", "未生效") },
        { "hide_none", A("Других скрытий нет", "No other hides", "No hay más ocultaciones", "没有其他显隐") },
        { "fx_blink", A("Моргание", "Blink", "Parpadeo", "闪烁") },
        { "obj_picture", A("Картинка", "Picture", "Imagen", "图片") },
        { "obj_shell", A("Сфера", "Sphere", "Esfera", "球体") },
        { "obj_flow", A("Поток", "Flow", "Flujo", "流") },
        { "obj_text", A("Текст", "Text", "Texto", "文字") },
        { "obj_backdrop", A("Фон", "Backdrop", "Fondo", "背景") },
        { "cut_auto", A("По фону", "From backdrop", "Según el fondo", "按背景") },
        { "flash", A("Вспышка", "Flash", "Destello", "闪光") },
        { "flash_span", A("Длит", "Span", "Dur.", "时长") },
        { "sat", A("Насыщ", "Sat", "Satur.", "饱和") },
        { "lightness", A("Свет", "Light", "Luz", "明度") },
        { "font", A("Шрифт", "Font", "Fuente", "字体") },
        { "font_shelf", A("Готовые", "Included", "Incluidas", "内置") },
        { "font_own", A("Свои", "Custom", "Propias", "自定义") },
        { "font_add", A("Добавить шрифт…", "Add a font…", "Añadir fuente…", "添加字体…") },
        { "font_empty", A("Нет своих шрифтов", "No fonts yet", "Aún no hay fuentes", "还没有字体") },
        { "font_remove", A("убрать", "remove", "quitar", "移除") },
        { "font_pick", A("Выбрать шрифт", "Choose a font", "Elegir fuente", "选择字体") },
        { "font_failed", A("Не удалось прочитать шрифт", "Could not read that font", "No se pudo leer la fuente", "无法读取字体") },
        { "font_added", A("Шрифт добавлен", "Font added", "Fuente añadida", "已添加字体") },
        { "place", A("Место", "Place", "Lugar", "位置") },
        { "reveal", A("Показать", "Show", "Mostrar", "显示") },
        { "conceal", A("Скрыть", "Hide", "Ocultar", "隐藏") },
        { "freq_hide_all", A("Скрыть все", "Hide all", "Ocultar todo", "全部隐藏") },
        { "freq_show_all", A("Показать все", "Show all", "Mostrar todo", "全部显示") },
        { "couple", A("Сцепить", "Link", "Unir", "连接") },
        { "uncouple", A("Отцепить", "Unlink", "Separar", "分开") },
        { "bands_of", A("Частоты", "Bands", "Bandas", "频段") },
        { "band_bound", A("Диапазон привязан", "Range linked", "Rango unido", "已连接频段") },
        { "band_free", A("Диапазон снят", "Range removed", "Rango quitado", "已移除频段") },
        { "coupled", A("Один диапазон", "Same range", "Mismo rango", "同一频段") },
    };

    static bool _loaded;
    static int _index = -1;
    static Font _latin;
    static Font _cjk;
    static bool _fontsTried;

    public static bool Chosen => _index >= 0;
    public static int Index => _index < 0 ? 0 : _index;
    public static string Code => _index < 0 ? "" : Codes[_index];

    public static string FilePath => Path.Combine(Application.persistentDataPath, "language.txt");

    public static Font Font => FontFor(Index);

    public static Font FontFor(int index)
    {
        EnsureFonts();
        if (index == 3)
            return _cjk != null ? _cjk : _latin;
        return _latin != null ? _latin : _cjk;
    }

    public static void Load()
    {
        if (_loaded)
            return;
        _loaded = true;
        _index = ReadIndex();
    }

    public static void Choose(string code)
    {
        int index = IndexOf(code);
        if (index < 0)
            return;
        _index = index;
        _loaded = true;
        try
        {
            string path = FilePath;
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);
            File.WriteAllText(path, Codes[index]);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("DropGlitch: language was not saved. " + e.Message);
        }
    }

    public static string T(string key)
    {
        Load();
        return Line(key, Index);
    }

    public static string F(string key, object arg)
    {
        string value = arg == null ? "" : arg.ToString();
        return T(key).Replace("{0}", value);
    }

    public static string Line(string key, int index)
    {
        if (index < 0 || index > 3)
            index = 0;
        if (key != null && Rows.TryGetValue(key, out string[] row) && row != null && row.Length == 4)
            return row[index] ?? "";
        return key ?? "";
    }

    static string[] A(string ru, string en, string es, string zh)
    {
        return new[] { ru, en, es, zh };
    }

    static int ReadIndex()
    {
        try
        {
            if (!File.Exists(FilePath))
                return -1;
            return IndexOf(File.ReadAllText(FilePath));
        }
        catch (System.Exception)
        {
            return -1;
        }
    }

    static int IndexOf(string code)
    {
        if (string.IsNullOrEmpty(code))
            return -1;
        code = code.Trim().ToLowerInvariant();
        for (int i = 0; i < Codes.Length; i++)
            if (Codes[i] == code)
                return i;
        return -1;
    }

    static void EnsureFonts()
    {
        if (_fontsTried)
            return;
        _fontsTried = true;
        _latin = TryFont("Segoe UI", "PingFang SC", "Helvetica Neue", "Arial");
        _cjk = TryFont("Microsoft YaHei", "Microsoft YaHei UI", "PingFang SC", "Noto Sans CJK SC", "SimHei", "Segoe UI");
    }

    static Font TryFont(params string[] names)
    {
        try
        {
            return Font.CreateDynamicFontFromOSFont(names, 16);
        }
        catch (System.Exception)
        {
            return null;
        }
    }
}
