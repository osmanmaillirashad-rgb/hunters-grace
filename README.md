# Hunter's Grace — Hollow Knight: Silksong

*Short invulnerability after bold nail and needle strikes.*

Версия 1.0.0 · BepInEx 5 · [English below](#english) · [Что нового](CHANGELOG.md)

Игра наказывает за смелую атаку: после атаки со спринта или броска иглы Hornet какое-то время не может уклониться. Мод даёт за такую атаку короткую неуязвимость, если удар попал по врагу:

- **Атака со спринта.** Рывок, зажатый бег, атака без остановки. Если удар гвоздём попал по врагу (даже если враг заблокировал удар), Hornet неуязвима 1,5 секунды.
- **Бросок иглы.** Когда Hornet долетела до врага и отскочила от него, она неуязвима 0,7 секунды. Отскок от стен и предметов окружения не считается.

Пока действует неуязвимость:
- удары врагов не проходят, включая особые атаки;
- захваты врагов не срабатывают;
- если атака врага началась во время неуязвимости, её продолжение не ранит ещё 0,5 секунды после конца окна.

Ограничения:
- **Кулдаун 2 секунды** после окна, общий для обоих приёмов. Попадания во время окна и кулдауна новое окно не дают.
- **Лечение прерывает неуязвимость.**
- **Ловушки ранят как обычно:** шипы, кислота, лава, мороз и другие опасности уровня.

**Как это видно и слышно.** Над Hornet горит светящийся значок: он тает к концу окна и мигает перед окончанием. Когда кулдаун прошёл, к Hornet слетаются белые штрихи и звучит тихий шёлковый «вдох»: неуязвимость снова доступна. Значок рисуется как объект мира: передний план его закрывает, пауза затемняет, в меню и на загрузке его нет.

## Установка

1. Установите [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64) в папку игры и один раз запустите игру.
2. Распакуйте архив в папку игры. Должна получиться папка `BepInEx\plugins\HuntersGrace\` с тремя файлами:
   - `HuntersGrace.dll`
   - `indicator_frame.png`
   - `indicator_glow.png`
3. Запустите игру.

Папка игры в Steam обычно такая: `C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong`.

Раньше мод назывался «No Damage After Sprint Attack». Если у вас стоит версия 2.0.1, удалите папку `BepInEx\plugins\SilksongNoDashAttackDamage` и файл `BepInEx\config\local.silksong.nodashattackdamage.cfg`.

## Настройка

После первого запуска появится файл `BepInEx\config\silksong.huntersgrace.cfg`. Изменения применяются после перезапуска игры. Чтобы вернуть настройки по умолчанию, удалите файл.

| Раздел | Параметр | По умолчанию | Что делает |
|---|---|---|---|
| General | `InvulnerabilitySeconds` | 1.5 | Длительность неуязвимости за атаку со спринта |
| General | `SprintAttackInvulnerable` | true | Неуязвимость за атаку со спринта |
| General | `AttackGrace` | 0.5 | Сколько секунд после окна не ранит атака врага, начатая во время неуязвимости. 0 выключает |
| General | `ProtectedDamageTypes` | ENEMY, EXPLOSION, NON_HAZARD | От каких типов урона защищает неуязвимость. Добавьте `SPIKES`, `ACID`, `LAVA`, чтобы защищала и от ловушек |
| General | `BlockGrabs` | true | Захваты врагов не срабатывают во время неуязвимости |
| General | `ShowIndicator` | true | Значок над Hornet |
| Needle Throw | `Enabled` | true | Неуязвимость за бросок иглы |
| Needle Throw | `InvulnerabilitySeconds` | 0.7 | Длительность неуязвимости за бросок иглы |
| Needle Throw | `RequireEnemyHit` | true | `false`: окно открывается при любом броске, даже мимо |
| Balance | `Cooldown` | 2 | Общий кулдаун после окна, в секундах |
| Balance | `RequireEnemyHit` | true | `false`: атака со спринта даёт окно и без попадания |
| Balance | `RequireDamage` | false | `true`: блок врага не считается попаданием |
| Balance | `AllowedAttackTypes` | Nail | Какие типы атак считаются попаданием |
| Sound | `EndSoundVolume` | 0.25 | Громкость звука готовности от 0 до 1. 0 выключает звук |
| Sound | `EndSoundFile` | | Свой звук готовности: WAV (16 бит) в папке мода, например `ready.wav` |
| Indicator | `IconWidth`, `IconOffsetY`, `IconOpacity`, `GlowOpacity` | | Размер, высота над Hornet, прозрачность значка и свечения |
| Indicator | `BlinkFraction` | 0.3 | Какую долю окна в конце значок мигает |
| Indicator | `Particles` | true | Частицы от значка и эффект готовности |
| Indicator | `ReadyParticleSize`, `ReadyParticleRadius` | 55, 2.2 | Длина штрихов готовности и расстояние, с которого они слетаются |
| Debug | `VerboseLog` | false | Подробный лог в `BepInEx\LogOutput.log`, для отчётов о багах |
| Debug | `HotReload` | false | Применять изменения конфига прямо в игре, как только файл сохранён |

Значок можно перерисовать: замените `indicator_frame.png` и `indicator_glow.png` своими PNG с прозрачностью и одинаковым размером холста.

## Совместимость

Мод патчит `HeroController.TakeDamage`, `TakeQuickDamage`, `DoSpecialDamage`, `TakeHealth`, `HealthManager.Hit`, а также действия PlayMaker `Trigger2dEvent` и `Trigger2dEventLayer`. Моды, которые меняют эти же методы, могут конфликтовать.

## Если что-то не работает

Поставьте `VerboseLog = true`, воспроизведите проблему и приложите `BepInEx\LogOutput.log` к отчёту в [Issues](https://github.com/osmanmaillirashad-rgb/hunters-grace/issues).

## Лицензия

MIT, см. [LICENSE](LICENSE).

---

<a name="english"></a>
## English

The game punishes bold attacks: after a sprint attack or a needle throw, Hornet cannot dodge for a moment. This mod rewards such an attack with brief invulnerability when it hits an enemy:

- **Sprint attack** (dash, keep running, attack without stopping): if the nail hits an enemy (a blocked hit counts too), Hornet is invulnerable for 1.5 s.
- **Needle throw**: when Hornet reaches an enemy and bounces off it, she is invulnerable for 0.7 s. Bouncing off walls and scenery does not count.

While invulnerable:
- enemy hits do not get through, including special attacks;
- enemy grabs do not trigger;
- an enemy attack that started during the window cannot hurt for 0.5 s after the window ends.

Limits:
- **2-second cooldown** after a window, shared by both moves. Hits during the window or the cooldown do not give a new window.
- **Healing ends invulnerability.**
- **Hazards hurt as usual:** spikes, acid, lava, frost and other level hazards.

**Cues.** A glowing icon above Hornet fades toward the end of the window and blinks before it ends. When the cooldown is over, white streaks fly into Hornet and a quiet silk "inhale" plays: invulnerability is available again. The icon is a world object: foreground scenery covers it, the pause menu dims it, and it is hidden in menus and on loading screens.

**Install:**
1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64) into the game folder and run the game once.
2. Extract the archive into the game folder so that `BepInEx\plugins\HuntersGrace\` contains `HuntersGrace.dll` and both `.png` files.

The mod used to be called "No Damage After Sprint Attack". If you have version 2.0.1, delete `BepInEx\plugins\SilksongNoDashAttackDamage` and `BepInEx\config\local.silksong.nodashattackdamage.cfg`.

**Config:** after the first launch, settings are in `BepInEx\config\silksong.huntersgrace.cfg` (see the table above). Changes apply after a game restart, or right away with `HotReload = true`.

**Bug reports:** set `VerboseLog = true` and attach `BepInEx\LogOutput.log` to an [issue](https://github.com/osmanmaillirashad-rgb/hunters-grace/issues).

**License:** MIT, see [LICENSE](LICENSE).
