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
Download `release/GPU_Rescue_Setup_1.1.9.exe`, run it, open the tray icon → *Settings* → set the stable driver path → *Save*.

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
Скачайте `release/GPU_Rescue_Setup_1.1.9.exe`, запустите, откройте значок в трее → *Настройки* → укажите путь к стабильному драйверу → *Сохранить*.

### Сборка
```
build.bat        # Windows: .NET Framework csc + Python/Pillow + NSIS
./build.sh       # Linux/macOS: mono-mcs + nsis + python3-pil
```
Исходники в `src/` (C#, WinForms), скрипт установщика `setup.nsi`, генератор иконки `make_icon.py`.
