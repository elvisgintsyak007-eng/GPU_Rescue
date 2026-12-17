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
