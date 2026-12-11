# SETUP — сборка и ручные шаги

## 1. Сборка проекта с нуля

Unity **6000.3.27f1**, модуль Android Build Support (SDK/NDK/OpenJDK).

Меню **Tools → VRRange**:

| Пункт | Что делает |
|---|---|
| **Build Everything (1-6)** | всё ниже по порядку |
| 1. Project Settings | слои (Weapon 6, Magazine 7, Casing 8, Target 9, Player 10, Pouch 11), матрица столкновений, физика 72 Гц; Android: `com.vrrange.aksrange`, IL2CPP, ARM64, Vulkan, ASTC, minSdk 32 (Android 12L — Quest 3 на старых прошивках), targetSdk 34; OpenXR: Single Pass Instanced, фовеация (SRP), импорт XR Interaction Simulator |
| 2. Configs, Hand Poses, VFX | `WeaponConfig`, `AudioConfig`, позы рук, префабы эффектов, процедурные текстуры |
| 3. Audio | синтез заглушек в `Audio/Generated`, раскладка по слотам `AudioConfig`, AudioMixer |
| 4. Prefabs | автомат, магазин, гильза, патрон, дырка, руки, подсумок, мишени, полигон, стол, меню |
| 5. Player Rig | `Prefabs/XR Rig VRRange.prefab` (вариант шаблонного XR Origin) |
| 6. Build Scene | `Scenes/Range.unity` + Build Settings |
| 7. Build APK (Quest 3) | `Builds/AKS-VR-Range.apk` (в корне проекта) |
| Debug → … | рендеры-превью без шлема (`Library/VRRangePreview`), дамп настроек XR |

Без открытого редактора (batchmode):

```
Unity.exe -batchmode -projectPath "<проект>" -buildTarget Android -executeMethod VRRange.EditorTools.BuildAll.Run -quit
Unity.exe -batchmode -projectPath "<проект>" -buildTarget Android -executeMethod VRRange.EditorTools.ApkBuilder.Build
```

Конфиги (`WeaponConfig`, `AudioConfig`, позы) при повторной сборке **не сбрасываются** — правки сохраняются. Префабы, риг и сцена **пересоздаются** — ручные правки в них теряются (меняйте сборщики в `Editor/` или правьте после последней сборки).

## 2. Установка на Quest 3

1. Включить режим разработчика в шлеме (приложение Meta Horizon на телефоне → устройство → Developer Mode).
2. Подключить шлем по USB, разрешить отладку в шлеме.
3. `adb install -r Builds/AKS-VR-Range.apk` (или File → Build Profiles → Android → Build And Run).
4. Приложение в шлеме: Библиотека → «Неизвестные источники» → **AKS VR Range**.

## 3. Проверка без шлема

Play в редакторе на сцене `Range.unity` — автоматически появляется **XR Interaction Simulator** (только в редакторе): управление мышью и клавиатурой, раскладка клавиш показана в панели симулятора в окне Game. Меню — клавиша **M**.

Тесты: Window → General → Test Runner → EditMode (20 тестов логики оружия) и PlayMode (сцена целиком: старт без магазина, 30 выстрелов с магазина, попадания, сброс).

## 4. Подстройка в шлеме (скорее всего понадобится)

Смещения рассчитаны по геометрии без шлема — проверьте и поправьте:

1. **Рука на контроллере** — `Prefabs/XR Rig VRRange.prefab` → `Left/Right Controller` → `Hand Visual L/R` → `HandVisual`:
   `positionOffset` (по умолчанию правая `(0.038, 0.004, 0.004)`, левая `(-0.038, 0.004, 0.004)`) и `rotationOffset` (`(0,0,-90)` / `(0,0,90)`). Цель — свободная рука совпадает с реальной кистью.
   Удобно: Play с шлемом через Quest Link, правка значений в инспекторе на лету, затем перенос в `RigFactory.cs` (или в префаб, если пункт 5 больше не запускаете).
2. **Угол автомата в руке** — `AKS74U_WeaponConfig` → `gripRotationOffset` (например `(-10, 0, 0)` — ствол ниже) и `gripPositionOffset`. Цель — естественный прицел через мушку при обычном хвате.
3. **Подсумок** — `XR Rig VRRange` → `MagazinePouch` → `bodyOffset` (x — влево/вправо, z — вперёд), `beltHeightFactor`.
4. **Позы пальцев** — `ScriptableObjects/HandPoses/*.asset` (0 — прямой палец, 1 — согнут).

## 5. Замена звуков

См. `Audio/SOUNDS_NEEDED.md`. Положите файлы в `Assets/_Project/Audio/<любая папка>` и перетащите в соответствующие слоты `ScriptableObjects/AudioConfig.asset` (2–4 варианта на событие). Пункт меню 3 заменяет только слоты, где лежат сгенерированные заглушки.

## 6. Что настроено под производительность

- URP «Performance» для Android: MSAA 4×, без HDR, без дополнительных источников света, тени только от солнца (2.5 м), SRP Batcher.
- OpenXR: Single Pass Instanced, Vulkan, фиксированная фовеация (SRP) — уровень задаёт `XRPerformanceSettings` (0.6).
- Вспышка выстрела — частицы без источника света (никаких realtime-теней от неё).
- Пулы: гильзы 30, дырки 60, эффекты попаданий, патроны, AudioSource (28), магазины.
- Окружение — статические объекты, коллайдеры мешей — облегчённые копии (только позиции), на оружии — только box/capsule.

Проверить FPS: OVR Metrics Tool (из Meta Quest Store) или `adb logcat -s VrApi`.
