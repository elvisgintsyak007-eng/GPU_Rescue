# GPU Rescue

🇬🇧 [English](#english) · 🇷🇺 [Русский](#русский)

---

## English

**GPU Rescue** is a small Windows tray tool with global hotkeys for when the graphics card misbehaves:

| Hotkey (default) | Action |
|---|---|
| `Ctrl+Alt+F10` | Restart the graphics driver (no reboot) |
| `Ctrl+Alt+F11` | Force a high-performance power plan, no sleep |
| `Ctrl+Alt+F12` | Both of the above |
| `Ctrl+Alt+F9` | **Roll back to the stable driver** (new in 1.1) |

All hotkeys can be changed in *Settings*. The UI is English / Russian.

### Why it exists: black screen, lost signal (1.0 / 1.1)

The first version was made for one problem: the picture disappears while Windows keeps running. Typical case: the monitor (or Windows) switches the display to power-saving mode, and after that the graphics card does not bring the signal back. The monitor says "No signal" - most often on DisplayPort - while the PC, sound and network still work. In other words the video card loses the link to the monitor: after the low-power state the DisplayPort handshake fails and the picture only returns after a driver restart or a re-plugged cable.

What GPU Rescue does about it:

- **Restarts the graphics driver** (`Ctrl+Alt+F10`) without a reboot - the same idea as the Windows shortcut `Win+Ctrl+Shift+B`. The picture normally comes back within seconds.
- **Keeps the PC out of the power states that cause it** (`Ctrl+Alt+F11`, also applied when the program starts): High / Maximum performance plan; sleep, hibernation, display and disk turn-off disabled; **PCI Express power saving (ASPM / Link State Power Management) disabled** - the setting most often recommended for "no signal after wake"; the PC and the display are kept awake while the program runs.
- **Does not let Windows switch to the Balanced plan by itself.** Drivers, updates, OEM utilities or Windows may silently switch the plan back to Balanced, and the energy-saving behaviour (monitor off, link power saving) returns with it. Every 10 seconds the program checks the active plan; if it was changed, your plan is restored at once and you get a short notice. Switch off with *Watch the power plan* in Settings.
- **Fix everything** (`Ctrl+Alt+F12`) does both.

**Why the program has its own hotkeys instead of `Win+Ctrl+Shift+B`.** That built-in Windows shortcut restarts the graphics driver, but it does not always work, because it needs the **Windows key**, and the Windows key is often switched off:
- keyboard / mouse software can disable it - for example **Razer Synapse** (it gets installed with a Razer mouse too): its *Game Mode* turns the Win key off, and closing Synapse brings it back;
- Windows settings in the registry (Scancode Map, `NoWinKeys`, `DisabledHotkeys`) can do the same;
- a gaming keyboard may have a hardware *Win Lock* switch (Fn+Win, Fn+F6 ...).

GPU Rescue's hotkeys are `Ctrl+Alt+F-keys` - no Win key at all - and the driver is restarted through the Windows device API (SetupAPI), not by pressing keys. Sending `Win+Ctrl+Shift+B` is used only as the very last fallback. The **Win key...** button in Settings looks for registry blocks and removes them (a restart is needed); Synapse's Game Mode has to be switched off in Synapse itself.

What it cannot do: a driver restart only helps when the black screen is caused by the graphics driver. A bad cable, a dead monitor or a driver that has crashed completely will not be fixed (see the table below). If "No signal" keeps coming back on DisplayPort, also try another cable and the DisplayPort deep sleep / DP version setting in the monitor's menu.

### SSD / HDD: watch writes, find the culprit, clean (1.2.0)

Tab **SSD / HDD** shows, for every SSD: used space, wear and the total written (NVMe drives report it), what was written in the last 24 hours / 7 days, and **which programs write the most**. Windows counts the bytes each program has written since it started, so a runaway process shows up at once: e.g. `NVDisplay.Container.exe` - *412 GB in 3 d 4 h, about 129 GB per day*. NVIDIA programs above the limit (default 10 GB/day) are highlighted red and a warning pops up. This is how the NVIDIA 621.14 / 621.24 driver bug (the container rewrites `nvtopps\nct\nvlog.nvlgstg` all the time; fixed in 621.40) looks.

- **Live bar** *NVIDIA programs write: X per day* (a full bar = your limit, default 10 GB/day): green and empty is normal, red means a buggy driver. The tab refreshes itself every 10 s while it is open (reading counters only).
- **Not endless:** one check every 15 minutes for 7 days, then it stops by itself. A new watch starts automatically when the graphics driver version changes. Reading counters never wears an SSD; GPU Rescue's own history is a few KB per day (`ProgramData\GPU Rescue\ssd-history.txt`).
- **Clean...** deletes only the known NVIDIA log files (`nvlog*`, `*.nvlgstg` in `ProgramData\NVIDIA Corporation\nvtopps`), optionally the shader caches. Preview and confirmation first; no Windows files, driver, NVIDIA settings or registry; links/junctions are never followed; files in use are skipped; every deleted file is logged. Optionally the *NVIDIA Display Container LS* service is stopped for a few seconds and started again, so the log is not locked.
- **Hard disks (HDD)** are listed too (space only). Option **Do not let the heads park** (like KeepAliveHD, off by default): a tiny write every few seconds (default 5) to internal hard disks stops the constant clicking. The disk then never spins down; unchecking removes the hidden `.gpurescue-keepalive` file. SSD and USB drives are not touched.
- Needs administrator rights (the program has them). SATA / RAID / USB drives show space and the program list, but not the total written.

### Programs that freeze after a driver restart (1.1.9)

Some programs (3ds Max, Blender, Photoshop...) lose the connection to the graphics driver when it is restarted and then hang for good. In *Settings → Programs* add their `.exe` files. Before every driver restart / full fix / rollback GPU Rescue will, for each running program from the list:

1. send its "Save As" keys (default `Ctrl+Shift+S`, configurable per program) and save a copy of the open document with a prefix, in the same folder (`scene.max` → `_scene.max`);
2. close the program by force.

If the copy cannot be saved the program stays open and you get a warning (option: close it anyway). A not-responding program is closed without saving. Use *Test on selected* to try it on one program.

### Rollback to the stable driver (1.1)

You installed a bad (usually the newest) driver and the picture is broken? Press the rollback hotkey **twice within 6 seconds** and GPU Rescue will:

1. check that your stable driver source exists (nothing is removed before this check passes);
2. write a "rollback pending" flag to the registry;
3. block Windows from installing graphics drivers by itself (Windows Update / device search policies), so it cannot put the latest driver back;
4. remove the current NVIDIA / AMD / Intel display driver from Windows **and** from the DriverStore (`pnputil /delete-driver /uninstall /force`) and clean NVIDIA leftovers;
5. install your stable driver and verify that a vendor driver is present again.

**Pointing to the stable driver.** In *Settings → Stable driver rollback* choose:
- a specific **`.inf`** file – only that driver is installed, other drivers in the same folder are ignored (good for a shared folder with many drivers);
- an **`.exe`** installer – started silently with the arguments you set (NVIDIA: `-s -noreboot -noeula -clean`);
- an unpacked driver **folder** – every `.inf` inside is installed.

**Operation memory.** If the PC restarts in the middle, or the installation fails, the flag stays in the registry. A Scheduled Task running as **SYSTEM at Windows startup** (before sign-in) removes whatever Windows managed to install and installs your stable driver. After 5 failed attempts the pending operation is cancelled (see the log). Optional **DDU-style mode**: remove → reboot → install at startup.

### ✅ When it helps / ❌ when it does not

| Situation | Works? |
|---|---|
| **Black screen**, Windows is running (you hear sounds, the PC responds), hotkeys reachable | ✅ Yes – the hotkey works blind; a short beep = start, two tones = done, low tone = error |
| Artifacts, freezes of the picture, driver crashes / "display driver stopped responding" | ✅ Yes |
| Windows boots, but the newest driver is unwanted | ✅ Yes (also the startup task) |
| **Blue screen (BSOD) / boot loop** – Windows does not reach the desktop | ❌ **No.** The program runs inside Windows. Use Safe Mode or Windows Recovery Environment (and a real DDU there) |
| BSOD that happens only some time after the desktop appears | ⚠️ Only if you manage to press the hotkey before it |

### Limits (please read)
- This is **"DDU-lite"**: it works in normal Windows mode, without Safe Mode and without registry cleaning. It is **not** a replacement for [Display Driver Uninstaller](https://www.wagnardsoft.com/).
- The screen goes dark / flickers for about a minute during the rollback.
- Blocking Windows driver auto-install uses Windows policies; it is usually reliable but not guaranteed against third-party updaters.
- If the stable package itself is broken you end up on "Microsoft Basic Display Adapter" – keep a working driver on disk.
- Requires Windows 10 1607+ / Windows 11, administrator rights. The installer is **not code-signed** (SmartScreen may warn).
- Test first: **Settings → Check (no changes)** shows what would be removed and validates the path.
- Use at your own risk. No warranty.

### Install
Download `release/GPU_Rescue_Setup_1.2.0.exe`, run it, open the tray icon → *Settings* → set the stable driver path → *Save*.

### Build
```
build.bat        # Windows: .NET Framework csc + Python/Pillow + NSIS
./build.sh       # Linux/macOS: mono-mcs + nsis + python3-pil
```
Source is in `src/` (C#, WinForms), installer script `setup.nsi`, icon generator `make_icon.py`.

---

## Русский

**GPU Rescue** – небольшая программа для трея Windows с глобальными горячими клавишами на случай, когда видеокарта ведёт себя плохо:

| Клавиши (по умолчанию) | Действие |
|---|---|
| `Ctrl+Alt+F10` | Перезапуск драйвера видеокарты (без перезагрузки) |
| `Ctrl+Alt+F11` | Принудительно высокая производительность, без сна |
| `Ctrl+Alt+F12` | Оба действия сразу |
| `Ctrl+Alt+F9` | **Откат на стабильный драйвер** (новое в 1.1) |

Клавиши меняются в *Настройках*. Интерфейс на русском и английском.

### Зачем это нужно: чёрный экран, потеря сигнала (1.0 / 1.1)

Первая версия делалась под одну проблему: картинка пропадает, а Windows продолжает работать. Типичный случай: монитор (или Windows) переводит дисплей в энергосберегающий режим, и после этого видеокарта не возвращает сигнал. Монитор пишет «Нет сигнала» - чаще всего на DisplayPort - а компьютер, звук и сеть работают. Иначе говоря, видеокарта теряет связь с монитором: после режима пониженного питания «рукопожатие» DisplayPort не проходит, и картинка возвращается только после перезапуска драйвера или переткнутого кабеля.

Что с этим делает GPU Rescue:

- **Перезапускает драйвер видеокарты** (`Ctrl+Alt+F10`) без перезагрузки - та же идея, что у сочетания Windows `Win+Ctrl+Shift+B`. Картинка обычно возвращается за несколько секунд.
- **Не пускает ПК в режимы питания, из-за которых это случается** (`Ctrl+Alt+F11`, применяется и при запуске программы): план «Высокая / Максимальная производительность»; отключены сон, гибернация, выключение экрана и дисков; **отключено энергосбережение PCI Express (ASPM / Link State Power Management)** - самая частая рекомендация при «нет сигнала после пробуждения»; пока программа работает, ПК и экран не засыпают.
- **Не даёт Windows самовольно переключиться на план «Сбалансированный».** Драйверы, обновления, утилиты производителя или сама Windows иногда тихо возвращают «Сбалансированный», а вместе с ним возвращается и энергосбережение (выключение монитора, экономия питания шины). Раз в 10 секунд программа проверяет активный план; если его сменили - сразу возвращает ваш и коротко сообщает об этом. Отключается галочкой *Следить за планом питания* в настройках.
- **Исправить всё сразу** (`Ctrl+Alt+F12`) делает и то, и другое.

**Почему у программы свои горячие клавиши, а не `Win+Ctrl+Shift+B`.** Это встроенное сочетание Windows перезапускает драйвер видеокарты, но работает не всегда: ему нужна **клавиша Win**, а она часто отключена:
- программа для клавиатуры или мыши может её отключать - например **Razer Synapse** (он ставится и вместе с мышью Razer): его *игровой режим* выключает Win, а если закрыть Synapse, клавиша возвращается;
- настройки Windows в реестре (Scancode Map, `NoWinKeys`, `DisabledHotkeys`) делают то же самое;
- на игровой клавиатуре может быть аппаратный переключатель *Win Lock* (Fn+Win, Fn+F6 ...).

Горячие клавиши GPU Rescue - `Ctrl+Alt+F-клавиши`, без Win вообще, а драйвер перезапускается через системный интерфейс устройств (SetupAPI), а не нажатием клавиш. Отправка `Win+Ctrl+Shift+B` используется только как самый последний запасной вариант. Кнопка **Клавиша Win...** в настройках ищет блокировки в реестре и убирает их (нужна перезагрузка); игровой режим Synapse нужно выключить в самом Synapse.

Чего программа не умеет: перезапуск драйвера помогает, только если чёрный экран вызван драйвером видеокарты. Плохой кабель, неисправный монитор или полностью упавший драйвер так не лечатся (см. таблицу ниже). Если «Нет сигнала» на DisplayPort возвращается снова и снова, попробуйте ещё другой кабель и настройку DisplayPort deep sleep / версии DP в меню монитора.

### SSD / HDD: наблюдение за записью, виновник, очистка (1.2.0)

Вкладка **SSD / HDD** показывает по каждому SSD: занятое место, износ и общий объём записи (это сообщают NVMe-диски), сколько записано за 24 часа / 7 суток, и **какие программы пишут больше всех**. Windows считает байты, записанные каждой программой с её запуска, поэтому «взбесившийся» процесс виден сразу: например `NVDisplay.Container.exe` - *412 ГБ за 3 сут 4 ч, около 129 ГБ в сутки*. Программы NVIDIA выше предела (по умолчанию 10 ГБ/сутки) подсвечиваются красным и появляется предупреждение. Так выглядит ошибка драйвера NVIDIA 621.14 / 621.24 (контейнер постоянно перезаписывает `nvtopps\nct\nvlog.nvlgstg`; исправлено в 621.40).

- **Живая шкала** *Программы NVIDIA пишут: X в сутки* (полная шкала = ваш предел, по умолчанию 10 ГБ/сутки): зелёная и пустая - норма, красная - драйвер глючит. Пока вкладка открыта, она обновляется сама раз в 10 с (только чтение счётчиков).
- **Не бесконечно:** проверка раз в 15 минут в течение 7 суток, потом наблюдение останавливается само. При смене версии драйвера видеокарты новое наблюдение стартует автоматически. Чтение счётчиков SSD не изнашивает; собственная история GPU Rescue - несколько КБ в сутки (`ProgramData\GPU Rescue\ssd-history.txt`).
- **Очистить...** удаляет только известные файлы журнала NVIDIA (`nvlog*`, `*.nvlgstg` в `ProgramData\NVIDIA Corporation\nvtopps`), по желанию кэши шейдеров. Сначала предпросмотр и подтверждение; файлы Windows, драйвер, настройки NVIDIA и реестр не затрагиваются; по ссылкам и junction не ходим; занятые файлы пропускаются; каждый удалённый файл пишется в журнал. По желанию служба *NVIDIA Display Container LS* на несколько секунд останавливается и снова запускается, чтобы журнал не был занят.
- **Жёсткие диски (HDD)** тоже в списке (только место). Опция **Не давать головкам парковаться** (как KeepAliveHD, по умолчанию выключена): крошечная запись раз в несколько секунд (по умолчанию 5) на внутренние жёсткие диски убирает постоянные щелчки. Диск при этом не останавливает вращение; если снять галочку, скрытый файл `.gpurescue-keepalive` удаляется. SSD и USB-диски не затрагиваются.
- Нужны права администратора (у программы они есть). У SATA / RAID / USB-дисков видны место и список программ, но не общий объём записи.

### Программы, которые зависают после перезапуска драйвера (1.1.9)

Некоторые программы (3ds Max, Blender, Photoshop...) теряют связь с видеодрайвером при его перезапуске и зависают насовсем. В *Настройки → Программы* добавьте их `.exe`. Перед каждым перезапуском драйвера, «Исправить всё сразу» или откатом GPU Rescue для каждой запущенной программы из списка:

1. нажмёт её клавиши «Сохранить как» (по умолчанию `Ctrl+Shift+S`, настраиваются для каждой программы) и сохранит копию открытого документа с префиксом в ту же папку (`scene.max` → `_scene.max`);
2. принудительно закроет программу.

Если копию сохранить не удалось, программа остаётся открытой и показывается предупреждение (можно включить «закрывать всё равно»). Не отвечающая программа закрывается без сохранения. Кнопка «Проверить на выбранной» - проверка на одной программе.

### Откат на стабильный драйвер (1.1)

Поставили плохой (обычно самый свежий) драйвер, и картинка сломалась? Нажмите клавишу отката **дважды в течение 6 секунд**, и GPU Rescue:

1. проверит, что источник стабильного драйвера существует (пока проверка не пройдена, ничего не удаляется);
2. запишет в реестр флаг «откат не завершён»;
3. запретит Windows самой ставить драйверы видеокарты (политики Центра обновления и поиска драйверов), чтобы она не вернула «самый свежий»;
4. удалит текущий драйвер NVIDIA / AMD / Intel из Windows **и** из хранилища драйверов (`pnputil /delete-driver /uninstall /force`), уберёт остатки NVIDIA;
5. установит ваш стабильный драйвер и проверит, что драйвер производителя снова на месте.

**Как указать стабильный драйвер.** *Настройки → Откат на стабильный драйвер*:
- конкретный файл **`.inf`** – ставится только он, остальные драйверы в той же папке игнорируются (удобно для общей папки с кучей драйверов);
- установщик **`.exe`** – запускается тихо с вашими параметрами (NVIDIA: `-s -noreboot -noeula -clean`);
- **папка** с распакованным драйвером – ставятся все `.inf` внутри.

**Память операции.** Если ПК перезагрузится посередине или установка сорвётся, флаг остаётся в реестре. Задача планировщика от имени **SYSTEM при старте Windows** (до входа в систему) удалит всё, что Windows успела поставить сама, и установит ваш стабильный драйвер. После 5 неудачных попыток операция отменяется (см. журнал). Есть **режим как в DDU**: удалить → перезагрузка → установка при старте.

### ✅ Когда помогает / ❌ когда нет

| Ситуация | Работает? |
|---|---|
| **Чёрный экран**, но Windows работает (слышны звуки, ПК реагирует) | ✅ Да – хоткей работает вслепую; короткий писк = старт, два тона = готово, низкий тон = ошибка |
| Артефакты, зависание картинки, сбои драйвера / «драйвер дисплея перестал отвечать» | ✅ Да |
| Windows загружается, но свежий драйвер не нужен | ✅ Да (в том числе задача при старте) |
| **Синий экран (BSOD) / бесконечная перезагрузка** – Windows не доходит до рабочего стола | ❌ **Нет.** Программа работает внутри Windows. Нужны Safe Mode или среда восстановления (и настоящий DDU там) |
| Синий экран, который случается через какое-то время после появления рабочего стола | ⚠️ Только если успеете нажать хоткей раньше |

### Ограничения (прочитайте)
- Это **«DDU-lite»**: работает в обычном режиме Windows, без Safe Mode и без чистки реестра. Это **не замена** [Display Driver Uninstaller](https://www.wagnardsoft.com/).
- Во время отката экран гаснет или мигает примерно на минуту.
- Запрет автоустановки драйверов сделан политиками Windows; обычно он надёжен, но от сторонних апдейтеров не гарантирует.
- Если сам пакет стабильного драйвера повреждён, останется «Базовый видеоадаптер (Майкрософт)» – держите рабочий драйвер на диске.
- Нужна Windows 10 1607+ / Windows 11 и права администратора. Установщик **не подписан** (SmartScreen может предупредить).
- Сначала проверьте: **Настройки → Проверить (без изменений)** покажет, что будет удалено, и проверит путь.
- Используйте на свой риск, без гарантий.

### Установка
Скачайте `release/GPU_Rescue_Setup_1.2.0.exe`, запустите, откройте значок в трее → *Настройки* → укажите путь к стабильному драйверу → *Сохранить*.

### Сборка
```
build.bat        # Windows: .NET Framework csc + Python/Pillow + NSIS
./build.sh       # Linux/macOS: mono-mcs + nsis + python3-pil
```
Исходники в `src/` (C#, WinForms), скрипт установщика `setup.nsi`, генератор иконки `make_icon.py`.
