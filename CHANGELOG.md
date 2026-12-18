# Changelog

## 1.1.9
**EN**
- New tab **Programs**: add the programs that freeze after the graphics driver is restarted (3ds Max, Blender, Photoshop...) with **+ Add .exe…** or **+ From running…**. Before a driver restart, "Fix everything" or a rollback, every running program from the list is closed by force.
- If you are working in such a program, a copy of the open document is saved first: GPU Rescue presses the program's "Save As" keys (default Ctrl+Shift+S, configurable per program), types the name with a prefix (`_` by default: `scene.max` -> `_scene.max`) and confirms, so the copy lands in the same folder as the original. An existing copy with that name is replaced.
- If the copy could not be saved, the program is left open and a warning is shown (option: close it anyway). A program that does not respond is closed without saving.
- "Test on selected" button runs the same sequence for one program. Everything is written to the log.

**RU**
- Новая вкладка **Программы**: добавьте программы, которые зависают после перезапуска видеодрайвера (3ds Max, Blender, Photoshop...) кнопками **+ Добавить .exe…** или **+ Из запущенных…**. Перед перезапуском драйвера, «Исправить всё сразу» или откатом каждая запущенная программа из списка принудительно закрывается.
- Если вы работаете в такой программе, сначала сохраняется копия открытого документа: GPU Rescue нажимает клавиши «Сохранить как» этой программы (по умолчанию Ctrl+Shift+S, настраивается для каждой), вписывает имя с префиксом (по умолчанию `_`: `scene.max` -> `_scene.max`) и подтверждает - копия оказывается в той же папке, что и оригинал. Прежняя копия с таким именем заменяется.
- Если копию сохранить не удалось, программа остаётся открытой и показывается предупреждение (можно включить «закрывать всё равно»). Зависшая программа закрывается без сохранения.
- Кнопка «Проверить на выбранной» выполняет всё то же для одной программы. Всё пишется в журнал.

## 1.1.8
**EN**
- Fix: the program could disappear from the tray after "Test: driver" / the driver restart hotkey. NVML (GPU monitoring) is now closed and unloaded before the driver is restarted or rolled back, and loaded again afterwards, so stale handles can no longer crash the process.
- New: a hidden watchdog process restarts GPU Rescue if it ever stops unexpectedly (not via Exit). The tray icon is also re-added after every action.
- The log now records why the program exited.

**RU**
- Исправлено: после «Тест: драйвер» / хоткея перезапуска драйвера программа могла пропасть из трея. Перед перезапуском или откатом драйвера NVML (мониторинг GPU) закрывается и выгружается, после - загружается заново, поэтому устаревшие хэндлы больше не могут уронить процесс.
- Новое: скрытый процесс-сторож перезапускает GPU Rescue, если она вдруг закрылась не через «Выход». Значок в трее также восстанавливается после каждого действия.
- В журнал пишется причина закрытия программы.

## 1.1.7
**EN**
- Settings window uses a warm beige background (white input fields).

**RU**
- Окно настроек в тёплом бежевом цвете (поля ввода белые).

## 1.1.6
**EN**
- Removed the "Mark current driver as stable" button: the stable driver is the one you specify (file, installer or folder). Its version (e.g. 552.22) and type are now read from that file name / .inf and shown next to the current driver.

**RU**
- Убрана кнопка «Считать текущий драйвер стабильным»: стабильный драйвер - тот, который вы указали (файл, установщик или папка). Его версия (например 552.22) и тип теперь определяются по имени файла / .inf и показываются рядом с текущим драйвером.

## 1.1.5
**EN**
- Fix: the Settings window did not open on Windows ("Method not found: String.Split"). The build now targets the .NET Framework 4.8 API, so Linux-only methods are no longer picked.

**RU**
- Исправлено: окно настроек не открывалось на Windows («Метод не найден: String.Split»). Сборка теперь идёт против API .NET Framework 4.8, методы, которых нет в Windows, больше не подставляются.

## 1.1.4
**EN**
- Starting the program by hand now opens the Settings window right away (before, only a tray icon appeared, often hidden in the Windows 11 overflow).
- If the window cannot be opened, an error message with the log path is shown instead of nothing; the version check between copies is more reliable.

