# Hunter's Grace — Hollow Knight: Silksong

*Short invulnerability after bold nail and needle strikes.*

Раньше мод назывался «No Damage After Sprint Attack». Папка мода и файл настроек остались прежними, поэтому обновление сохраняет ваши настройки.

Версия 2.0.1 · BepInEx 5 · [English below](#english)

Мод даёт Hornet короткую неуязвимость за два агрессивных приёма:

- **Атака со спринта.** Рывок, зажатый бег, атака без остановки. Если удар гвоздём попал по врагу (даже если враг заблокировал удар), Hornet неуязвима 1,5 секунды.
- **Бросок иглы (гарпун).** Когда Hornet долетела до врага и отскочила от него, она неуязвима 0,8 секунды.

Пока действует неуязвимость:
- урон не проходит никаким путём, включая особые атаки врагов;
- захваты врагов не срабатывают;
- если атака врага началась во время неуязвимости, её продолжение не ранит ещё 0,5 секунды после конца окна.

Над головой Hornet в это время висит светящийся значок. Он тает к концу окна, мигает перед окончанием, и от него поднимаются частицы. Значок рисуется как объект мира: передний план его закрывает, пауза затемняет, в меню и на загрузке его нет.

## Установка

1. Установите [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64) в папку игры и один раз запустите игру.
2. Распакуйте архив в папку игры. Должна получиться папка `BepInEx\plugins\SilksongNoDashAttackDamage\` с тремя файлами:
   - `SilksongNoDashAttackDamage.dll`
   - `indicator_frame.png`
   - `indicator_glow.png`
3. Запустите игру.

Папка игры в Steam обычно такая: `C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong`.

## Настройка

После первого запуска появится файл `BepInEx\config\local.silksong.nodashattackdamage.cfg`. Изменения применяются после перезапуска игры. Чтобы вернуть настройки по умолчанию, удалите файл.

| Раздел | Параметр | По умолчанию | Что делает |
|---|---|---|---|
| General | `InvulnerabilitySeconds` | 1.5 | Длительность неуязвимости за атаку со спринта |
| General | `AttackGrace` | 0.5 | Сколько секунд после окна не ранит атака врага, начатая во время неуязвимости. 0 выключает |
| General | `BlockGrabs` | true | Захваты врагов не срабатывают во время неуязвимости |
| General | `ShowIndicator` | true | Значок над Hornet |
| Needle Throw | `Enabled` | true | Неуязвимость за бросок иглы |
| Needle Throw | `InvulnerabilitySeconds` | 0.8 | Длительность неуязвимости за бросок иглы |
| Needle Throw | `RequireEnemyHit` | true | `false`: окно открывается при любом броске, даже мимо |
| Balance | `RequireEnemyHit` | true | `false`: атака со спринта даёт окно и без попадания |
| Balance | `RequireDamage` | false | `true`: блок врага не считается попаданием |
| Balance | `AllowedAttackTypes` | Nail | Какие типы атак считаются попаданием |
| Balance | `WindowCooldown` | 0 | Кулдаун между окнами за атаку со спринта |
| Indicator | `IconWidth`, `IconOffsetY`, `IconOpacity`, `GlowOpacity` | | Размер, высота над Hornet, прозрачность значка и свечения |
| Indicator | `Particles`, `ParticleRate` | true, 14 | Частицы от значка |
| Debug | `VerboseLog` | false | Подробный лог в `BepInEx\LogOutput.log`, для отчётов о багах |

Значок можно перерисовать: замените `indicator_frame.png` и `indicator_glow.png` своими PNG с прозрачностью и одинаковым размером холста.

## Совместимость

Мод патчит `HeroController.TakeDamage`, `TakeQuickDamage`, `DoSpecialDamage`, `TakeHealth`, а также действия PlayMaker `Trigger2dEvent` и `Trigger2dEventLayer`. Моды, которые меняют эти же методы, могут конфликтовать.

## Если что-то не работает

Поставьте `VerboseLog = true`, воспроизведите проблему и приложите `BepInEx\LogOutput.log` к отчёту.

---

<a name="english"></a>
## English

Hornet gets brief invulnerability for two aggressive moves:

- **Sprint attack** (dash, keep running, attack without stopping): if the nail hits an enemy (a blocked hit counts too), Hornet is invulnerable for 1.5 s.
- **Needle throw (harpoon dash)**: when Hornet reaches the enemy and bounces off, she is invulnerable for 0.8 s.

While invulnerable:
- no damage gets through, including special enemy attacks;
- enemy grabs do not trigger;
- an enemy attack that started during the window cannot hurt for 0.5 s after the window ends.

A glowing icon above Hornet shows the remaining time. It is a world object, so foreground scenery covers it and the pause menu dims it. It is hidden in menus and on loading screens.

**Install:**
1. Install BepInEx 5 (x64) into the game folder.
2. Extract the archive into the game folder so that `BepInEx\plugins\SilksongNoDashAttackDamage\` contains the `.dll` and both `.png` files.

**Config:** after the first launch, settings are in `BepInEx\config\local.silksong.nodashattackdamage.cfg` (see the table above).

**Bug reports:** set `VerboseLog = true` and attach `BepInEx\LogOutput.log`.

## Лицензия / License

MIT, см. [LICENSE](LICENSE).
