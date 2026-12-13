# PICO Body Tracking Motion Capture

Записывайте движения на **PICO 4** с двумя **PICO Motion Trackers** и переносите их в Unity как обычные клипы `.anim`. Во время записи шлем работает автономно. Компьютер понадобится для установки APK, переноса файлов и импорта в Unity.

**[Скачать последний релиз](https://github.com/GrDanilo/Pico-Body-Tracking-Motion-Capture/releases/latest)** · **[Открыть подробную инструкцию](README_MOCAP.md)**

## Что скачать

| Файл | Назначение |
| --- | --- |
| [PicoMocap.apk](https://github.com/GrDanilo/Pico-Body-Tracking-Motion-Capture/releases/latest/download/PicoMocap.apk) | Приложение для шлема PICO 4 |
| [PicoMocapImporter.zip](https://github.com/GrDanilo/Pico-Body-Tracking-Motion-Capture/releases/latest/download/PicoMocapImporter.zip) | Инструмент для Unity Editor без зависимости от PICO SDK |
| [README_MOCAP.md](README_MOCAP.md) | Установка, калибровка, запись, импорт и ограничения |

## От первого дубля до Animator

1. Установите APK через USB командой `adb install -r PicoMocap.apk`. Подключите трекеры в PICO Motion Tracker, закрепите их на лодыжках и пройдите калибровку. Проверьте движения аватара в зеркале.
2. На панели **Motion Capture** введите имя и выберите 30 или 60 FPS. По умолчанию используется 60 FPS. Когда **Body Tracking** покажет **Ready**, нажмите **Start Recording**. До начала записи будет три секунды.
3. Нажмите **Stop Recording** и дождитесь **Saved**. Подключите шлем к компьютеру и скопируйте записи.

   ```sh
   adb pull /sdcard/Android/data/com.pico.BodyTrackingDemo/files/PicoMocap ./PicoMocap
   ```

4. В другом Unity-проекте перенесите папку `Assets/Mocap` из ZIP в `Assets`. В этом проекте импортёр уже установлен.
5. Откройте **Tools → Motion Capture → Import Recording**, выберите файл `.pmocap` и корневой объект персонажа с Animator. Нажмите **Save Animation Clip** и перетащите полученный `.anim` в Animator Controller.

## Что сохраняется

Приложение записывает итоговую позу аватара в конце кадра, включая перемещение и вращение корня, таз, позвоночник, голову, руки, ноги, стопы и пальцы. Формат `.pmocap` хранит исходную иерархию и кватернионы Unity. Отсчёты интерполируются на равномерную временную сетку и записываются на диск по мере поступления.

- **Generic** сохраняет локальные движения костей и требует совпадающей иерархии исходной модели ClothRun_175.
- **Humanoid** переносит движение на другие модели через мышцы Unity и Root Motion. Для анимации пальцев назначьте соответствующие кости в настройках Avatar.

**Пальцы.** Индикаторы L и R показывают источник данных для каждой руки. В режиме **Optical** приложение использует отслеживаемые точки кисти. В режиме **Controller estimate** сгибание пальцев рассчитывается по триггеру, grip и касаниям кнопок и стика. Это приблизительная поза. Доступность одновременного оптического отслеживания кистей и тела зависит от прошивки и режима ввода.

## Сборка из исходников

Проект основан на [PICO Body Tracking Demo](https://github.com/picoxr/Pico-Body-Tracking-Demo). В форке сохранены калибровка, аватар и зеркало, а вместо меню игры на плитках открывается панель записи.

Используйте Git LFS, Unity **2022.3.50f1** с Android Build Support и встроенный пакет PICO Integration **3.0.4**. Сцена для сборки — `Assets/Scenes/BodyTracking.unity`. Подробности приведены в [руководстве](README_MOCAP.md).

[Лицензия проекта](LICENSE)