**RU**
- При ручном запуске сразу открывается окно настроек (раньше появлялся только значок в трее, часто спрятанный в Windows 11).
- Если окно не открылось, показывается сообщение об ошибке с путём к журналу, а не пустота; проверка версий между копиями стала надёжнее.

## 1.1.3
**EN**
- Update fix: the installer makes sure the old GpuRescue.exe is closed and replaced (and tells you if it can't); a newly started copy closes a running copy of a different version instead of just showing its window.
- The Settings window title shows the version.

**RU**
- Исправление обновления: установщик проверяет, что старый GpuRescue.exe закрыт и заменён (и сообщает, если не вышло); новая копия сама закрывает запущенную копию другой версии, а не просто показывает её окно.
- В заголовке окна настроек показана версия.

## 1.1.2
**EN**
- Driver version is shown the way NVIDIA writes it (610.74) instead of the Windows number (32.0.16.1074).
- Driver type (Game Ready / Studio): NVIDIA gives no public way to read it, so choose it once in Settings (remembered until the version changes); filled in automatically after a rollback from an NVIDIA installer file.

**RU**
- Версия драйвера показывается как у NVIDIA (610.74), а не номером Windows (32.0.16.1074).
- Тип драйвера (Game Ready / Studio): NVIDIA не даёт публичного способа его прочитать, поэтому его нужно один раз выбрать в настройках (помнится до смены версии); после отката из установщика NVIDIA заполняется автоматически.

## 1.1.1
**EN**
- Settings window is narrower, all tabs share one width, long texts wrap; only the height is resizable.
- The General section moved to the first tab (now "Main"), next to the hotkeys.
- Better layout on high-DPI screens.

**RU**
- Окно настроек стало уже, все вкладки одной ширины, длинные тексты переносятся; меняется только высота.
- Раздел «Общее» перенесён на первую вкладку (теперь «Главная»), под горячие клавиши.
- Исправлена разметка при увеличенном масштабе экрана.

## 1.1.0
**EN**
- New: one-hotkey rollback to a stable graphics driver (default `Ctrl+Alt+F9`, press twice within 6 s to confirm).
- Removes the current NVIDIA / AMD / Intel display driver from Windows and the DriverStore (`pnputil /delete-driver /uninstall /force`), cleans NVIDIA leftovers, installs the stable driver.
- Stable driver can be a specific `.inf`, an `.exe` installer (silent), or an unpacked folder.
- Blocks Windows from installing graphics drivers by itself (Windows Update / device search policies); restored on uninstall.
- Operation memory: a "rollback pending" flag in the registry + a boot-time Scheduled Task (SYSTEM) finishes an interrupted rollback before sign-in.
- Optional DDU-style mode: remove → reboot → install at startup.
- Driver version watcher with notification, "Check (no changes)" dry run, "Mark current as stable".
- Settings window reorganised into tabs (Hotkeys / Stable driver / Driver and power / General); resizable, never taller than the screen, tab content scrolls.
- Language switches instantly when selected in Settings (no Save needed); English is the default.

**RU**
- Новое: откат на стабильный драйвер видеокарты по одной горячей клавише (по умолчанию `Ctrl+Alt+F9`, подтверждение двойным нажатием за 6 с).
- Удаляет текущий драйвер NVIDIA / AMD / Intel из Windows и DriverStore, чистит остатки NVIDIA, ставит стабильный.
- Стабильный драйвер: конкретный `.inf`, установщик `.exe` (тихо) или папка с распакованным драйвером.
- Запрет Windows самой ставить драйверы видеокарты (политики Центра обновления и поиска драйверов); при удалении программы возвращается.
- Память операции: флаг «откат не завершён» в реестре + задача планировщика при загрузке (SYSTEM) доводит прерванный откат до конца ещё до входа в систему.
- Режим как в DDU: удалить → перезагрузка → установка при старте.
- Слежение за версией драйвера, проверка без изменений, «считать текущий драйвер стабильным».
- Окно настроек разбито на вкладки (Горячие клавиши / Стабильный драйвер / Драйвер и питание / Общее); размер меняется, окно не выше экрана, содержимое вкладок прокручивается.
- Язык переключается мгновенно при выборе в настройках (без «Сохранить»); по умолчанию английский.

## 1.0
Base version: driver restart, power plan control, GPU monitor, tray, EN/RU UI.
