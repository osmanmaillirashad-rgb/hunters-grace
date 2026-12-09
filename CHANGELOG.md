# Что нового

Здесь по версиям написано, что изменилось в моде и как это заметно в игре. [English below](#english)

## 1.1.0

**Бросок иглы больше не даёт неуязвимость.** Игрок, попробовавший мод, написал, что она лишняя: сам бросок иглы уже очень сильный приём, и награда за него делала игру слишком лёгкой. Остаётся неуязвимость только за атаку со спринта.

- Окно неуязвимости теперь даёт только атака со спринта, попавшая по врагу. Лечение прерывает окно, эффект и звук готовности, значок работают как в 1.0.0.
- **Кулдаун стал короче: 1,35 секунды вместо 2.** Новое окно можно получить быстрее, как в Hollow Knight, где теневой рывок восстанавливается примерно за 1,5 секунды. Если у вас сохранён старый файл настроек, в нём останется `Cooldown = 2`: поставьте 1.35 или удалите строку.
- Из настроек убран раздел `[Needle Throw]`. Если вы меняли в нём значения, эти строки в вашем файле настроек теперь ни на что не влияют, раздел можно удалить.

## 1.0.0

**Первая версия под новым названием «Hunter's Grace»** (раньше «No Damage After Sprint Attack»): мод давно защищает не только после атаки со спринта, поэтому нумерация версий начинается заново.

Эта версия меняет баланс: неуязвимость стала наградой за смелую атаку, а не постоянной защитой. Ещё появились эффект и звук, которые показывают, что неуязвимость снова доступна.

**Баланс**
- **Общий кулдаун 2 секунды.** После окна неуязвимости новое окно можно получить только через 2 секунды. Кулдаун общий для обоих приёмов. Попадания во время окна и во время кулдауна ничего не дают и окно не продлевают.
- **Лечение прерывает неуязвимость.** Как только Hornet начинает лечиться, значок гаснет и защита пропадает. Атаки врагов, начатые до лечения, ещё 0,5 секунды не ранят, как и после обычного конца окна.
- **Ловушки снова ранят.** Неуязвимость защищает только от врагов и взрывов. Шипы, кислота, лава, мороз и другие опасности уровня ранят как обычно.
- **Бросок иглы даёт 0,7 секунды** вместо 0,8.

**Как это видно и слышно**
- **Эффект готовности.** Когда кулдаун прошёл, к Hornet слетаются белые штрихи, вспыхивают и расходятся мягким кольцом, как перезарядка теневого рывка в первой Hollow Knight.
- **Звук готовности.** Вместе с эффектом звучит тихий шёлковый «вдох». Громкость настраивается, 0 выключает звук. Можно поставить свой звук: WAV-файл в папке мода.
- **Мигание в конце окна** занимает последние 30 % окна у обоих приёмов. Раньше это были последние 0,4 секунды, и короткое окно броска иглы мигало больше половины времени.

**Если обновляетесь с 2.0.1,** удалите старую папку `BepInEx\plugins\SilksongNoDashAttackDamage` и старый файл настроек `BepInEx\config\local.silksong.nodashattackdamage.cfg`. Вместе с названием сменились папка мода (`HuntersGrace`) и файл настроек (`silksong.huntersgrace.cfg`), так что настройки придётся выставить заново, если вы их меняли.

## No Damage After Sprint Attack 2.0.1

Так мод назывался до переименования.

Первый выпуск.

- **Атака со спринта:** если удар гвоздём попал по врагу (блок тоже считается), Hornet неуязвима 1,5 секунды.
- **Бросок иглы:** если Hornet долетела до врага и отскочила от него, она неуязвима 0,8 секунды. Отскок от стен и предметов окружения неуязвимости не даёт.
- Пока действует неуязвимость, урон не проходит никаким путём, включая особые атаки врагов, а захваты врагов не срабатывают.
- Атака врага, начатая во время неуязвимости, не ранит ещё 0,5 секунды после конца окна.
- Над Hornet висит светящийся значок: тает к концу окна и мигает перед окончанием. Передний план его закрывает, в меню и на загрузке его нет.

---

<a name="english"></a>
## English

### 1.1.0

**The needle throw no longer gives invulnerability.** A player who tried the mod said it was too much: the needle throw is already a very strong move, and rewarding it made the game too easy. Only the sprint attack gives invulnerability now.

- Only a sprint attack that hits an enemy opens the window. Healing ending the window, the ready effect and sound, and the icon work as in 1.0.0.
- **The cooldown is shorter: 1.35 s instead of 2 s.** A new window comes back sooner, closer to the shadow dash in Hollow Knight, which recharges in about 1.5 s. If you have an old config file, it keeps `Cooldown = 2`: set it to 1.35 or delete the line.
- The `[Needle Throw]` section is gone from the settings. If you changed values there, those lines in your config no longer do anything and the section can be deleted.

### 1.0.0

**First version under the new name Hunter's Grace** (formerly No Damage After Sprint Attack), since the mod no longer covers only the sprint attack. Version numbers start over.

This version changes the balance: invulnerability is a reward for a bold strike, not constant protection. A visual and sound cue now shows when it is available again.

**Balance**
- **Shared 2-second cooldown.** After a window ends, a new one can only be earned 2 seconds later. Both moves share the cooldown. Hits during the window or the cooldown give nothing and do not extend the window.
- **Healing ends invulnerability.** As soon as Hornet starts to bind, the icon goes out and the protection ends. Enemy attacks that started before the bind still cannot hurt for 0.5 s, as after a normal window end.
- **Hazards hurt again.** Invulnerability only protects from enemies and explosions. Spikes, acid, lava, frost and other level hazards hurt as usual.
- **Needle throw gives 0.7 s** instead of 0.8 s.

**Look and sound**
- **Ready effect.** When the cooldown ends, white streaks fly into Hornet, flash and spread out as a soft ring, like the shadow dash recharge in the first Hollow Knight.
- **Ready sound.** A quiet silk "inhale" plays with the effect. The volume is adjustable, 0 turns it off. You can use your own WAV file from the mod folder.
- **The icon blinks for the last 30 % of the window** for both moves. It used to be the last 0.4 s, which was more than half of the short needle throw window.

**Updating from 2.0.1:** delete the old `BepInEx\plugins\SilksongNoDashAttackDamage` folder and the old `BepInEx\config\local.silksong.nodashattackdamage.cfg`. The mod folder (`HuntersGrace`) and the config file (`silksong.huntersgrace.cfg`) were renamed along with the mod, so re-apply any settings you had changed.

### No Damage After Sprint Attack 2.0.1

The mod's name before the rename.

First release.

- **Sprint attack:** if the nail hits an enemy (a blocked hit counts too), Hornet is invulnerable for 1.5 s.
- **Needle throw:** if Hornet reaches an enemy and bounces off it, she is invulnerable for 0.8 s. Bouncing off walls and scenery gives nothing.
- While invulnerable, no damage gets through, including special enemy attacks, and enemy grabs do not trigger.
- An enemy attack that started during the window cannot hurt for 0.5 s after the window ends.
- A glowing icon above Hornet fades toward the end of the window and blinks before it ends. Foreground scenery covers it; it is hidden in menus and on loading screens.
