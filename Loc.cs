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

            // v1.1.9: программы, которым нужна связь с видеодрайвером
            A("tab.progs", "Programs", "Программы");
            A("g.progs", "Programs that need the graphics driver", "Программы, которым нужен видеодрайвер");
            A("hint.progs", "Add programs that freeze after the driver is restarted (3ds Max, Blender, Photoshop...). Before the driver is restarted or rolled back, each one that is running is saved as a copy and then force-closed, so nothing is lost and nothing stays frozen.", "Добавьте программы, которые зависают после перезапуска драйвера (3ds Max, Blender, Photoshop...). Перед перезапуском или откатом драйвера каждая запущенная программа из списка сохраняется копией и принудительно закрывается: ничего не теряется и ничего не остаётся зависшим.");
            A("col.name", "Program", "Программа");
            A("col.path", "File", "Файл");
            A("b.padd", "+ Add .exe…", "+ Добавить .exe…");
            A("b.prun", "+ From running…", "+ Из запущенных…");
            A("b.prem", "Remove selected", "Убрать выбранную");
            A("b.ptest", "Test on selected", "Проверить на выбранной");
            A("prun.none", "(no programs with a window found)", "(нет программ с окном)");
            A("c.guard", "Save and close these programs before restarting or rolling back the driver", "Сохранять и закрывать эти программы перед перезапуском и откатом драйвера");
            A("g.sel", "Selected program", "Выбранная программа");
            A("p.sel0", "Select a program in the list.", "Выберите программу в списке.");
            A("c.pcopy", "Save a copy of the open document before closing", "Сохранять копию открытого документа перед закрытием");
            A("l.pkeys", "\"Save As\" hotkey in this program:", "Клавиши «Сохранить как» в этой программе:");
            A("b.pkeys", "Ctrl+Shift+S", "Ctrl+Shift+S");
            A("hint.pcopy", "The copy is saved next to the original: the Save As window opens in the document's folder, and the name gets the prefix (scene.max -> _scene.max). An existing copy with that name is replaced. Ctrl+Shift+S is Save As in 3ds Max, Photoshop, Blender, Office and most programs; if yours differs, click the field and press its Save As keys.", "Копия сохраняется рядом с оригиналом: окно «Сохранить как» открывается в папке документа, к имени добавляется префикс (scene.max -> _scene.max). Прежняя копия с таким именем заменяется. Ctrl+Shift+S - «Сохранить как» в 3ds Max, Photoshop, Blender, Office и большинстве программ; если у вашей иначе - щёлкните в поле и нажмите её клавиши «Сохранить как».");
            A("l.prefix", "Copy name prefix:", "Префикс имени копии:");
            A("l.pwait", "Wait for the save (seconds):", "Ждать сохранения (секунд):");
            A("c.pforce", "Close a program even if its copy could not be saved (otherwise it stays open and a warning is shown)", "Закрывать программу, даже если копию не удалось сохранить (иначе она остаётся открытой и показывается предупреждение)");
            A("p.testask", "{0} will be saved as a copy (if it is running) and then CLOSED. Continue?", "{0} будет сохранена копией (если запущена) и затем ЗАКРЫТА. Продолжить?");
            A("act.guard", "Closing programs", "Закрытие программ");
            A("g.saved", "Copy saved: {0}", "Копия сохранена: {0}");
            A("g.savedunk", "Copy saved: {0}", "Копия сохранена: {0}");
            A("g.hung", "{0} is not responding - closed without saving.", "{0} не отвечает - закрыта без сохранения.");
            A("g.fail", "Could not save a copy of {0}: {1}. It was left open.", "Не удалось сохранить копию {0}: {1}. Программа оставлена открытой.");
            A("g.failkilled", "Could not save a copy of {0}: {1}. It was closed anyway.", "Не удалось сохранить копию {0}: {1}. Программа всё равно закрыта.");
            A("g.closed", "{0}: closed.", "{0}: закрыта.");
            A("g.notrun", "{0} is not running.", "{0} не запущена.");

            // v1.2.0: запись на SSD
            A("tab.ssd", "SSD / HDD", "SSD / HDD");
            A("u.size", "B|KB|MB|GB|TB|PB", "Б|КБ|МБ|ГБ|ТБ|ПБ");
            A("u.time", "d|h|min", "д|ч|мин");
            A("g.ssd", "Drives: space, wear and writes", "Диски: место, износ и запись");
            A("ssd.wait", "Reading the drives…", "Чтение данных о дисках…");
            A("ssd.st.off", "Watching is off. The Refresh button makes a one-time check.", "Наблюдение выключено. Кнопка «Обновить» - разовая проверка.");
            A("ssd.st.on", "Watching since {0} - day {1} of {2}, a check every {3} min.", "Наблюдение с {0} - день {1} из {2}, проверка раз в {3} мин.");
            A("ssd.st.on0", "Watching since {0}, a check every {1} min.", "Наблюдение с {0}, проверка раз в {1} мин.");
            A("ssd.st.done", "The watch is finished (started {0}, {1} days). Press \"Watch again\" to start a new one.", "Наблюдение закончено (началось {0}, {1} сут.). «Наблюдать заново» запустит новое.");
            A("ssd.finished", "SSD watch finished. Open Settings - SSD to see the results.", "Наблюдение за SSD закончено. Откройте Настройки - SSD, чтобы увидеть итоги.");
            A("ssd.alert", "{0} has written {1} in {2} - about {3} per day. That is far more than normal and it wears the SSD (a known NVIDIA driver bug does exactly this). Open Settings - SSD.", "{0} записал {1} за {2} - примерно {3} в сутки. Это намного больше нормы, и это изнашивает SSD (именно так проявляется известная ошибка драйвера NVIDIA). Откройте Настройки - SSD.");
            A("ssd.nodrives", "Could not read the drive data (administrator rights are needed; RAID and USB drives are not supported).", "Не удалось прочитать данные дисков (нужны права администратора; RAID и USB-диски не поддерживаются).");
            A("ssd.space", "Space: {0} of {1} used ({2}%)", "Занято: {0} из {1} ({2}%)");
            A("ssd.nospace", "Space: no volume with a drive letter on this drive", "Место: на этом диске нет томов с буквой");
            A("ssd.wear", "Wear: {0}% of the rated life used · spare {1}% · {2} °C", "Износ: использовано {0}% ресурса · запас {1}% · {2} °C");
            A("ssd.nosmart", "Total written and wear are not available for this drive (NVMe drives usually report them; RAID and USB bridges often do not). The program list below works for every drive.", "Общий объём записи и износ для этого диска недоступны (NVMe обычно их сообщают, RAID и USB-переходники часто нет). Список программ ниже работает для любых дисков.");
            A("ssd.total", "Written in total: {0} in {1} of work (about {2} per day)", "Записано за всё время: {0} за {1} работы (в среднем {2} в сутки)");
            A("ssd.d1", "Last 24 hours: {0}", "За 24 часа: {0}");
            A("ssd.d7", "Last 7 days: {0}", "За 7 суток: {0}");
            A("ssd.over", "{0} (over {1})", "{0} (за {1})");
            A("ssd.nohist", "History is being collected: the 24-hour and 7-day totals appear after the first hours of watching.", "История копится: суммы за 24 часа и 7 суток появятся после первых часов наблюдения.");
            A("ssd.needon", "Turn on \"Watch the SSD writes\" and press Save first.", "Сначала включите «Следить за записью на SSD» и нажмите «Сохранить».");
            A("ssd.crit", "⚠ The drive reports a critical warning (code {0}). Back up your data.", "⚠ Диск сообщает о критическом состоянии (код {0}). Сделайте копию данных.");
            A("ssd.w.head", "Programs that write the most (since each one started)", "Больше всех пишут программы (с момента запуска каждой)");
            A("col.written", "Written", "Записано");
            A("col.running", "Running", "Работает");
            A("col.perday", "Per day", "В сутки");
            A("col.nowday", "Now, per day", "Сейчас, в сутки");
            A("ssd.w.hint", "The numbers are what each program asked Windows to write since it started (they include the file cache, so slightly more than reaches the SSD). \"Per day\" is the average since the program started, \"Now\" appears after the second check. Normal NVIDIA background programs write far less than 1 GB a day.", "Цифры - сколько каждая программа попросила Windows записать с момента своего запуска (с учётом файлового кэша, поэтому чуть больше, чем доходит до SSD). «В сутки» - среднее с запуска программы, «Сейчас» появляется после второй проверки. Обычные фоновые программы NVIDIA пишут намного меньше 1 ГБ в сутки.");
            A("ssd.hot", "⚠ {0} writes about {1} per day - far above the limit of {2} GB. Clean the NVIDIA log below, then update or roll back the driver.", "⚠ {0} пишет около {1} в сутки - намного выше предела в {2} ГБ. Очистите журнал NVIDIA ниже, затем обновите или откатите драйвер.");
            A("ssd.nv", "NVIDIA programs write: {0} per day (≈ {1} per hour), limit {2} per day", "Программы NVIDIA пишут: {0} в сутки (≈ {1} в час), предел {2} в сутки");
            A("ssd.nv0", "NVIDIA programs: nothing noticeable is being written (limit {0} per day)", "Программы NVIDIA: заметной записи нет (предел {0} в сутки)");
            A("ssd.hddinfo", "Hard disk: it does not report how much it has written, the program list below still works.", "Жёсткий диск: он не сообщает, сколько на него записано, список программ ниже работает.");
            A("ssd.hddkept", "Head parking is prevented here (a tiny write every {0} s).", "Парковка головок здесь предотвращается (крошечная запись раз в {0} с).");
            A("g.hdd", "Hard disks (HDD)", "Жёсткие диски (HDD)");
            A("c.hdd", "Do not let the heads park (stops the constant clicking): write a tiny file to each internal HDD every few seconds, like the KeepAliveHD program", "Не давать головкам парковаться (убирает постоянные щелчки): раз в несколько секунд писать крошечный файл на каждый внутренний HDD, как программа KeepAliveHD");
            A("l.hddsec", "Write every (seconds):", "Писать каждые (секунд):");
            A("hint.hdd", "The drive firmware or Windows parks the heads after a few seconds of idle time and loads them again on the next access - that is the click, even on new disks. A few bytes every few seconds keep the disk busy enough. It affects internal hard disks only, never SSDs; the disk then no longer spins down or sleeps. Unchecking removes the tiny file (.gpurescue-keepalive in the disk root).", "Прошивка диска или Windows паркует головки после нескольких секунд простоя и снова выводит при обращении - это и есть щелчок, даже у новых дисков. Несколько байт раз в несколько секунд не дают диску простаивать. Работает только для внутренних жёстких дисков, SSD не затрагиваются; диск при этом не останавливает вращение и не засыпает. Если снять галочку, крошечный файл (.gpurescue-keepalive в корне диска) удаляется.");
            A("b.srefresh", "Refresh", "Обновить");
            A("b.swatch", "Watch again", "Наблюдать заново");
            A("b.sscan", "Find NVIDIA log files", "Найти файлы журнала NVIDIA");
            A("b.sclean", "Clean…", "Очистить…");
            A("g.sclean", "Clean the NVIDIA log files", "Очистка файлов журнала NVIDIA");
            A("hint.sclean", "Only the files of the known NVIDIA log bug are touched: nvlog* and *.nvlgstg inside ProgramData\\NVIDIA Corporation\\nvtopps. Nothing else: no Windows files, no driver, no NVIDIA settings, no registry. Folders and links are never followed, files that are still in use are skipped, and every deleted file is written to the log. The driver creates the log again - the real cure is a driver without the bug.", "Затрагиваются только файлы известной ошибки журнала NVIDIA: nvlog* и *.nvlgstg внутри ProgramData\\NVIDIA Corporation\\nvtopps. Больше ничего: ни файлов Windows, ни драйвера, ни настроек NVIDIA, ни реестра. По папкам-ссылкам не ходим, занятые файлы пропускаем, каждый удалённый файл пишется в журнал. Драйвер создаст журнал снова - настоящее лекарство это драйвер без ошибки.");
            A("c.sstop", "Stop the NVIDIA Display Container service for a few seconds so the file is not in use (it is started again right away)", "Остановить службу NVIDIA Display Container на несколько секунд, чтобы файл не был занят (затем она сразу запускается снова)");
            A("c.scache", "Also delete the NVIDIA shader caches (rebuilt automatically; the first launch of a game may be slower)", "Заодно удалить кэши шейдеров NVIDIA (пересоздаются сами; первый запуск игры может быть медленнее)");
            A("sc.none", "Nothing to clean: no NVIDIA log files found.", "Нечего чистить: файлов журнала NVIDIA не найдено.");
            A("sc.found", "Found {0} file(s), {1} in total:", "Найдено файлов: {0}, всего {1}:");
            A("cl.confirm", "Delete {0} file(s), {1}?\n\nThe NVIDIA Display Container service will be stopped for a few seconds and started again; the NVIDIA app / Control Panel may close or flicker. Nothing else is touched.", "Удалить файлов: {0}, {1}?\n\nСлужба NVIDIA Display Container на несколько секунд остановится и запустится снова; NVIDIA App / Панель управления могут закрыться или мигнуть. Больше ничего не затрагивается.");
            A("cl.confirm2", "Delete {0} file(s), {1}?\n\nFiles that are in use will be skipped. Nothing else is touched.", "Удалить файлов: {0}, {1}?\n\nЗанятые файлы будут пропущены. Больше ничего не затрагивается.");
            A("cl.none", "Nothing to clean.", "Нечего чистить.");
            A("cl.done", "Cleanup finished: {0} file(s) deleted, {1} freed.", "Очистка завершена: удалено файлов - {0}, освобождено {1}.");
            A("cl.skipped", "{0} file(s) in use were skipped.", "Пропущено занятых файлов: {0}.");
            A("cl.norestart", "The NVIDIA Display Container service did not start again. Restart the PC or start the service \"NVIDIA Display Container LS\" manually.", "Служба NVIDIA Display Container не запустилась снова. Перезагрузите ПК или запустите службу «NVIDIA Display Container LS» вручную.");
            A("act.clean", "Cleaning NVIDIA files", "Очистка файлов NVIDIA");
            A("g.swatch", "Watching", "Наблюдение");
            A("c.swatch", "Watch the SSD writes (rarely, and only for a limited time)", "Следить за записью на SSD (редко и только ограниченное время)");
            A("l.sint", "Check every (minutes):", "Проверять каждые (минут):");
            A("l.sdays", "Stop watching after (days, 0 = never):", "Закончить наблюдение через (суток, 0 = никогда):");
            A("l.swarn", "Warn when an NVIDIA program writes more than (GB per day):", "Предупредить, если программа NVIDIA пишет больше (ГБ в сутки):");
            A("hint.swatch", "Reading these counters never wears an SSD, only writing does. The check is rare, the history GPU Rescue keeps is a few KB a day, and the watch stops by itself. A new watch starts automatically when the graphics driver version changes, so a buggy driver update is caught.", "Чтение этих счётчиков SSD не изнашивает, изнашивает только запись. Проверка редкая, история GPU Rescue занимает несколько КБ в сутки, а наблюдение останавливается само. Новое наблюдение стартует автоматически при смене версии драйвера, так что ошибка в новом драйвере не пройдёт незамеченной.");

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
