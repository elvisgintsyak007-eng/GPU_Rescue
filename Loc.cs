using System.Collections.Generic;

namespace GpuRescue
{
    /// <summary>Интерфейс: English по умолчанию, Русский по выбору. Журнал всегда на английском.</summary>
    static class Loc
    {
        public static string Lang = "en";
        static readonly Dictionary<string, string[]> Map = new Dictionary<string, string[]>();
        static void A(string k, string en, string ru) { Map[k] = new string[] { en, ru }; }
        public static string T(string k) { string[] v; if (!Map.TryGetValue(k, out v)) return k; return Lang == "ru" ? v[1] : v[0]; }
        public static string F(string k, params object[] a) { return string.Format(T(k), a); }

        static Loc()
        {
            // tray / actions
            A("app.started", "GPU Rescue is running", "GPU Rescue запущен");
            A("tip.driver", "Driver: {0}", "Драйвер: {0}");
            A("tip.power", "Power mode: {0}", "Режим питания: {0}");
            A("tip.full", "Fix everything: {0}", "Всё сразу: {0}");
            A("hk.busy", "Already used by another program: {0}", "Занято другой программой: {0}");
            A("menu.full", "Fix everything", "Исправить всё сразу");
            A("menu.driver", "Restart graphics driver", "Перезапустить драйвер видеокарты");
            A("menu.power", "Maximum performance + no sleep", "Максимальная производительность + без сна");
            A("menu.power.hi", "High performance + no sleep", "Высокая производительность + без сна");
            A("err.ultimate", "Windows could not provide the Maximum performance plan, High performance is used instead. Check the log.", "Windows не смогла предоставить план «Максимальная производительность», использован «Высокая». Смотрите журнал.");
            A("menu.settings", "Settings…", "Настройки…");
            A("menu.log", "Open log", "Открыть журнал");
            A("menu.exit", "Exit", "Выход");
            A("tray.tip", "GPU Rescue  {0} - fix everything", "GPU Rescue  {0} - исправить всё");
            A("act.driver", "Driver restart", "Перезапуск драйвера");
            A("act.power", "Power mode", "Режим питания");
            A("act.full", "Full fix", "Полное исправление");
            A("act.done", "{0}: done", "{0}: готово");
            A("act.err", "GPU Rescue - error", "GPU Rescue - ошибка");
            A("err.plan", "Could not activate the selected power plan (see the log).", "Не удалось включить выбранный план питания (см. журнал).");
            A("err.driver", "Could not restart the driver: {0}", "Не удалось перезапустить драйвер: {0}");
            A("enforce.note", "The power plan was switched - the selected plan has been restored.", "План питания был сменён - выбранный план возвращён.");

            // settings window
            A("f.title", "GPU Rescue - Settings", "GPU Rescue - настройки");
            A("g.hotkeys", "Hotkeys", "Горячие клавиши");
            A("l.hkDriver", "Restart driver:", "Перезапуск драйвера:");
            A("l.hkPower", "Power mode (performance, no sleep):", "Режим питания (производительность, без сна):");
            A("l.hkFull", "Fix everything:", "Исправить всё сразу:");
            A("hint.hk", "Click a field and press the combination you want (it must include Ctrl / Alt / Shift).", "Щёлкните в поле и нажмите нужную комбинацию (обязательно с Ctrl / Alt / Shift).");
            A("g.driver", "Driver restart", "Перезапуск драйвера");
            A("c.nv", "Also restart NVIDIA App / GeForce Experience (if running)", "Перезапускать NVIDIA App / GeForce Experience (если запущены)");
            A("c.deep", "Deep mode: also restart the NVIDIA Display Container service", "Глубокий режим: ещё перезапускать службу NVIDIA Display Container");
            A("g.power", "Power", "Питание");
            A("l.plan", "Power plan:", "План питания:");
            A("plan.high", "High performance", "Высокая производительность");
            A("plan.ult", "Ultimate performance", "Максимальная производительность");
            A("c.timers", "Disable sleep, hibernation, display and disk turn-off", "Отключить сон, гибернацию, выключение экрана и дисков");
            A("c.aspm", "Disable PCI Express power saving (ASPM) - a common cause of black screens", "Отключить энергосбережение PCI Express (ASPM) - частая причина чёрных экранов");
            A("c.keep", "Keep the PC and display awake while the program is running", "Не давать компьютеру и экрану засыпать, пока программа работает");
            A("c.enforce", "Watch the power plan: if the driver or Windows switches to Balanced, switch it back", "Следить за планом питания: если драйвер или Windows переключит на «Сбалансированный» - вернуть");
            A("c.onstart", "Apply the power mode when the program starts", "Применять режим питания при запуске программы");
            A("g.general", "General", "Общее");
            A("c.auto", "Start with Windows (as administrator, no UAC prompt)", "Запускать при старте Windows (с правами администратора, без запроса UAC)");
            A("c.sound", "Sound signals (handy with a black screen): short = start, two tones = done, low = error", "Звуковые сигналы (удобно при чёрном экране): короткий - старт, два тона - готово, низкий - ошибка");
            A("c.gpu", "Show GPU power, temperature and load (tray tooltip, tray menu, this window)", "Показывать потребление, температуру и загрузку GPU (подсказка в трее, меню, это окно)");
            A("gpu.wait", "GPU: reading…", "GPU: чтение…");
            A("gpu.na", "GPU stats unavailable: NVIDIA NVML is not working (see the log; a clean driver reinstall usually fixes it)", "Данные GPU недоступны: NVIDIA NVML не работает (см. журнал; обычно помогает чистая переустановка драйвера)");
            A("gpu.tip", "{0}  {1} W / {2} W · {3} °C · {4}%", "{0}  {1} Вт / {2} Вт · {3} °C · {4}%");
            A("gpu.line", "{0}: {1} W of {2} W · {3} °C · load {4}% · {5} MHz", "{0}: {1} Вт из {2} Вт · {3} °C · загрузка {4}% · {5} МГц");
            A("c.notify", "Show notifications", "Показывать уведомления");
            A("l.lang", "Language:", "Язык:");
            A("b.testDriver", "Test: driver", "Тест: драйвер");
            A("b.testPower", "Test: power", "Тест: питание");
            A("b.win", "Win key…", "Клавиша Win…");
            A("b.log", "Log", "Журнал");
            A("b.save", "Save", "Сохранить");
            A("b.close", "Close", "Закрыть");
            A("m.dup", "The hotkeys must all be different.", "Сочетания клавиш не должны повторяться.");
            A("m.autofail", "Could not create the autostart task. See the log for details.", "Не удалось создать задание автозапуска. Подробности в журнале.");
            A("m.busy", "These hotkeys are already used by another program: {0}\nPlease choose different ones.", "Эти сочетания уже заняты другой программой: {0}\nВыберите другие.");

            A("tab.keys", "Main", "Главная");
            A("tab.rollback", "Stable driver", "Стабильный драйвер");
            A("tab.power", "Driver and power", "Драйвер и питание");

            // v1.1: rollback to the stable driver
            A("tip.rollback", "Roll back to stable driver: {0}", "Откат на стабильный драйвер: {0}");
            A("menu.rollback", "Roll back to stable driver…", "Откатить на стабильный драйвер…");
            A("act.rollback", "Driver rollback", "Откат драйвера");
            A("l.hkRollback", "Roll back to stable driver:", "Откат на стабильный драйвер:");
            A("g.rollback", "Roll back to the stable driver", "Откат на стабильный драйвер");
            A("l.stable", "Stable driver - a specific .inf or .exe file (it may sit in a folder with many other drivers) or an unpacked driver folder:", "Стабильный драйвер - конкретный файл .inf или .exe (может лежать в папке с кучей других драйверов) или папка распакованного драйвера:");
            A("b.folder", "Folder…", "Папка…");
            A("b.file", "File .inf / .exe…", "Файл .inf / .exe…");
            A("l.args", "Installer arguments (.exe only):", "Параметры установщика (только для .exe):");
            A("hint.stable", "File .inf: only this driver is installed (pnputil), neighbouring drivers in the folder are ignored. File .exe: started silently with the arguments above (NVIDIA: -s -noreboot -noeula -clean). Folder: every .inf inside is installed. Nothing is removed until the source has been checked. If the PC restarts or the installation fails, it is finished automatically at the next Windows start, before sign-in.", "Файл .inf: ставится только этот драйвер (pnputil), соседние драйверы в папке игнорируются. Файл .exe: запускается тихо с параметрами выше (NVIDIA: -s -noreboot -noeula -clean). Папка: ставятся все .inf внутри. Пока источник не проверен, ничего не удаляется. Если ПК перезагрузится или установка сорвётся, она будет доведена до конца при следующем старте Windows, ещё до входа в систему.");
            A("c.wu", "Block Windows from installing graphics drivers by itself (Windows Update / device search) - recommended", "Запретить Windows самой ставить драйверы видеокарты (Центр обновления / поиск драйверов) - рекомендуется");
            A("c.confirm", "Rollback hotkey must be pressed twice within 6 seconds (protection against accidents)", "Хоткей отката нужно нажать дважды в течение 6 секунд (защита от случайного нажатия)");
            A("c.clean", "After removal also delete leftover NVIDIA files (installer cache, shader caches)", "После удаления убрать остатки NVIDIA (кэш установщика, кэши шейдеров)");
            A("c.reboot", "Restart the PC after the rollback (recommended)", "Перезагрузить ПК после отката (рекомендуется)");
            A("c.watch", "Notify me when the graphics driver version changes", "Уведомлять, если версия драйвера видеокарты изменилась");
            A("b.check", "Check (no changes)", "Проверить (без изменений)");
            A("b.mark", "Mark current driver as stable", "Считать текущий драйвер стабильным");
            A("l.cur", "Current driver: {0}   |   Stable (from the file or folder below): {1}", "Текущий драйвер: {0}   |   Стабильный (из файла или папки ниже): {1}");
            A("l.kind", "Type of the current driver:", "Тип текущего драйвера:");
            A("k.0", "not set", "не указан");
            A("k.1", "Game Ready", "Game Ready");
            A("k.2", "Studio", "Studio");
            A("hint.kind", "Windows does not store this: choose it once, it is remembered until the driver version changes.", "Windows это не хранит: укажите один раз, запомнится до смены версии драйвера."); 
            A("v.none", "unknown", "не задан");
            A("rb.arm", "Press {0} once more within 6 seconds to roll the driver back.", "Нажмите {0} ещё раз в течение 6 секунд, чтобы откатить драйвер.");
            A("rb.nopath", "The stable driver is not set or not found. Open Settings and specify it.", "Стабильный драйвер не задан или не найден. Откройте настройки и укажите путь.");
            A("rb.confirm", "The current graphics driver will be REMOVED and the stable one installed. The screen will flicker or go dark for a minute. Continue?", "Текущий драйвер видеокарты будет УДАЛЁН, затем установлен стабильный. Экран мигнёт или погаснет на минуту. Продолжить?");
            A("rb.ok", "Rollback finished. Driver version: {0}. A restart is recommended.", "Откат завершён. Версия драйвера: {0}. Рекомендуется перезагрузка.");
            A("rb.okreboot", "Rollback finished ({0}). The PC restarts in 20 seconds.", "Откат завершён ({0}). Компьютер перезагрузится через 20 секунд.");
            A("rb.changed", "Graphics driver changed: {0} -> {1}. Press {2} twice to roll back to the stable one.", "Драйвер видеокарты изменился: {0} -> {1}. Нажмите {2} дважды, чтобы откатить на стабильный.");
            A("rb.fail", "Rollback failed: {0}", "Откат не удался: {0}");
            A("rb.noafter", "no vendor driver was found after the installation - see the log", "после установки драйвер производителя не найден - см. журнал");
            A("pf.nopath", "the path is empty", "путь не указан");
            A("pf.nofound", "not found: {0}", "не найдено: {0}");
            A("pf.noinf", "no .inf files in this folder", "в папке нет .inf файлов");
            A("pf.notexe", "the file is not an .exe", "файл не .exe");
            A("pf.pnp", "pnputil.exe is missing (Windows 10 1607 or newer is required)", "нет pnputil.exe (нужна Windows 10 1607 или новее)");
            A("pf.bad", "PROBLEM: {0}", "ПРОБЛЕМА: {0}");
            A("pf.src", "Stable driver source: {0}", "Источник стабильного драйвера: {0}");
            A("pf.none", "No installed vendor display driver found - only the installation will be done.", "Установленный драйвер производителя не найден - будет выполнена только установка.");
            A("pf.remove", "Will be removed: {0}  v{1}  ({2})", "Будет удалён: {0}  v{1}  ({2})");
            A("c.defer", "DDU style: remove the driver, restart the PC and install the stable one at startup (instead of installing right away)", "Как в DDU: удалить драйвер, перезагрузить ПК и поставить стабильный при старте (вместо установки сразу)");
            A("rb.deferred", "The driver has been removed. The PC restarts; the stable driver is installed at startup, before sign-in.", "Драйвер удалён. Компьютер перезагрузится, стабильный драйвер будет установлен при старте, до входа в систему.");
            A("rb.resumed", "The interrupted rollback has been finished. Driver version: {0}. A restart is recommended.", "Прерванный откат доведён до конца. Версия драйвера: {0}. Рекомендуется перезагрузка.");
            A("rb.giveup", "5 attempts to finish the rollback failed - the pending operation was cancelled (see the log)", "5 попыток довести откат до конца не удались - отложенная операция отменена (см. журнал)");
            A("pf.pending", "An unfinished rollback is pending - it will be completed at the next start.", "Есть незавершённый откат - он будет доведён до конца при следующем старте.");
            A("pf.ready", "Ready: the rollback can be started.", "Готово: откат можно запускать.");

            // Win key diagnostics
            A("d.title", "Win key", "Клавиша Win");
            A("d.scan", "• A 'Scancode Map' (registry key remapping) was found", "• Найден «Scancode Map» (переназначение клавиш в реестре)");
            A("d.scanwin", " - and it affects the Win keys.", " - и он затрагивает клавиши Win.");
            A("d.nowin", "• {0}: policy NoWinKeys = 1 (Win keys disabled).", "• {0}: политика NoWinKeys = 1 (клавиши Win отключены).");
            A("d.dishk", "• {0}: DisabledHotkeys = \"{1}\" (Win+letter shortcuts disabled).", "• {0}: DisabledHotkeys = \"{1}\" (отключены сочетания Win+буква).");
            A("d.none", "No registry-level blocks of the Win key were found.", "Блокировок клавиши Win на уровне реестра Windows не найдено.");
            A("d.more", "Also check:", "Что ещё проверить:");
            A("d.sw", "• Keyboard/mouse software (Razer Synapse, Logitech G Hub, etc.): 'Game Mode' disables the Win key.", "• ПО клавиатуры/мыши (Razer Synapse, Logitech G Hub и т.п.): «Игровой режим» отключает клавишу Win.");
            A("d.hw", "• A hardware switch on the keyboard (Fn+Win, Fn+F6, etc.): gaming keyboards often have 'Win Lock'.", "• Аппаратный переключатель на клавиатуре (Fn+Win, Fn+F6 и т.п.): на игровых клавиатурах часто есть «Win Lock».");
            A("d.ask", "Remove the blocks that were found? A restart is required.", "Удалить найденные блокировки? Потребуется перезагрузка.");
            A("d.done", "Done. Please restart the computer.", "Готово. Перезагрузите компьютер.");
        }
    }
}
