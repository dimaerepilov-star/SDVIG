# Сторонние материалы «Сдвиг. Двор 17»

## Модели 1.9.3

В каталоге десять отдельных силуэтов. Для семи моделей новая геометрия описана в `Tools/Yard/short_styles.mjs`, `compact_styles.mjs`, `industrial_style.mjs` и `long_styles.mjs`. Объёмные контуры со скосами создаёт `style_geometry.mjs`. Сохранены две исходные модели «Каскад» и «Шторм». Часть декоративных деталей используется в нескольких моделях.

Сборка игровых ресурсов из корня проекта выполняется командой `node Tools/Yard/export_campaign.mjs`. Геометрия создана для игры без импорта моделей из сторонних игр.

## Шаги и предметы в бете 1.9.2

В папке `Assets/Sdvig/Resources/Foley` находятся 69 производных монофайлов WAV, 48 кГц. Для шагов, перемещения предметов и посадки груза исходные записи нарезаны, отфильтрованы, наложены друг на друга, изменены по скорости и громкости. Подготовка выполняется в Blender скриптом `Tools/Yard/prepare_foley.py`. Авторские права на исходные записи сохраняются за их авторами.

Записи по [Creative Commons Attribution 3.0](https://creativecommons.org/licenses/by/3.0/) приведены ниже.

- congusbongus, [Footsteps on different surfaces](https://opengameart.org/content/footsteps-on-different-surfaces). Взяты дорожки swuing [footstep-concrete](https://freesound.org/people/swuing/sounds/38873/) и [footstep-grass](https://freesound.org/people/swuing/sounds/38874/), Eelke [fboots on aluminum ladder 01](https://freesound.org/people/Eelke/sounds/462598/). Запись гравия из этого сборника указана отдельно ниже.
- artisticdude, [Inventory Sound Effects](https://opengameart.org/content/inventory-sound-effects). Выбрана лицензия CC BY 3.0.
- Iwan ‘qubodup’ Gabovitch, [Item Handling](https://opengameart.org/content/item-handling), [исходная запись автора](https://freesound.org/people/qubodup/sounds/191575/).

Записи по [Creative Commons Zero 1.0](https://creativecommons.org/publicdomain/zero/1.0/) также вошли в микс.

- Ali_6868, [Gravel Footsteps](https://freesound.org/people/Ali_6868/packs/21608/) из сборника congusbongus.
- Fantozzi, [Fantozzi’s Footsteps](https://opengameart.org/content/fantozzis-footsteps-grasssand-stone), песок и камень.
- GboxMikeFozzy, [Footsteps](https://opengameart.org/content/footsteps-0).
- Thimras, [Metal Footsteps on Concrete](https://opengameart.org/content/metal-footsteps-on-concrete).

Парашют, стропы и контейнер созданы в проекте с помощью `SectorAirdrop.cs` и материалов двора.

## Материалы беты 1.9.1

Дополнительную экипировку подготовили на скелете рабочего в Blender с помощью `Tools/Yard/kit_skin.py` и `Tools/Yard/outerwear.py`. Исходные персонажи и условия использования перечислены ниже. Значки находок, объекты новых районов, анимация образца в мастерской и эффекты мишеней созданы в проекте.

Звуки «Каскада М», перезарядки и мишеней синтезированы в `Tools/Yard/range_audio.mjs` без сторонних записей. Файлы в `Assets/Sdvig/Art/Resources/Range` включают `First.wav`, `Next.wav`, `Next2.wav`, `Next3.wav`, `Rustle.wav`, `Open.wav`, `Close.wav`, `Settle.wav` и `Board.wav`. Движение рук и предметов задают `ReloadMotion.cs` и `SectorActivity.cs` на скелете рабочего. Ритм и компоновку оценивали по [демонстрации игровой анимации Ranlee Kunkel](https://ranleekunkelartist.artstation.com/projects/ZeZVVG).

## Дополнения к 1.9.2

Для девяти дополнительных игровых моделей подготовлено по четыре оригинальных синтетических звука. Команда `node Tools/Yard/range_audio.mjs --catalog` из корня проекта записывает их в `Assets/Sdvig/Art/Resources/Range`. В помещении клиент добавляет короткое отражение. Файлы из архива ModernWarfare2019 в сборку не входят.

Двенадцать коротких реплик патруля в `Assets/Sdvig/Resources/PatrolVoice` озвучены локальным синтезатором речи Microsoft Irina Desktop. В игре это тестовая озвучка с субтитрами. Новые варианты внешнего вида, окраски главарей и потёртости подготовлены в `Tools/Yard/export_campaign.mjs` на основе четырёх исходных силуэтов проекта.

### Локальные звуки десяти игровых моделей

В редакторе каталог `UnityYard/LocalAudio` находится вне Assets. В локальной копии игры `LocalAudio` лежит рядом с EXE. Внутри у каждой модели своя папка с именем из игрового каталога (`shift`, `victoria`, `compact`, `forsa`, `ks-k`, `ks-m`, `granit`, `rubezh`, `ks-d`, `promyslovik`). Локальные записи из предоставленного архива не входят в Git и распространяемую сборку.

Для каждой модели нужны 13 отдельных WAV варианта C и второго прослушивания. Четыре варианта выстрела (`First`, `Next`, `Next2`, `Next3`), гильзы для трёх поверхностей (`Concrete`, `Metal`, `Earth`) и шесть звуков анимации (`Cloth`, `Out`, `Rustle`, `In`, `Draw`, `Snap`). Формат файлов — стерео PCM16, 48 кГц, стандартный заголовок 44 байта, длина до двух секунд. Игра проверяет каждый набор при запуске. Если файлов не хватает, только эта модель использует встроенные звуки. Два встроенных акцента «Смены» можно воссоздать командой `node Tools/Yard/range_audio.mjs --shift-foley`.

## Материалы кампании 1.0 Alpha

Новые движения созданы на общем скелете рабочего и мастера. Скрипт `Tools/Yard/locomotion.py` запекает в Blender прыжок и приземление, приседание, переход через колени на предплечья, подъём, тихую ходьбу и ползание. Скрипт `Tools/Yard/field_kit.py` готовит снаряжение на том же скелете. Оба используют подготовленную рабочую сцену `.local/yard-art/Worker.blend`. Для запуска игры эти исходники не нужны.

Аккумулятор, фильтр, уплотнения, их значки, оборудование цехов, дождь и звуки погоды сделаны в проекте. Сторонние сервисы и VPN не включены в архив.

## Материалы кампании 0.7

Модели из собственного браузерного клиента и его игровые звуки подготовлены скриптами `Tools/Yard/export_campaign.mjs` и `Tools/Yard/export_audio.mjs`. Таблица форм, палитра и WAV входят в проект. Для повторной генерации выполните из корня проекта

```powershell
dotnet run --project Tests/Sdvig.Tests.csproj -c Release -- --campaign-art .local/yard-check/campaign-art.json
node Tools/Yard/export_campaign.mjs
node Tools/Yard/export_audio.mjs
```

## PolyMolly

Модели [рабочего](https://polymolly.dev/characters/construction-worker) и [мастера участка](https://polymolly.dev/characters/site-foreman-f) и анимации рабочего используются в составе игры по [PolyMolly Free License 1.2](https://polymolly.dev/license). Обе модели подогнаны под общую спецодежду и скелет. Для камеры от первого лица подготовлены рукава, перчатки и отдельные движения рук. Исходные модели отдельно не распространяются.

Фасады, навес склада 05, зона приёмки, металлический ящик с подвижной крышкой, лампы, моток провода и болты смоделированы для проекта в Blender. Для осмотра ящика подготовлены отдельная анимация правой руки и переключаемый рукав на том же скелете.

Пульт КПП, роликовый конвейер с тремя номерами, сигнальная лампа и посылка сделаны в Blender специально для версии 0.6. Исходный сценарий лежит в `Tools/Yard/sorting.py`. Эффекты роликов, замка, шагов и гул цеха синтезированы в проекте. Схема двора строится из геометрии уровня.

## Quaternius

Рюкзак [Backpack](https://poly.pizza/m/vF7TuXCPDH) из [Survival Pack](https://quaternius.com/packs/survival.html) используется по [CC0](https://creativecommons.org/publicdomain/zero/1.0/). Для рабочего изменены размер и расцветка, заменены лямки, добавлены светоотражающие вставки и привязка к скелету.

## Poly Haven

Материалы, небо и объекты предоставлены Poly Haven по CC0. Powered by Poly Haven. [Лицензия](https://polyhaven.com/license), [Poly Haven API](https://polyhaven.com/our-api).

- Кирпич, бетон и асфальт. [Red Brick 03](https://polyhaven.com/a/red_brick_03), [Dirty Concrete](https://polyhaven.com/a/dirty_concrete), [Worn Asphalt](https://polyhaven.com/a/worn_asphalt).
- Трава и промышленная стена. [Sparse Grass](https://polyhaven.com/a/sparse_grass), [Factory Wall](https://polyhaven.com/a/factory_wall), [Grass Bermuda 01](https://polyhaven.com/a/grass_bermuda_01).
- Небо. [Kloofendal 38d Partly Cloudy (Pure Sky)](https://polyhaven.com/a/kloofendal_38d_partly_cloudy_puresky).
- Ящик, бочка и дерево. [Plastic Crate 02](https://polyhaven.com/a/plastic_crate_02), [Barrel 03](https://polyhaven.com/a/barrel_03), [Tree Small 02](https://polyhaven.com/a/tree_small_02).

## Kenney

Грузовик и фургон из [Car Kit](https://kenney.nl/assets/car-kit) использованы по лицензии [CC0](https://creativecommons.org/publicdomain/zero/1.0/).

## Russo One

Шрифт Russo One от Jovanny Lemonad распространяется по SIL Open Font License 1.1. Текст лицензии находится в файле `RussoOne-LICENSE.txt` рядом с игрой. [Russo One в Google Fonts](https://fonts.google.com/specimen/Russo+One).
