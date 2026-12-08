# Контекст проекта для Claude

Этот файл читает Claude в каждой новой сессии с этим репозиторием. Здесь собрано то, что выяснили, пока писали мод: как устроен мод, что мы знаем о коде игры и какие ошибки уже были.

## Что это

BepInEx-мод «Hunter's Grace» (раньше «No Damage After Sprint Attack») для Hollow Knight: Silksong. GUID `silksong.huntersgrace`, сборка, пространство имён и папка мода `HuntersGrace`, конфиг `BepInEx\config\silksong.huntersgrace.cfg`. Под старым названием вышла версия 2.0.1 (внутренние имена `local.silksong.nodashattackdamage` и `SilksongNoDashAttackDamage`), под новым нумерация начата заново с 1.0.0. Тестовые сборки между ними нумеровались 2.1–3.0, в старых логах они встречаются. Неуязвимость (i-frames) даёт атака гвоздём со спринта, попавшая по врагу (блок врага тоже считается): 1,5 с. Бросок иглы (гарпун, автомат `Harpoon Dash`) тоже давал окно в 1.0.0, но в 1.1.0 убран по отзыву игрока (см. `docs/DESIGN.md`).

После окна кулдаун 1,25 с, лечение (Bind) прерывает окно, ловушки и мороз не блокируются. Когда кулдаун прошёл, играет эффект готовности и звук.

Над Hornet во время неуязвимости висит светящийся значок (`indicator_frame.png`, `indicator_glow.png`, рисунок автора мода).

Автор мода пишет на русском и формулирует задачи, код пишет Claude. Отвечать на русском.

## Другие документы

- `docs/DESIGN.md`: баланс, принципы, история дизайнерских решений, открытые вопросы и идеи. Перед изменением поведения или внешнего вида сверяться с ним.
- `docs/BUILD.md`: как автор собирает мод у себя на компьютере (для правок без чата). После сборки `HuntersGrace.csproj` сам копирует DLL в `BepInEx\plugins\HuntersGrace`, если папка есть.
- `CHANGELOG.md`: что изменилось в каждой версии, для игроков, без кода (русский и английский). Заметные игроку изменения сразу записывать в раздел «Следующая версия». Промежуточные тестовые сборки отдельно не перечислять. При релизе раздел получает номер версии.

## Ветки

- `main`: стабильные версии, только проверенное в игре.
- `experiments`: эксперименты. Удачное переносится в `main`.

## Сборка

- `net472`, BepInEx 5.4.23, HarmonyX, Unity 6000.0.50 (Mono).
- Нужны DLL игры и BepInEx, в репозитории их нет и быть не должно (чужой код):
  - из `Hollow Knight Silksong_Data\Managed\`: `Assembly-CSharp.dll`, `UnityEngine.dll`, `UnityEngine.CoreModule.dll`, `UnityEngine.IMGUIModule.dll`;
  - из `BepInEx\core\`: `BepInEx.dll`, `0Harmony.dll`.
- Если файлов в сессии нет, попросить автора прислать их. Затем разложить так же, как в игре (`<папка>/BepInEx/core`, `<папка>/Hollow Knight Silksong_Data/Managed`) и собрать:
  `dotnet build -c Release -p:SilksongDir=<папка>`
- .NET SDK ставится через `apt-get install dotnet-sdk-8.0`.
- Модули Unity 6 вроде `ImageConversionModule` собраны под netstandard 2.1 и не подключаются к net472 (ошибка CS1705). Такие API вызываются через reflection.
- Типы из модулей, которых нет в csproj (например, `Collider2D` из Physics2DModule), напрямую не использовать: проверять по имени типа.

## Как устроен мод (`Plugin.cs`)

- `SprintAttackPatches`: атака со спринта узнаётся по `IncrementAttackCounter` без `DoAttack` перед ним, пока `cState.isSprinting` (или в пределах `SprintGrace`). Затем мод ждёт `HealthManager.Hit` с типом атаки `Nail` в течение `HitWindow`.
- `Plugin.OpenWindowFor(seconds, reason)`: открывает окно неуязвимости. Более длинное активное окно не укорачивается.
- `HeroControllerTakeDamagePatch`: блокирует обычный урон в окне.
- `HealthGuard`:
  - блокирует особый урон (`TakeQuickDamage`, `DoSpecialDamage`) и `TakeHealth`;
  - каждый кадр окна сверяет здоровье и возвращает потерянное через `AddHealth`;
  - `AttackGrace`: продолжение атаки, начатой в окне, не ранит ещё 0,5 с после окна.
- `GrabGuard`: в окне игнорирует касания Hornet в действиях PlayMaker `Trigger2dEvent` и `Trigger2dEventLayer` на объектах врагов, поэтому захваты не начинаются.
- `HeroFsmWatcher`: следит за автоматами Hornet (сравнение по ссылке, дёшево). `Bind` на состоянии `Do Bind` прерывает окно. `Harpoon Dash` на `Antic` сбрасывает ожидание попадания атакой со спринта (иначе попадание иглой засчиталось бы как спринт-атака).
- `WorldIndicator`: значок рисуется мешем в мире, а не через OnGUI (OnGUI рисуется поверх всего, даже меню паузы). Режим `Natural`: тот же слой сортировки и порядок, что у Hornet, а глубина чуть ближе к камере.
- Эффект готовности (`UpdateReadyFx`): когда кулдаун прошёл, к Hornet слетаются штрихи, потом вспышка и расходящееся кольцо (по образцу перезарядки теневого рывка в Hollow Knight). Текстуры создаются кодом (`MakeFxTexture`).
- `EndSound`: шёлковый «вдох» с басом в момент готовности. Звук синтезируется кодом при первом проигрывании, можно заменить своим WAV (`EndSoundFile`). Идёт через микшер `Actors` с героя, поэтому действует громкость звуков игры.
- `GameStateReader`: значок виден только в состояниях `PLAYING` и `PAUSED` у `GameManager.gameState`.
- Отладка в секции `[Debug]` конфига: `VerboseLog`, `HotReload` (перечитывать конфиг в игре при сохранении; в релизе выключен, для тестов включать), `TestSoundOnReload`, `LogHeroFsm` (переходы всех автоматов Hornet), `LogLayers`, `AlwaysShowIndicator`.

## Что известно о коде игры

- Урон герою: `HeroController.TakeDamage(GameObject, CollisionSide, int, HazardType, DamagePropertyFlags)`. Смерть засчитывается в нём.
- Особый урон идёт в обход `TakeDamage`: `TakeQuickDamage → DoSpecialDamage(..., canDie, ...) → PlayerData.TakeHealth`. Его вызывают автоматы врагов через `CallMethodProper`.
- Здоровье: `PlayerData.instance.health`.
- Попадание по врагу: `HealthManager.Hit(HitInstance)`. В `HitInstance` есть поле `AttackType` (например, `Nail`), у `HealthManager` есть поле `hp`.
- Автоматы Hornet: `Harpoon Dash`, `Silk Specials`, `Tool Attacks`, `Sprint`, `Nail Arts`, `Crest Attacks`, `Bind` и другие.
  - Путь броска иглы: `Antic → Dir → Throw → Freeze Needle → Dash To Enemy / Dash → ... → Enemy Bounce → Harpoon Dash End`.
  - `Enemy Bounce` бывает и при отскоке от окружения.
- Почти все объекты мира, включая Hornet, на слое сортировки `Default` с порядком 0. Глубина задаётся координатой z. Камера `tk2dCamera` перспективная.

## Уже найденные баги и уроки

- 0 масок, но Hornet жива. Причина: захват врага бьёт двумя путями, особым уроном и обычным `TakeDamage`. Особый снимал маску, а `TakeDamage` со смертью блокировался. Исправлено блокировкой особого урона.
- Захват запускался, хотя урон блокировался: глушим триггеры врагов (`GrabGuard`).
- Отскок иглы от окружения давал окно (в 1.0.0 исправлено через `HealthManager.Hit`, в 1.1.0 окно за иглу убрано вообще).
- Конфиг BepInEx сохраняет старые значения: при смене значений по умолчанию автору нужно удалить `BepInEx\config\silksong.huntersgrace.cfg`.
- Версия в `BepInPlugin` должна быть числовой (`2.0.1`). С `1.4.0-test` BepInEx мод не загружает.
- Частицы рисовались белыми квадратами: `Mathf.SmoothStep(from, to, t)` в Unity интерполирует между `from` и `to`, это не ступенька 0..1 как в шейдерах. Для ступеньки своя функция `Step01`. Превью на Python такую ошибку не ловит: формулы в превью и в C# должны совпадать.
- Модуль звука Unity 6 (`UnityEngine.AudioModule`) не подключается к net472, `AudioClip` и `AudioSource` вызываются через reflection.
- Текстуры, материалы и звуки, созданные кодом, помечаются `HideFlags.HideAndDontSave`, чтобы их не выгрузила смена локации.
- Перед правкой поведения проверять гипотезу по логу (`VerboseLog = true`) или по коду игры.
- При каждом изменении поднимать `PluginInfo.Version`, чтобы по логу было видно, какая сборка запущена.

## Релиз

1. В `experiments`: значения по умолчанию для игроков (`HotReload`, `VerboseLog` и прочая отладка выключены), версия в `PluginInfo.Version`, раздел «Следующая версия» в `CHANGELOG.md` получает номер, README отражает текущие настройки, статусы в `docs/DESIGN.md`.
2. Архив `HuntersGrace-<версия>.zip`: `BepInEx/plugins/HuntersGrace/` (`HuntersGrace.dll`, `indicator_frame.png`, `indicator_glow.png`) и в корне `README.md`, `CHANGELOG.md`, `LICENSE`.
3. Автор ставит архив и коротко проверяет в игре. Только потом `experiments` сливается в `main`.
4. Тег и релиз на GitHub автор создаёт сам через сайт (у сессии нет прав на теги).
