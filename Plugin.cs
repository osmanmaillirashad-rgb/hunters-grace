using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace SilksongNoDashAttackDamage
{
    /// <summary>
    /// Hunter's Grace (раньше No Damage After Sprint Attack): короткая неуязвимость за атаку со спринта
    /// и бросок иглы, попавшие по врагу. Внутренние имена (GUID, сборка, пространство имён, папка мода)
    /// остались прежними, чтобы старый конфиг продолжал подхватываться.
    /// </summary>
    [BepInPlugin(PluginInfo.Guid, PluginInfo.Name, PluginInfo.Version)]
    public class Plugin : BaseUnityPlugin
    {
        internal static Plugin Instance;
        internal static ManualLogSource Log;

        internal static ConfigEntry<string> SprintStateField;
        internal static ConfigEntry<float> InvulnerabilitySeconds;
        internal static ConfigEntry<bool> LogStateChanges;
        internal static ConfigEntry<float> SprintGrace;
        internal static ConfigEntry<bool> LogHeroMethodCalls;
        internal static ConfigEntry<bool> ShowIndicator;
        internal static ConfigEntry<string> IconFrameFile;
        internal static ConfigEntry<string> IconGlowFile;
        internal static ConfigEntry<float> GlowOpacity;
        internal static ConfigEntry<bool> Particles;
        internal static ConfigEntry<bool> AlwaysShowIndicator;
        internal static ConfigEntry<string> SortingMode;
        internal static ConfigEntry<float> IconDepth;
        internal static ConfigEntry<bool> LogLayers;
        internal static ConfigEntry<float> ParticleRate;
        internal static ConfigEntry<float> IconWidth;
        internal static ConfigEntry<float> IconOffsetY;
        internal static ConfigEntry<float> IconOpacity;
        internal static ConfigEntry<float> BlinkFraction;
        internal static ConfigEntry<float> ReadyParticleSize;
        internal static ConfigEntry<float> ReadyParticleRadius;
        internal static HeroController Hero;
        internal static ConfigEntry<float> Cooldown;
        internal static ConfigEntry<bool> RequireEnemyHit;
        internal static ConfigEntry<float> HitWindow;
        internal static ConfigEntry<bool> RequireDamage;
        internal static ConfigEntry<string> AllowedAttackTypes;
        internal static ConfigEntry<bool> SprintAttackInvulnerable;
        internal static ConfigEntry<bool> DashAttackInvulnerable;
        internal static ConfigEntry<bool> GuardHealth;
        internal static ConfigEntry<float> AttackGrace;
        internal static ConfigEntry<bool> BlockGrabs;
        internal static ConfigEntry<string> ProtectedDamageTypes;
        internal static ConfigEntry<bool> NeedleThrowInvulnerable;
        internal static ConfigEntry<float> NeedleThrowSeconds;
        internal static ConfigEntry<bool> NeedleThrowRequireHit;
        internal static ConfigEntry<bool> VerboseLog;
        internal static ConfigEntry<bool> HotReload;
        internal static ConfigEntry<float> EndSoundVolume;
        internal static ConfigEntry<string> EndSoundFile;
        internal static ConfigEntry<bool> TestSoundOnReload;

        internal static void Dbg(string message)
        {
            if (VerboseLog != null && VerboseLog.Value) Log.LogInfo(message);
        }
        internal static ConfigEntry<bool> LogHeroFsm;
        internal static float LastDoAttackTime = -999f;
        internal static float WindowDuration = 1.3f;

        // Событийное слежение: включается нажатием рывка, выключается после спринта.
        internal static bool Tracking;
        internal static bool SawSprint;
        internal static float TrackDeadline;
        internal static void StartTracking()
        {
            Tracking = true;
            SawSprint = false;
            TrackDeadline = Time.time + 1.5f;
        }


        internal static float PendingUntil = -999f;
        internal static bool HitPatchOk;

        // Атака со спринта: либо ждём попадания по врагу, либо открываем окно сразу.
        internal static void OnSprintAttack()
        {
            if (RequireEnemyHit.Value && HitPatchOk)
            {
                PendingUntil = Time.time + HitWindow.Value;
                Plugin.Dbg("Sprint attack pending: waiting for an enemy hit");
            }
            else
            {
                OpenWindow();
            }
        }

        internal static void OnEnemyHit()
        {
            if (Time.time > PendingUntil) return;
            PendingUntil = -999f;
            Plugin.Dbg("Enemy hit by sprint attack");
            OpenWindow();
        }

        // Досрочно закрывает активное окно (например, Hornet начала лечиться).
        internal static void InterruptWindow(string reason)
        {
            float now = Time.time;
            if (now > InvulnerableUntil) return;
            InvulnerableUntil = now - 0.0001f;
            Plugin.Dbg($"Invulnerable window interrupted by {reason}");
        }

        internal static void OpenWindow()
        {
            OpenWindowFor(InvulnerabilitySeconds.Value, "sprint attack");
        }

        // Неуязвимость снова доступна с этого момента: конец окна плюс общий кулдаун.
        internal static float ReadyAt => InvulnerableUntil + Mathf.Max(0f, Cooldown.Value);

        // Открывает окно на seconds секунд. Пока окно горит или идёт кулдаун, попадания ничего не дают
        // и кулдаун не продлевают.
        internal static bool OpenWindowFor(float seconds, string reason)
        {
            float now = Time.time;
            seconds = Mathf.Max(0.01f, seconds);
            if (now <= InvulnerableUntil)
            {
                Plugin.Dbg($"Window from {reason} skipped: window is active");
                return false;
            }
            if (now < ReadyAt)
            {
                Plugin.Dbg($"Window from {reason} skipped: cooldown {ReadyAt - now:F2}s left");
                return false;
            }
            WindowDuration = seconds;
            InvulnerableUntil = now + seconds;
            HealthGuard.OnWindowOpened();
            Plugin.Dbg($"Invulnerable window opened for {seconds:F2}s ({reason}), health {HealthGuard.HealthText()}");
            return true;
        }
        internal static float LastSprintTime = -999f;

        internal static float InvulnerableUntil = -999f;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            SprintStateField = Config.Bind("General", "SprintStateField", "isSprinting",
                "Имя bool-поля в HeroController.cState, которое истинно во время спринта. " +
                "Найдите его в логе (LogStateChanges = true), изменение применяется после перезапуска игры.");
            InvulnerabilitySeconds = Config.Bind("General", "InvulnerabilitySeconds", 1.5f,
                "Сколько секунд длится неуязвимость после атаки со спринта.");
            RequireEnemyHit = Config.Bind("Balance", "RequireEnemyHit", true,
                "Окно открывается только если атака со спринта нанесла урон врагу.");
            HitWindow = Config.Bind("Balance", "HitWindow", 0.6f,
                "Сколько секунд после атаки со спринта засчитывается попадание по врагу.");
            RequireDamage = Config.Bind("Balance", "RequireDamage", false,
                "Попадание засчитывается, только если враг потерял здоровье (блок и неуязвимость врага не считаются).");
            AllowedAttackTypes = Config.Bind("Balance", "AllowedAttackTypes", "Nail",
                "Типы атак (через запятую), которые считаются попаданием. Названия смотрите в логе: " +
                "строка 'Enemy hit: attackType=...'. Пустое значение отключает фильтр.");
            Cooldown = Config.Bind("Balance", "Cooldown", 2.0f,
                "Общий кулдаун на оба приёма: сколько секунд после конца окна неуязвимость недоступна. " +
                "Попадания во время окна и кулдауна ничего не дают и кулдаун не продлевают.");
            SprintGrace = Config.Bind("General", "SprintGrace", 0.3f,
                "Атака считается атакой со спринта, если спринт закончился не раньше, чем столько секунд назад.");
            SprintAttackInvulnerable = Config.Bind("General", "SprintAttackInvulnerable", true,
                "Давать неуязвимость при атаке со спринта (рывок, зажатый бег, атака без остановки).");
            DashAttackInvulnerable = Config.Bind("General", "DashAttackInvulnerable", false,
                "Давать неуязвимость и при обычной атаке сразу после рывка.");
            ShowIndicator = Config.Bind("General", "ShowIndicator", true,
                "Показывать над Hornet значок, пока действует неуязвимость.");
            IconFrameFile = Config.Bind("Indicator", "IconFrameFile", "indicator_frame.png",
                "Рамка значка (PNG с прозрачностью) в папке мода. Если файла нет, показывается полоска.");
            IconGlowFile = Config.Bind("Indicator", "IconGlowFile", "indicator_glow.png",
                "Свечение под значком. Тот же размер холста, что у рамки. Можно удалить файл, чтобы убрать свечение.");
            GlowOpacity = Config.Bind("Indicator", "GlowOpacity", 0.9f,
                "Яркость свечения от 0 до 1.");
            IconWidth = Config.Bind("Indicator", "IconWidth", 80f,
                "Ширина рисунка рамки (без пустых полей) в пикселях при высоте экрана 1080.");
            IconOffsetY = Config.Bind("Indicator", "IconOffsetY", 1.6f,
                "Насколько выше центра Hornet висит значок (в игровых единицах).");
            IconOpacity = Config.Bind("Indicator", "IconOpacity", 0.9f,
                "Непрозрачность значка от 0 до 1.");
            BlinkFraction = Config.Bind("Indicator", "BlinkFraction", 0.3f,
                "Какую долю окна в конце значок мерцает (0.3 = последние 30 %). Одинаково для обоих приёмов.");
            ReadyParticleSize = Config.Bind("Indicator", "ReadyParticleSize", 55f,
                "Длина штрихов эффекта готовности (слетаются к Hornet после кулдауна), в пикселях при высоте экрана 1080.");
            ReadyParticleRadius = Config.Bind("Indicator", "ReadyParticleRadius", 2.2f,
                "С какого расстояния от центра Hornet слетаются штрихи готовности (в игровых единицах). Кольцо расходится до 3/4 этого расстояния.");
            SortingMode = Config.Bind("Indicator", "SortingMode", "Natural",
                "Как значок сортируется с объектами мира. " +
                "Natural: как объект игры, по глубине чуть ближе Hornet (передний план закрывает значок, как и её). " +
                "AboveHero: порядок выше Hornet (на деле поверх почти всего мира). Top: поверх всех объектов мира.");
            IconDepth = Config.Bind("Indicator", "IconDepth", -0.2f,
                "Режим Natural: смещение значка по глубине относительно Hornet (минус = ближе к камере).");
            LogLayers = Config.Bind("Debug", "LogLayers", false,
                "Писать в лог отчёт о слоях сортировки (один раз на каждую локацию).");
            AlwaysShowIndicator = Config.Bind("Debug", "AlwaysShowIndicator", false,
                "ТЕСТ: индикатор показывается по кругу без атаки (появление, таяние, мигание, пауза). " +
                "Для обычной игры поставьте false.");
            Particles = Config.Bind("Indicator", "Particles", true,
                "Белые частицы, поднимающиеся от значка, пока действует неуязвимость.");
            ParticleRate = Config.Bind("Indicator", "ParticleRate", 14f,
                "Сколько частиц появляется в секунду.");
            LogHeroMethodCalls = Config.Bind("Debug", "LogHeroMethodCalls", false,
                "Писать в лог вызовы методов HeroController с Attack/Sprint/Dash в названии (для поиска метода атаки со спринта).");
            AttackGrace = Config.Bind("General", "AttackGrace", 0.5f,
                "Если атака врага началась во время неуязвимости (её удар был заблокирован), " +
                "её продолжение не ранит ещё столько секунд после конца окна. 0 = выключено.");
            NeedleThrowInvulnerable = Config.Bind("Needle Throw", "Enabled", true,
                "Давать неуязвимость за бросок иглы (гарпун: Hornet бросает иглу и подтягивается к врагу).");
            NeedleThrowSeconds = Config.Bind("Needle Throw", "InvulnerabilitySeconds", 0.7f,
                "Сколько секунд длится неуязвимость после броска иглы.");
            NeedleThrowRequireHit = Config.Bind("Needle Throw", "RequireEnemyHit", true,
                "true: окно открывается, когда Hornet долетела до врага и отскочила от него. " +
                "false: окно открывается сразу при броске, даже мимо.");
            ProtectedDamageTypes = Config.Bind("General", "ProtectedDamageTypes", "ENEMY, EXPLOSION, NON_HAZARD",
                "От каких типов урона защищает неуязвимость (через запятую). Остальные, например шипы (SPIKES), " +
                "кислота (ACID), лава (LAVA), ранят как обычно. Тип каждого удара пишется в лог при VerboseLog = true.");
            BlockGrabs = Config.Bind("General", "BlockGrabs", true,
                "Во время неуязвимости враги не реагируют на касание Hornet своими триггерами " +
                "(захваты и подобные атаки не срабатывают, а не только не ранят).");
            GuardHealth = Config.Bind("General", "GuardHealth", true,
                "Страховка: если здоровье всё же упало во время неуязвимости (урон прошёл в обход TakeDamage), " +
                "мод блокирует TakeHealth и возвращает потерянные маски.");
            EndSoundVolume = Config.Bind("Sound", "EndSoundVolume", 0.25f,
                "Громкость шёлкового «вдоха» в момент, когда кулдаун прошёл и неуязвимость снова доступна (0 = без звука, 1 = максимум). " +
                "Звук идёт через громкость звуков игры.");
            EndSoundFile = Config.Bind("Sound", "EndSoundFile", "",
                "Свой звук готовности: WAV (16 бит PCM) в папке мода, например end.wav. Пусто = встроенный «вдох».");
            TestSoundOnReload = Config.Bind("Debug", "TestSoundOnReload", false,
                "ТЕСТ: проигрывать звук готовности каждый раз, когда конфиг перечитан (сохраните файл в игре, чтобы послушать).");
            HotReload = Config.Bind("Debug", "HotReload", true,
                "Перечитывать конфиг прямо в игре, как только файл сохранён. Без перезапуска не меняются: " +
                "BlockGrabs, LogHeroFsm, LogHeroMethodCalls, IconFrameFile, IconGlowFile.");
            VerboseLog = Config.Bind("Debug", "VerboseLog", false,
                "Подробный лог: атаки, попадания, окна неуязвимости, полученный и заблокированный урон.");
            LogHeroFsm = Config.Bind("Debug", "LogHeroFsm", false,
                "Писать в лог смену состояний PlayMaker-автоматов Hornet (для поиска броска иглы). " +
                "Много строк, после поиска выключите.");
            LogStateChanges = Config.Bind("Debug", "LogStateChanges", false,
                "Писать в лог каждое изменение bool-состояний героя (для поиска имени спринта).");

            LoadIcon();
            if (HotReload.Value)
                StartConfigWatcher();

            var harmony = new Harmony(PluginInfo.Guid);
            harmony.PatchAll();
            SprintAttackPatches.Apply(harmony);
            HealthGuard.Apply(harmony);
            if (BlockGrabs.Value)
                GrabGuard.Apply(harmony);
            NeedleThrowWatcher.Apply(harmony);
            if (LogHeroFsm.Value)
                FsmLogger.Apply(harmony);
            if (LogHeroMethodCalls.Value)
                MethodLogger.PatchAll(harmony);
            Logger.LogInfo($"{PluginInfo.Name} {PluginInfo.Version} loaded");
        }

        private Texture2D _frame, _glow;
        private Rect _content; // область рисунка рамки на холсте, доли 0..1, Y сверху вниз

        private void LoadIcon()
        {
            _frame = LoadTexture(IconFrameFile.Value, true);
            if (_frame == null) return;
            _glow = LoadTexture(IconGlowFile.Value, false);
            _content = ContentRect(_frame);
        }

        private Texture2D LoadTexture(string file, bool warnIfMissing)
        {
            try
            {
                string path = Path.Combine(Path.GetDirectoryName(Info.Location), file);
                if (!File.Exists(path))
                {
                    if (warnIfMissing)
                        Logger.LogWarning($"Indicator image not found: {path}. Using the bar instead.");
                    return null;
                }
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!LoadImageBytes(tex, File.ReadAllBytes(path)))
                {
                    Logger.LogWarning($"Cannot read image: {path}");
                    return null;
                }
                tex.filterMode = FilterMode.Trilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                Plugin.Dbg($"Indicator image loaded: {file} ({tex.width}x{tex.height})");
                return tex;
            }
            catch (Exception e)
            {
                Logger.LogWarning($"Image error ({file}): {e.Message}");
                return null;
            }
        }

        // ImageConversion вызывается через рефлексию: модуль Unity 6 собран под netstandard 2.1,
        // и прямая ссылка на него ломает сборку под net472.
        private static MethodInfo _loadImage;

        private static bool LoadImageBytes(Texture2D tex, byte[] data)
        {
            if (_loadImage == null)
            {
                var type = Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule");
                if (type == null)
                {
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        type = asm.GetType("UnityEngine.ImageConversion");
                        if (type != null) break;
                    }
                }
                if (type == null) return false;
                _loadImage = type.GetMethod("LoadImage", BindingFlags.Public | BindingFlags.Static,
                    null, new[] { typeof(Texture2D), typeof(byte[]) }, null);
                if (_loadImage == null) return false;
            }
            return (bool)_loadImage.Invoke(null, new object[] { tex, data });
        }

        // Границы непрозрачной части рамки, чтобы размер и позиция не зависели от пустых полей.
        private static Rect ContentRect(Texture2D tex)
        {
            var px = tex.GetPixels32();
            int w = tex.width, h = tex.height;
            int minX = w, maxX = -1, minY = h, maxY = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (px[y * w + x].a > 10)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
            if (maxX < 0) return new Rect(0f, 0f, 1f, 1f);
            // В текстуре Unity строка 0 внизу, переводим в координаты "сверху вниз".
            float top = 1f - (maxY + 1f) / h;
            float bottom = 1f - (float)minY / h;
            return Rect.MinMaxRect((float)minX / w, top, (maxX + 1f) / w, bottom);
        }

        private WorldIndicator _world;
        private bool _worldFailed;
        private bool _guiAliveLogged;

        // Время показа: настоящее окно неуязвимости или тестовый цикл. false, если показывать нечего.
        private static bool GetIndicatorTime(out float remaining, out float duration)
        {
            remaining = InvulnerableUntil - Time.time;
            duration = WindowDuration;
            if (remaining <= 0f && AlwaysShowIndicator.Value)
            {
                duration = Mathf.Max(0.1f, InvulnerabilitySeconds.Value);
                remaining = duration - Mathf.Repeat(Time.time, duration + 0.5f);
            }
            return remaining > 0f;
        }

        // Значок рисуется объектом в игровом мире (его рендерит игровая камера),
        // поэтому меню паузы и HUD оказываются поверх него. LateUpdate: после движения героя.
        private float _readyShownFor = -999f;

        // Перезагрузка конфига на лету: FileSystemWatcher срабатывает в другом потоке,
        // поэтому он только ставит флаг, а перечитываем файл в Update на главном потоке.
        private FileSystemWatcher _cfgWatcher;
        private volatile bool _cfgChanged;
        private float _cfgReloadAt = -1f;

        private void StartConfigWatcher()
        {
            try
            {
                string path = Config.ConfigFilePath;
                _cfgWatcher = new FileSystemWatcher(Path.GetDirectoryName(path), Path.GetFileName(path))
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName
                };
                FileSystemEventHandler onChange = (s, e) => _cfgChanged = true;
                _cfgWatcher.Changed += onChange;
                _cfgWatcher.Created += onChange;
                _cfgWatcher.Renamed += (s, e) => _cfgChanged = true;
                _cfgWatcher.EnableRaisingEvents = true;
                Logger.LogInfo("Config hot reload is on: save the config file to apply changes in game");
            }
            catch (Exception e)
            {
                Logger.LogWarning($"Config hot reload unavailable: {e.Message}");
            }
        }

        private float _endSoundFor = -999f;

        private void Update()
        {
            // Кулдаун закончился, неуязвимость снова доступна: один раз играем звук
            // (одновременно с эффектом готовности).
            if (InvulnerableUntil > 0f && _endSoundFor != InvulnerableUntil && Time.time >= ReadyAt)
            {
                _endSoundFor = InvulnerableUntil;
                if (Time.time - ReadyAt < 0.25f && EndSoundVolume.Value > 0f && GameStateReader.IsVisible())
                    EndSound.Play(EndSoundVolume.Value, Path.GetDirectoryName(Info.Location), EndSoundFile.Value);
            }

            if (_cfgChanged)
            {
                _cfgChanged = false;
                _cfgReloadAt = Time.unscaledTime + 0.3f; // редактор может писать файл в несколько приёмов
            }
            if (_cfgReloadAt < 0f || Time.unscaledTime < _cfgReloadAt) return;
            _cfgReloadAt = -1f;

            bool save = Config.SaveOnConfigSet;
            try
            {
                Config.SaveOnConfigSet = false; // иначе перечитывание перезапишет файл и снова вызовет перезагрузку
                Config.Reload();
                Logger.LogInfo("Config reloaded");
                if (TestSoundOnReload.Value)
                    EndSound.Play(Mathf.Max(EndSoundVolume.Value, 0.01f), Path.GetDirectoryName(Info.Location), EndSoundFile.Value);
            }
            catch (Exception e)
            {
                Logger.LogWarning($"Config reload failed: {e.Message}");
            }
            finally
            {
                Config.SaveOnConfigSet = save;
            }
        }

        private void OnDestroy()
        {
            if (_cfgWatcher != null) _cfgWatcher.Dispose();
        }

        private void LateUpdate()
        {
            if (_world == null && !_worldFailed && _frame != null)
            {
                _world = WorldIndicator.Create(_frame, _glow, _content);
                if (_world == null)
                {
                    _worldFailed = true;
                    Logger.LogWarning("World indicator unavailable (no sprite shader): using the bar");
                }
            }
            if (_world == null) return;

            bool active = GetIndicatorTime(out float remaining, out float duration);

            // Кулдаун закончился: один раз показываем частицы готовности.
            if (InvulnerableUntil > 0f && _readyShownFor != InvulnerableUntil && Time.time >= ReadyAt)
            {
                _readyShownFor = InvulnerableUntil;
                if (ShowIndicator.Value && Particles.Value && !AlwaysShowIndicator.Value &&
                    GameStateReader.IsVisible())
                {
                    _world.QueueGather();
                    Plugin.Dbg("Invulnerability ready again");
                }
            }

            // Без окна и без догорающих частиц мод здесь ничего не делает.
            if (!ShowIndicator.Value || (!active && !_world.HasParticles))
            {
                _world.Hide();
                return;
            }

            // В меню и на загрузке не показываем; в паузе показываем (под затемнением).
            if (!GameStateReader.IsVisible())
            {
                _world.Hide();
                _world.ClearParticles();
                return;
            }

            var cam = Camera.main;
            if (Hero == null || !Hero.gameObject.activeInHierarchy || cam == null)
            {
                _world.Hide();
                return;
            }

            float frac = 0f, alpha = 0f;
            if (active)
            {
                frac = Mathf.Clamp01(remaining / Mathf.Max(0.01f, duration));
                float elapsed = duration - remaining;
                alpha = Mathf.Clamp01(IconOpacity.Value) * Mathf.Clamp01(elapsed / 0.1f);   // появление
                if (remaining < Mathf.Clamp01(BlinkFraction.Value) * duration &&
                    Mathf.Repeat(remaining, 0.16f) < 0.08f) alpha *= 0.25f;                // мигание
                alpha *= 0.92f + 0.08f * Mathf.Sin(Time.time * 6f);                        // пульсация
            }

            _world.UpdateIndicator(Hero.transform, cam, active, frac, alpha,
                Mathf.Clamp01(GlowOpacity.Value),
                IconWidth.Value * Screen.height / 1080f, IconOffsetY.Value,
                Particles.Value ? ParticleRate.Value : 0f, Time.deltaTime);
        }

        private void OnGUI()
        {
            if (!_guiAliveLogged)
            {
                _guiAliveLogged = true;
                Plugin.Dbg("Indicator: OnGUI is running");
            }
            // Полоска только как запасной вариант, если значок в мире недоступен.
            if (_world != null || !ShowIndicator.Value || Event.current.type != EventType.Repaint) return;
            if (!GameStateReader.IsVisible()) return;
            if (!GetIndicatorTime(out float remaining, out float duration)) return;
            DrawBar(Mathf.Clamp01(remaining / Mathf.Max(0.01f, duration)));
        }

        // Запасной индикатор: полоска вверху экрана.
        private static void DrawBar(float frac)
        {
            float w = 200f, h = 10f;
            float x = (Screen.width - w) / 2f, y = 20f;

            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(new Rect(x - 2f, y - 2f, w + 4f, h + 4f), Texture2D.whiteTexture);
            GUI.color = new Color(0.3f, 0.9f, 1f, 0.95f);
            GUI.DrawTexture(new Rect(x, y, w * frac, h), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }

    /// <summary>
    /// Значок, свечение и частицы как меши в игровом мире. Их рисует игровая камера,
    /// поэтому интерфейс игры (пауза, HUD) оказывается поверх.
    /// </summary>
    internal class WorldIndicator
    {
        private const int Order = 32000;

        private readonly Texture2D _icon, _glow, _dot;
        private readonly Rect _content;
        private readonly Shader _shader;
        private readonly int _sortLayer;    // верхний слой (режим Top)
        private Renderer _heroR;
        private Transform _heroRFor;

        private GameObject _root, _parts;
        private Mesh _iconMesh, _glowMesh, _partMesh;
        private MeshRenderer _iconR, _glowR, _partR;

        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<Color> _c = new List<Color>();
        private readonly List<int> _t = new List<int>();

        private struct Particle
        {
            public Vector3 Pos;
            public float Age, Life, Size, Speed, Phase;
        }

        private readonly List<Particle> _particles = new List<Particle>();
        private float _spawnAccum;

        // Сигнал готовности после кулдауна (~0,5 с): белые штрихи слетаются к центру Hornet,
        // в точке схождения короткая вспышка, затем от Hornet расходится мягкое кольцо и тает.
        private struct Streak
        {
            public float Angle, Delay, Dist, Len;
        }

        private const float StreakTime = 0.13f, FlashStart = 0.13f, FlashTime = 0.08f,
                            RingStart = 0.15f, RingTime = 0.32f, FxTotal = 0.5f;

        private Texture2D _fxTex;              // атлас: слева кольцо, справа веретено штриха
        private GameObject _fxGo;
        private Mesh _fxMesh;
        private MeshRenderer _fxR;
        private readonly List<Streak> _streaks = new List<Streak>();
        private bool _fxQueued, _fxActive;
        private float _fxAge, _fxRingR, _fxFlash;

        public bool HasParticles => _particles.Count > 0 || _fxQueued || _fxActive;

        public void QueueGather()
        {
            _fxQueued = true;
        }

        private WorldIndicator(Texture2D icon, Texture2D glow, Rect content, Shader shader)
        {
            _icon = icon;
            _glow = glow;
            _content = content;
            _shader = shader;
            _dot = MakeDotTexture();
            _fxTex = MakeFxTexture();
            var layers = SortingLayer.layers;
            _sortLayer = layers.Length > 0 ? layers[layers.Length - 1].id : 0; // верхний слой сортировки
        }

        public static WorldIndicator Create(Texture2D icon, Texture2D glow, Rect content)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("UI/Default");
            if (shader == null) return null;
            var w = new WorldIndicator(icon, glow, content, shader);
            Plugin.Dbg($"World indicator: shader '{shader.name}', sorting layer '{SortingLayer.IDToName(w._sortLayer)}'");
            return w;
        }

        private void EnsureObjects(Transform hero)
        {
            int layer = hero.gameObject.layer;
            if (_root == null)
            {
                _root = new GameObject("SprintIFrameIndicator");
                _root.layer = layer;
                _glowR = MakeRenderer(_root, "Glow", _glow, Order, out _glowMesh);
                _iconR = MakeRenderer(_root, "Icon", _icon, Order + 1, out _iconMesh);
                // Свечение чуть дальше значка, чтобы при одинаковом порядке рисоваться под ним.
                _glowR.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            }
            if (_parts == null)
            {
                _parts = new GameObject("SprintIFrameParticles");
                _parts.layer = layer;
                UnityEngine.Object.DontDestroyOnLoad(_parts);
                _partR = MakeRenderer(_parts, null, _dot, Order - 1, out _partMesh);
            }
            if (_fxGo == null)
            {
                _fxGo = new GameObject("SprintIFrameReadyFx");
                _fxGo.layer = layer;
                UnityEngine.Object.DontDestroyOnLoad(_fxGo);
                _fxR = MakeRenderer(_fxGo, null, _fxTex, Order - 1, out _fxMesh);
            }
            if (_root.transform.parent != hero)
                _root.transform.SetParent(hero, false);
        }

        private MeshRenderer MakeRenderer(GameObject parent, string child, Texture tex, int order, out Mesh mesh)
        {
            var go = parent;
            if (child != null)
            {
                go = new GameObject(child);
                go.layer = parent.layer;
                go.transform.SetParent(parent.transform, false);
            }
            mesh = new Mesh();
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = new Material(_shader) { mainTexture = tex, hideFlags = HideFlags.HideAndDontSave };
            r.sortingLayerID = _sortLayer;
            r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }

        // Спрайт Hornet (не считая наших объектов, которые висят на ней же).
        private Renderer HeroRenderer(Transform hero)
        {
            if (_heroRFor == hero && _heroR != null) return _heroR;
            _heroRFor = hero;
            _heroR = hero.GetComponent<Renderer>();
            if (_heroR == null)
            {
                foreach (var r in hero.GetComponentsInChildren<Renderer>())
                {
                    if (_root != null && r.transform.IsChildOf(_root.transform)) continue;
                    _heroR = r;
                    break;
                }
            }
            return _heroR;
        }

        private bool Natural => Plugin.SortingMode.Value == "Natural";

        private void ApplySorting(Transform hero, out int layer, out int order)
        {
            layer = _sortLayer;
            order = Order;
            string mode = Plugin.SortingMode.Value;
            var hr = mode == "Top" ? null : HeroRenderer(hero);
            if (hr != null)
            {
                layer = hr.sortingLayerID;
                // Natural: тот же порядок, что у Hornet, остальное решает глубина (как у объектов игры).
                order = Natural ? hr.sortingOrder : hr.sortingOrder + 10;
            }
            int step = Natural && hr != null ? 0 : 1;
            SetSorting(_partR, layer, order - step);
            SetSorting(_fxR, layer, order - step);
            SetSorting(_glowR, layer, order);
            SetSorting(_iconR, layer, order + step);
        }

        // Глубина значка: в режиме Natural чуть ближе к камере, чем спрайт Hornet.
        private float IconZ(Transform hero)
        {
            if (!Natural) return hero.position.z;
            var hr = HeroRenderer(hero);
            float heroZ = hr != null ? hr.transform.position.z : hero.position.z;
            return heroZ + Plugin.IconDepth.Value;
        }

        private static void SetSorting(Renderer r, int layer, int order)
        {
            if (r.sortingLayerID != layer) r.sortingLayerID = layer;
            if (r.sortingOrder != order) r.sortingOrder = order;
        }

        public void Hide()
        {
            if (_iconR != null) _iconR.enabled = false;
            if (_glowR != null) _glowR.enabled = false;
            if (_partR != null) _partR.enabled = false;
            if (_fxR != null) _fxR.enabled = false;
        }

        public void ClearParticles()
        {
            _particles.Clear();
            _fxQueued = false;
            _fxActive = false;
            if (_fxR != null) _fxR.enabled = false;
            if (_partR != null) _partR.enabled = false;
        }

        public void UpdateIndicator(Transform hero, Camera cam, bool active, float frac, float alpha,
            float glowK, float widthPx, float offsetY, float rate, float dt)
        {
            EnsureObjects(hero);
            int layer, order;
            ApplySorting(hero, out layer, out order);
            if (Plugin.LogLayers.Value && active)
                LayerReport.Log(hero, HeroRenderer(hero), cam, layer, order);

            Vector3 anchor = hero.position + new Vector3(0f, offsetY, 0f);
            anchor.z = IconZ(hero);
            Vector3 sp = cam.WorldToScreenPoint(anchor);
            float wpp = 0f; // мировых единиц на один пиксель экрана в точке значка
            if (sp.z > 0f)
                wpp = Vector3.Distance(cam.ScreenToWorldPoint(new Vector3(sp.x + 1f, sp.y, sp.z)), anchor);

            float W = widthPx * wpp / Mathf.Max(0.01f, _content.width);
            float H = W * _icon.height / _icon.width;
            float x0 = -W * _content.center.x;   // холст по центру рисунка
            float yTop = H * _content.yMax;      // низ рисунка стоит в точке над головой
            float yBot = yTop - H;

            bool show = active && wpp > 0f;
            if (show)
            {
                var t = _root.transform;
                t.position = anchor;
                t.rotation = Quaternion.identity;
                var ls = hero.lossyScale;
                t.localScale = new Vector3(SafeInv(ls.x), SafeInv(ls.y), 1f); // мировой масштаб 1

                BuildMelt(_glowMesh, x0, W, yBot, yTop, frac, alpha * glowK, 0.08f);
                BuildMelt(_iconMesh, x0, W, yBot, yTop, frac, alpha, 0.03f);
                _glowR.enabled = _glow != null && glowK > 0f;
                _iconR.enabled = true;
            }
            else
            {
                _iconR.enabled = false;
                _glowR.enabled = false;
            }

            // Частицы: появляются из области рисунка, поднимаются и тают. В паузе dt = 0, они замирают.
            if (show && rate > 0f && dt > 0f)
            {
                _spawnAccum += rate * dt;
                float sizeK = widthPx / 80f;
                while (_spawnAccum >= 1f && _particles.Count < 64)
                {
                    _spawnAccum -= 1f;
                    float lx = x0 + W * UnityEngine.Random.Range(_content.xMin + _content.width * 0.1f,
                                                                 _content.xMax - _content.width * 0.1f);
                    float contentTop = yTop - H * _content.yMin;
                    float ly = Mathf.Lerp(contentTop, 0f, UnityEngine.Random.Range(0.3f, 1f));
                    _particles.Add(new Particle
                    {
                        Pos = anchor + new Vector3(lx, ly, 0.02f),
                        Life = UnityEngine.Random.Range(0.8f, 1.4f),
                        Size = UnityEngine.Random.Range(2f, 4.5f) * sizeK * wpp,
                        Speed = UnityEngine.Random.Range(0.5f, 1.0f),
                        Phase = UnityEngine.Random.Range(0f, 6.28f),
                    });
                }
            }
            // Точка схождения: центр Hornet, чуть выше середины спрайта.
            var hr = HeroRenderer(hero);
            Vector3 center = hero.position;
            if (hr != null)
            {
                var bnd = hr.bounds;
                center = bnd.center + new Vector3(0f, bnd.extents.y * 0.2f, 0f);
            }
            center.z = anchor.z + 0.02f;
            if (_fxQueued && wpp > 0f && dt > 0f)
            {
                _fxQueued = false;
                float sizeK = widthPx / 80f;
                float R = Mathf.Max(0.2f, Plugin.ReadyParticleRadius.Value);
                float len = Plugin.ReadyParticleSize.Value * sizeK * wpp;
                const int count = 10;
                float turn = UnityEngine.Random.Range(0f, 6.28f);
                _streaks.Clear();
                for (int i = 0; i < count; i++)
                {
                    _streaks.Add(new Streak
                    {
                        Angle = turn + i * 6.2832f / count + UnityEngine.Random.Range(-0.2f, 0.2f),
                        Delay = UnityEngine.Random.Range(0f, 0.04f),
                        Dist = R * UnityEngine.Random.Range(0.8f, 1.15f),
                        Len = len * UnityEngine.Random.Range(0.8f, 1.2f),
                    });
                }
                _fxRingR = R * 0.75f;
                _fxFlash = len * 0.5f;
                _fxAge = 0f;
                _fxActive = true;
                Plugin.Dbg($"Ready effect: center {center}, streak {Plugin.ReadyParticleSize.Value * sizeK:F0}px, radius {R:F1}");
            }
            UpdateParticles(dt, center);
            UpdateReadyFx(dt, center);
        }

        private void UpdateReadyFx(float dt, Vector3 c)
        {
            if (!_fxActive)
            {
                _fxR.enabled = false;
                return;
            }
            _fxAge += dt;
            if (_fxAge >= FxTotal)
            {
                _fxActive = false;
                _fxR.enabled = false;
                return;
            }
            _v.Clear(); _uv.Clear(); _c.Clear(); _t.Clear();

            // Штрихи: разгоняются к центру, вытянуты по направлению движения.
            foreach (var st in _streaks)
            {
                float k = (_fxAge - st.Delay) / StreakTime;
                if (k < 0f || k >= 1f) continue;
                var dir = new Vector3(Mathf.Cos(st.Angle), Mathf.Sin(st.Angle), 0f);
                Vector3 pos = c + dir * (st.Dist * (1f - k * k));
                float a = Mathf.Clamp01(k / 0.2f) * (1f - Mathf.SmoothStep(0f, 1f, (k - 0.8f) / 0.2f));
                AddRotQuad(pos, -dir, st.Len * (1f - 0.5f * k), 0.5f, 1f, a); // толстый конец впереди
            }

            // Вспышка в точке схождения.
            float kf = (_fxAge - FlashStart) / FlashTime;
            if (kf >= 0f && kf < 1f)
                AddRotQuad(c, Vector3.right, _fxFlash * (1.2f + 1.2f * kf), 0f, 0.5f, (1f - kf) * 0.9f);

            // Кольцо: расходится от Hornet и тает.
            float kr = (_fxAge - RingStart) / RingTime;
            if (kr >= 0f && kr < 1f)
            {
                float e = 1f - (1f - kr) * (1f - kr);
                float r = Mathf.Lerp(_fxRingR * 0.45f, _fxRingR, e);
                float a = Mathf.Pow(1f - kr, 1.5f) * 0.7f;
                AddRotQuad(c, Vector3.right, 2f * r / 0.85f, 0f, 0.5f, a);  // кольцо в текстуре на 0.85 радиуса
            }

            _fxGo.transform.position = Vector3.zero;
            _fxGo.transform.rotation = Quaternion.identity;
            _fxGo.transform.localScale = Vector3.one;
            Apply(_fxMesh);
            _fxR.enabled = _v.Count > 0;
        }

        // Квадрат со стороной size, повёрнутый по dir, с текстурой из полосы атласа [u0, u1].
        private void AddRotQuad(Vector3 c, Vector3 dir, float size, float u0, float u1, float a)
        {
            var px = new Vector3(-dir.y, dir.x, 0f);
            float h = size / 2f;
            int i = _v.Count;
            var col = new Color(1f, 1f, 1f, a);
            _v.Add(c - dir * h - px * h); _uv.Add(new Vector2(u0, 0f)); _c.Add(col);
            _v.Add(c - dir * h + px * h); _uv.Add(new Vector2(u0, 1f)); _c.Add(col);
            _v.Add(c + dir * h + px * h); _uv.Add(new Vector2(u1, 1f)); _c.Add(col);
            _v.Add(c + dir * h - px * h); _uv.Add(new Vector2(u1, 0f)); _c.Add(col);
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
        }

        private void UpdateParticles(float dt, Vector3 center)
        {
            if (_particles.Count == 0)
            {
                _partR.enabled = false;
                return;
            }
            _v.Clear(); _uv.Clear(); _c.Clear(); _t.Clear();
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                var p = _particles[i];
                p.Age += dt;
                if (p.Age >= p.Life) { _particles.RemoveAt(i); continue; }
                p.Pos += new Vector3(Mathf.Sin(p.Phase + p.Age * 4f) * 0.15f, p.Speed, 0f) * dt;
                _particles[i] = p;

                float k = p.Age / p.Life;
                float a = Mathf.Clamp01(k / 0.15f) * (1f - k) * 0.8f;
                float h = p.Size / 2f;
                AddQuad(p.Pos.x - h, p.Pos.x + h, p.Pos.y - h, p.Pos.y + h, 0f, 1f, a, a, p.Pos.z);
            }
            _parts.transform.position = Vector3.zero;
            _parts.transform.rotation = Quaternion.identity;
            _parts.transform.localScale = Vector3.one;
            Apply(_partMesh);
            _partR.enabled = _particles.Count > 0;
        }

        // Картинка, тающая симметрично к центру, с мягким краем шириной feather (доля холста).
        private void BuildMelt(Mesh m, float x0, float W, float yb, float yt, float frac, float a, float feather)
        {
            _v.Clear(); _uv.Clear(); _c.Clear(); _t.Clear();
            float u0 = (1f - frac) / 2f, u1 = 1f - u0;
            AddStrip(x0, W, yb, yt, u0 - feather, u0, 0f, a);
            AddStrip(x0, W, yb, yt, u0, u1, a, a);
            AddStrip(x0, W, yb, yt, u1, u1 + feather, a, 0f);
            Apply(m);
        }

        private void AddStrip(float x0, float W, float yb, float yt, float ua, float ub, float aa, float ab)
        {
            ua = Mathf.Clamp01(ua);
            ub = Mathf.Clamp01(ub);
            if (ub <= ua) return;
            AddQuad(x0 + W * ua, x0 + W * ub, yb, yt, ua, ub, aa, ab, 0f);
        }

        private void AddQuad(float xa, float xb, float yb, float yt, float ua, float ub, float aa, float ab, float z)
        {
            int i = _v.Count;
            _v.Add(new Vector3(xa, yb, z)); _uv.Add(new Vector2(ua, 0f)); _c.Add(new Color(1f, 1f, 1f, aa));
            _v.Add(new Vector3(xa, yt, z)); _uv.Add(new Vector2(ua, 1f)); _c.Add(new Color(1f, 1f, 1f, aa));
            _v.Add(new Vector3(xb, yt, z)); _uv.Add(new Vector2(ub, 1f)); _c.Add(new Color(1f, 1f, 1f, ab));
            _v.Add(new Vector3(xb, yb, z)); _uv.Add(new Vector2(ub, 0f)); _c.Add(new Color(1f, 1f, 1f, ab));
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
        }

        private void Apply(Mesh m)
        {
            m.Clear();
            m.SetVertices(_v);
            m.SetUVs(0, _uv);
            m.SetColors(_c);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
        }

        private static float SafeInv(float x) => Mathf.Abs(x) < 1e-5f ? 1f : 1f / x;

        // Мягкая круглая точка для частиц, создаётся кодом.
        // Атлас 256x128: слева мягкое кольцо (радиус 0.85) с лёгкой заливкой, справа веретено штриха.
        private static Texture2D MakeFxTexture()
        {
            const int w = 256, n = 128;
            var tex = new Texture2D(w, n, TextureFormat.RGBA32, false);
            var px = new Color32[w * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < w; x++)
                {
                    bool ring = x < n;
                    float dx = ((ring ? x : x - n) + 0.5f) / n * 2f - 1f;
                    float dy = (y + 0.5f) / n * 2f - 1f;
                    float a;
                    if (ring)
                    {
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float edge = Mathf.Exp(-Mathf.Pow((r - 0.85f) / 0.06f, 2f));
                        float fill = r < 0.85f ? 0.12f * Mathf.SmoothStep(0f, 1f, r / 0.85f) : 0f;
                        a = Mathf.Clamp01(edge + fill);
                    }
                    else
                    {
                        // Веретено вдоль X: толще к внутреннему (правому) концу, острые края.
                        float t = (dx + 1f) / 2f;                         // 0..1 вдоль
                        float half = 0.28f * Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.8f) * (0.6f + 0.4f * t);
                        float d = Mathf.Abs(dy);
                        // Mathf.SmoothStep(from, to, t) в Unity интерполирует между from и to, а не даёт
                        // ступеньку 0..1 по границам, поэтому ступенька считается своей функцией.
                        a = half <= 0f ? 0f : Mathf.Clamp01(1f - Step01((d - half * 0.5f) / (half * 0.5f)));
                    }
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.HideAndDontSave; // иначе выгрузка ресурсов при смене локации убьёт текстуру
            return tex;
        }

        private static float Step01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static Texture2D MakeDotTexture()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.HideAndDontSave; // иначе выгрузка ресурсов при смене локации убьёт текстуру
            return tex;
        }
    }

    /// <summary>
    /// Отчёт о слоях сортировки для настройки значка. Пишется один раз на каждую локацию.
    /// </summary>
    internal static class LayerReport
    {
        private static string _lastScene;

        public static void Log(Transform hero, Renderer heroR, Camera cam, int iconLayer, int iconOrder)
        {
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (scene == _lastScene) return;
            _lastScene = scene;

            var sb = new StringBuilder();
            sb.AppendLine($"Layers report, scene '{scene}':");

            sb.Append("  Sorting layers (back to front):");
            foreach (var l in SortingLayer.layers) sb.Append($" {l.name}({l.value})");
            sb.AppendLine();

            if (heroR != null)
                sb.AppendLine($"  Hero renderer '{heroR.name}': layer '{heroR.sortingLayerName}', order {heroR.sortingOrder}, " +
                              $"z {heroR.transform.position.z:F2}, object layer '{LayerMask.LayerToName(hero.gameObject.layer)}'");
            else
                sb.AppendLine("  Hero renderer not found");

            sb.AppendLine($"  Indicator: layer '{SortingLayer.IDToName(iconLayer)}', order {iconOrder}, mode {Plugin.SortingMode.Value}");
            sb.AppendLine($"  Camera '{cam.name}': orthographic {cam.orthographic}, z {cam.transform.position.z:F2}");

            // Сводка по объектам сцены: слой сортировки -> количество, порядок, глубина, примеры.
            var stats = new Dictionary<string, int[]>();          // count, minOrder, maxOrder
            var zs = new Dictionary<string, float[]>();           // minZ, maxZ
            var examples = new Dictionary<string, List<string>>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                string ln = r.sortingLayerName;
                float z = r.transform.position.z;
                if (!stats.TryGetValue(ln, out var st))
                {
                    stats[ln] = new[] { 1, r.sortingOrder, r.sortingOrder };
                    zs[ln] = new[] { z, z };
                    examples[ln] = new List<string> { r.name };
                    continue;
                }
                st[0]++;
                st[1] = Mathf.Min(st[1], r.sortingOrder);
                st[2] = Mathf.Max(st[2], r.sortingOrder);
                zs[ln][0] = Mathf.Min(zs[ln][0], z);
                zs[ln][1] = Mathf.Max(zs[ln][1], z);
                if (examples[ln].Count < 4) examples[ln].Add(r.name);
            }
            foreach (var kv in stats)
                sb.AppendLine($"  Scene layer '{kv.Key}': {kv.Value[0]} renderers, order {kv.Value[1]}..{kv.Value[2]}, " +
                              $"z {zs[kv.Key][0]:F1}..{zs[kv.Key][1]:F1}, e.g. {string.Join(", ", examples[kv.Key].ToArray())}");

            Plugin.Dbg(sb.ToString());
        }
    }

    internal static class PluginInfo
    {
        public const string Guid = "local.silksong.nodashattackdamage";
        public const string Name = "Hunter's Grace";
        public const string Version = "2.5.0";
    }

    /// <summary>
    /// Диагностика: логирует вызовы методов HeroController, связанных с атакой, спринтом и рывком.
    /// </summary>
    internal static class MethodLogger
    {
        private static readonly Dictionary<string, float> LastLogged = new Dictionary<string, float>();

        public static void PatchAll(Harmony harmony)
        {
            var prefix = new HarmonyMethod(typeof(MethodLogger).GetMethod(
                "Prefix", BindingFlags.Static | BindingFlags.NonPublic));
            var flags = BindingFlags.Public | BindingFlags.NonPublic |
                        BindingFlags.Instance | BindingFlags.DeclaredOnly;
            int count = 0;

            foreach (var m in typeof(HeroController).GetMethods(flags))
            {
                string n = m.Name;
                if (m.IsAbstract || m.IsGenericMethod || m.ContainsGenericParameters) continue;
                if (n == "Attack" || n == "Update" || n == "TakeDamage" || n == "DoAttack" || n == "IncrementAttackCounter") continue;
                if (n.StartsWith("get_") || n.StartsWith("set_") || n.StartsWith("Can") ||
                    n.StartsWith("Is") || n.StartsWith("Has")) continue;
                if (n.IndexOf("Attack", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Sprint", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Dash", StringComparison.OrdinalIgnoreCase) < 0) continue;

                try
                {
                    harmony.Patch(m, prefix: prefix);
                    count++;
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"Cannot patch {n}: {e.Message}");
                }
            }
            Plugin.Dbg($"MethodLogger: patched {count} HeroController methods");
        }

        private static void Prefix(MethodBase __originalMethod)
        {
            string name = __originalMethod.Name;
            float now = Time.unscaledTime;
            float last;
            if (LastLogged.TryGetValue(name, out last) && now - last < 0.3f) return;
            LastLogged[name] = now;
            Plugin.Dbg($"HeroController.{name} called");
        }
    }

    /// <summary>
    /// Атака со спринта не вызывает HeroController.Attack. В логе у неё виден только
    /// IncrementAttackCounter без предшествующего DoAttack. Обычная атака идёт через
    /// DoAttack -> IncrementAttackCounter -> DidAttack -> Attack.
    /// </summary>
    internal static class SprintAttackPatches
    {
        public static void Apply(Harmony harmony)
        {
            var flags = BindingFlags.Public | BindingFlags.NonPublic |
                        BindingFlags.Instance | BindingFlags.DeclaredOnly;
            int n = 0;
            foreach (var m in typeof(HeroController).GetMethods(flags))
            {
                try
                {
                    if (m.Name == "DoAttack")
                    {
                        harmony.Patch(m, prefix: new HarmonyMethod(typeof(SprintAttackPatches).GetMethod(
                            "DoAttackPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
                        n++;
                    }
                    else if (m.Name == "HeroDash" || m.Name == "HeroDashPressed")
                    {
                        harmony.Patch(m, postfix: new HarmonyMethod(typeof(SprintAttackPatches).GetMethod(
                            "DashPostfix", BindingFlags.Static | BindingFlags.NonPublic)));
                        n++;
                    }
                    else if (m.Name == "IncrementAttackCounter")
                    {
                        harmony.Patch(m, postfix: new HarmonyMethod(typeof(SprintAttackPatches).GetMethod(
                            "IncrementPostfix", BindingFlags.Static | BindingFlags.NonPublic)));
                        n++;
                    }
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"Cannot patch {m.Name}: {e.Message}");
                }
            }
            Plugin.Dbg($"SprintAttackPatches: patched {n} methods");

            // Попадание по врагу: HealthManager.Hit (имя по Hollow Knight, проверить в Silksong).
            int hits = 0;
            var hm = AccessTools.TypeByName("HealthManager");
            if (hm != null)
            {
                foreach (var m in hm.GetMethods(flags))
                {
                    if (m.Name != "Hit" || m.IsAbstract || m.IsGenericMethod) continue;
                    try
                    {
                        harmony.Patch(m,
                            prefix: new HarmonyMethod(typeof(SprintAttackPatches).GetMethod(
                                "HitPrefix", BindingFlags.Static | BindingFlags.NonPublic)),
                            postfix: new HarmonyMethod(typeof(SprintAttackPatches).GetMethod(
                                "HitPostfix", BindingFlags.Static | BindingFlags.NonPublic)));
                        hits++;
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogWarning($"Cannot patch HealthManager.Hit: {e.Message}");
                    }
                }
            }
            Plugin.HitPatchOk = hits > 0;
            if (hits == 0)
                Plugin.Log.LogWarning(
                    "HealthManager.Hit not found: window will open on attack, not on enemy hit");
            else
                Plugin.Dbg($"Patched {hits} HealthManager.Hit method(s)");
        }

        // Запоминаем HP врага до удара (только пока ждём попадания, чтобы не тратить время зря).
        private static void HitPrefix(object __instance, out int __state)
        {
            __state = Time.time <= Plugin.PendingUntil ? HitReader.ReadHp(__instance) : -2;
        }

        private static void HitPostfix(object __instance, object[] __args, int __state)
        {
            NeedleThrowWatcher.OnEnemyHit();
            if (Time.time > Plugin.PendingUntil) return;

            string type = HitReader.ReadAttackType(__args);
            int after = HitReader.ReadHp(__instance);
            bool hpKnown = __state >= 0 && after >= 0;

            bool damaged;
            if (hpKnown)
            {
                damaged = after < __state;
            }
            else
            {
                // HP прочитать не удалось: пробуем DamageDealt из данных удара, иначе считаем, что урон был.
                int dealt = HitReader.ReadDamageDealt(__args);
                damaged = dealt < 0 || dealt > 0;
            }

            Plugin.Dbg(
                $"Enemy hit: attackType={type ?? "?"}, hp {__state}->{after}, damaged={damaged}");

            if (Plugin.RequireDamage.Value && !damaged) return;
            if (!HitReader.IsAllowedType(type)) return;

            Plugin.OnEnemyHit();
        }

        private static void DashPostfix()
        {
            Plugin.StartTracking();
        }

        private static void DoAttackPrefix()
        {
            Plugin.LastDoAttackTime = Time.unscaledTime;
        }

        private static void IncrementPostfix(HeroController __instance)
        {
            // Это часть обычной атаки (DoAttack), а не атаки со спринта.
            if (Time.unscaledTime - Plugin.LastDoAttackTime < 0.1f) return;
            if (!Plugin.SprintAttackInvulnerable.Value) return;

            var sprinting = StateReader.ReadBool(
                StateReader.GetState(__instance), Plugin.SprintStateField.Value);
            float sinceSprint = Time.time - Plugin.LastSprintTime;
            Plugin.Dbg(
                $"Sprint attack candidate: isSprinting={sprinting}, seconds since last sprint={sinceSprint:F2}");

            if (sprinting == true || sinceSprint <= Plugin.SprintGrace.Value)
            {
                Plugin.OnSprintAttack();
            }
        }
    }

    /// <summary>
    /// Чтение данных об ударе по врагу через рефлексию (имена полей по Hollow Knight).
    /// </summary>
    internal static class HitReader
    {
        private const BindingFlags Flags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        private static bool _hpResolved;
        private static FieldInfo _hpField;

        public static int ReadHp(object healthManager)
        {
            if (healthManager == null) return -1;
            if (!_hpResolved)
            {
                _hpResolved = true;
                _hpField = healthManager.GetType().GetField("hp", Flags);
                if (_hpField == null || _hpField.FieldType != typeof(int))
                {
                    _hpField = null;
                    Plugin.Log.LogWarning("HealthManager.hp (int) not found: damage check uses DamageDealt");
                }
            }
            return _hpField != null ? (int)_hpField.GetValue(healthManager) : -1;
        }

        // Ищем в аргументах Hit объект, у которого есть поле/свойство с нужным именем.
        private static object ReadMember(object[] args, string name)
        {
            if (args == null) return null;
            foreach (var a in args)
            {
                if (a == null) continue;
                var t = a.GetType();
                var f = t.GetField(name, Flags);
                if (f != null) return f.GetValue(a);
                var p = t.GetProperty(name, Flags);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(a, null);
            }
            return null;
        }

        public static string ReadAttackType(object[] args)
        {
            var v = ReadMember(args, "AttackType");
            return v != null ? v.ToString() : null;
        }

        public static int ReadDamageDealt(object[] args)
        {
            var v = ReadMember(args, "DamageDealt");
            if (v == null) return -1;
            try { return Convert.ToInt32(v); } catch { return -1; }
        }

        public static bool IsAllowedType(string type)
        {
            string list = Plugin.AllowedAttackTypes.Value;
            if (string.IsNullOrEmpty(list) || list.Trim().Length == 0) return true;
            if (type == null) return true; // тип неизвестен: не отсекаем, чтобы не ломать мод
            foreach (var item in list.Split(','))
            {
                if (string.Equals(item.Trim(), type, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            Plugin.Dbg($"Hit ignored: attack type '{type}' is not in AllowedAttackTypes");
            return false;
        }
    }

    /// <summary>
    /// Состояние игры через GameManager (имена по Hollow Knight): индикатор виден только в состоянии PLAYING.
    /// Если GameManager не найден, ориентируемся на паузу по Time.timeScale.
    /// </summary>
    internal static class GameStateReader
    {
        private const BindingFlags Flags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        private static bool _resolved;
        private static FieldInfo _instField, _stateField;
        private static PropertyInfo _instProp, _stateProp;
        private static string _lastState;

        private static void Resolve()
        {
            _resolved = true;
            var t = AccessTools.TypeByName("GameManager");
            if (t == null)
            {
                Plugin.Log.LogWarning("GameManager not found: indicator hides only on pause (timeScale)");
                return;
            }
            _instField = t.GetField("instance", Flags) ?? t.GetField("_instance", Flags);
            if (_instField == null || !_instField.IsStatic) { _instField = null; _instProp = t.GetProperty("instance", Flags); }
            _stateField = t.GetField("gameState", Flags);
            if (_stateField == null) _stateProp = t.GetProperty("GameState", Flags) ?? t.GetProperty("gameState", Flags);
            if ((_instField == null && _instProp == null) || (_stateField == null && _stateProp == null))
                Plugin.Log.LogWarning("GameManager.gameState not found: indicator hides only on pause (timeScale)");
        }

        public static string State()
        {
            if (!_resolved) Resolve();
            try
            {
                object gm = _instField != null ? _instField.GetValue(null)
                          : _instProp != null ? _instProp.GetValue(null, null) : null;
                if (gm == null) return null;
                object st = _stateField != null ? _stateField.GetValue(gm)
                          : _stateProp != null ? _stateProp.GetValue(gm, null) : null;
                return st?.ToString();
            }
            catch
            {
                return null;
            }
        }

        public static bool IsVisible()
        {
            string st = State();
            if (st != _lastState)
            {
                _lastState = st;
                Plugin.Dbg($"Indicator: game state = {st ?? "unknown"}");
            }
            if (st != null) return st == "PLAYING" || st == "PAUSED";
            return true; // состояние неизвестно: значок всё равно под интерфейсом
        }
    }

    /// <summary>
    /// Звук готовности (кулдаун прошёл). Модуль звука Unity 6 (netstandard 2.1) к net472 не подключается,
    /// поэтому AudioClip и AudioSource используются через reflection.
    /// </summary>
    internal static class EndSound
    {
        private const BindingFlags Flags = BindingFlags.Public | BindingFlags.Instance;
        private static bool _failed;
        private static Type _clipT, _srcT;
        private static Component _src;
        private static object _clip;
        private static string _clipKey;
        private static bool _mixerSet;
        private static bool _loggedOnce;

        public static void Play(float volume, string dir, string file)
        {
            if (_failed) return;
            try
            {
                if (_srcT == null && !Resolve()) return;
                string key = string.IsNullOrEmpty(file) ? "" : file.Trim();
                if (_clip == null || _clipKey != key)
                {
                    _clipKey = key;
                    _clip = null;
                    if (key.Length > 0) _clip = LoadWav(Path.Combine(dir, key));
                    if (_clip == null) _clip = MakeClip("SprintIFrameInhale", Synthesize(44100), 1, 44100);
                }
                if (_src == null)
                {
                    var go = new GameObject("SprintIFrameAudio");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    _src = go.AddComponent(_srcT);
                    Set(_src, "playOnAwake", false);
                    Set(_src, "spatialBlend", 0f);
                    _mixerSet = false;
                }
                if (!_mixerSet) _mixerSet = CopyMixerFromHero();
                float v = Mathf.Clamp01(volume);
                _srcT.GetMethod("PlayOneShot", new[] { _clipT, typeof(float) }).Invoke(_src, new[] { _clip, (object)v });
                if (!_loggedOnce)
                {
                    _loggedOnce = true;
                    Plugin.Log.LogInfo($"End sound works (volume {v:F2}{(_mixerSet ? ", game mixer" : ", no game mixer")})");
                }
                Plugin.Dbg($"End sound played (volume {v:F2})");
            }
            catch (Exception e)
            {
                _failed = true;
                Plugin.Log.LogWarning($"End sound disabled: {(e.InnerException ?? e).GetType().Name}: {(e.InnerException ?? e).Message}");
            }
        }

        private static bool Resolve()
        {
            _clipT = Type.GetType("UnityEngine.AudioClip, UnityEngine.AudioModule") ?? AccessTools.TypeByName("UnityEngine.AudioClip");
            _srcT = Type.GetType("UnityEngine.AudioSource, UnityEngine.AudioModule") ?? AccessTools.TypeByName("UnityEngine.AudioSource");
            if (_clipT == null || _srcT == null)
            {
                _failed = true;
                Plugin.Log.LogWarning("End sound disabled: AudioClip/AudioSource not found");
                return false;
            }
            return true;
        }

        private static void Set(object o, string prop, object value) =>
            o.GetType().GetProperty(prop, Flags).SetValue(o, value, null);

        // Тот же канал микшера, что у звуков Hornet: работает громкость звуков из настроек игры.
        private static bool CopyMixerFromHero()
        {
            var hero = Plugin.Hero;
            if (hero == null) return false;
            var mixerProp = _srcT.GetProperty("outputAudioMixerGroup", Flags);
            foreach (var c in hero.GetComponentsInChildren(_srcT, true))
            {
                object g = mixerProp.GetValue(c, null);
                if (g is UnityEngine.Object uo && uo != null)
                {
                    mixerProp.SetValue(_src, g, null);
                    Plugin.Dbg($"End sound: mixer group {uo.name}");
                    return true;
                }
            }
            return false;
        }

        private static object MakeClip(string name, float[] data, int channels, int rate)
        {
            var create = _clipT.GetMethod("Create", BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(string), typeof(int), typeof(int), typeof(int), typeof(bool) }, null);
            object clip = create.Invoke(null, new object[] { name, data.Length / channels, channels, rate, false });
            ((UnityEngine.Object)clip).hideFlags = HideFlags.HideAndDontSave;
            _clipT.GetMethod("SetData", new[] { typeof(float[]), typeof(int) }).Invoke(clip, new object[] { data, 0 });
            return clip;
        }

        // Шёлковый «вдох»: шум в полосе, которая поднимается от 1,8 до 5 кГц, плюс бас
        // (низкий шум 90→180 Гц и тон 70→140 Гц). Нарастает 0,45 с и коротко обрывается.
        internal static float[] Synthesize(int rate)
        {
            const double len = 0.52, rise = 0.45, release = 0.07;
            int n = (int)(len * rate);
            var silk = new double[n];
            var low = new double[n];
            var bpSilk = new Bandpass();
            var bpLow = new Bandpass();
            uint s1 = 12345, s2 = 98765;
            double rs = 0, rl = 0;
            for (int i = 0; i < n; i++)
            {
                double k = Math.Min((double)i / rate, rise) / rise;
                silk[i] = bpSilk.Step(Noise(ref s1), 1800 * Math.Pow(5000.0 / 1800.0, k), 1.6, rate);
                low[i] = bpLow.Step(Noise(ref s2), 90 * Math.Pow(2, k), 0.9, rate);
                rs += silk[i] * silk[i];
                rl += low[i] * low[i];
            }
            rs = Math.Sqrt(rs / n);
            rl = Math.Sqrt(rl / n);
            if (rl <= 0) rl = 1;

            var o = new double[n];
            double ph = 0, sum = 0, peak = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                double k = Math.Min(t, rise) / rise;
                ph += 2 * Math.PI * 70 * Math.Pow(2, k) / rate;
                double bass = (low[i] / rl * 0.7 + 0.5 * Math.Sin(ph)) * rs * 0.8;
                double env = t < rise
                    ? Math.Pow(Math.Sin(0.5 * Math.PI * t / rise), 2.2)
                    : Math.Pow(Math.Cos(0.5 * Math.PI * Math.Min((t - rise) / release, 1)), 2);
                o[i] = (silk[i] + bass) * env;
                sum += o[i] * o[i];
                peak = Math.Max(peak, Math.Abs(o[i]));
            }
            double rms = Math.Sqrt(sum / n);
            // Громкость 1 = громкость превью из чата (RMS 0,06).
            double g = rms > 0 ? Math.Min(0.12 / rms, 0.9 / peak) * 0.5 : 0;
            var r = new float[n];
            for (int i = 0; i < n; i++) r[i] = (float)(o[i] * g);
            return r;
        }

        private static double Noise(ref uint seed)
        {
            seed = seed * 1664525u + 1013904223u;
            return (seed >> 8) / 8388608.0 - 1.0;
        }

        // Полосовой фильтр (RBJ) с частотой, меняющейся на ходу.
        private class Bandpass
        {
            private double x1, x2, y1, y2;
            public double Step(double x, double fc, double q, int rate)
            {
                double w = 2 * Math.PI * fc / rate, al = Math.Sin(w) / (2 * q), c = Math.Cos(w);
                double a0 = 1 + al, a1 = -2 * c, a2 = 1 - al;
                double y = (al * x - al * x2 - a1 * y1 - a2 * y2) / a0;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }

        private static object LoadWav(string path)
        {
            try
            {
                if (!File.Exists(path)) { Plugin.Log.LogWarning($"End sound file not found: {path}"); return null; }
                byte[] b = File.ReadAllBytes(path);
                if (b.Length < 44 || Encoding.ASCII.GetString(b, 0, 4) != "RIFF" || Encoding.ASCII.GetString(b, 8, 4) != "WAVE")
                    throw new Exception("not a WAV file");
                int pos = 12, channels = 0, rate = 0, bits = 0, fmt = 0;
                while (pos + 8 <= b.Length)
                {
                    string id = Encoding.ASCII.GetString(b, pos, 4);
                    int size = BitConverter.ToInt32(b, pos + 4);
                    int body = pos + 8;
                    if (id == "fmt ")
                    {
                        fmt = BitConverter.ToInt16(b, body);
                        channels = BitConverter.ToInt16(b, body + 2);
                        rate = BitConverter.ToInt32(b, body + 4);
                        bits = BitConverter.ToInt16(b, body + 14);
                    }
                    else if (id == "data")
                    {
                        if (fmt != 1 || bits != 16 || channels < 1) throw new Exception("only 16-bit PCM is supported");
                        size = Math.Min(size, b.Length - body);
                        var data = new float[size / 2];
                        for (int i = 0; i < data.Length; i++) data[i] = BitConverter.ToInt16(b, body + i * 2) / 32768f;
                        Plugin.Log.LogInfo($"End sound loaded: {Path.GetFileName(path)} ({channels} ch, {rate} Hz)");
                        return MakeClip("SprintIFrameEndCustom", data, channels, rate);
                    }
                    pos = body + size + (size & 1);
                }
                throw new Exception("no data chunk");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"End sound file {path}: {e.Message}; using the built-in sound");
                return null;
            }
        }
    }

    internal static class StateReader
    {
        private const BindingFlags Flags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        // Результаты рефлексии кэшируются: поиск полей выполняется один раз.
        private static bool _stateResolved;
        private static FieldInfo _stateField;
        private static PropertyInfo _stateProp;
        private static readonly Dictionary<string, MemberInfo> BoolMembers =
            new Dictionary<string, MemberInfo>();

        // Получаем объект cState (поле или свойство) без жёсткой привязки к его типу.
        public static object GetState(HeroController hc)
        {
            if (!_stateResolved)
            {
                var type = hc.GetType();
                _stateField = type.GetField("cState", Flags);
                if (_stateField == null) _stateProp = type.GetProperty("cState", Flags);
                _stateResolved = true;
            }
            if (_stateField != null) return _stateField.GetValue(hc);
            return _stateProp != null ? _stateProp.GetValue(hc, null) : null;
        }

        public static bool? ReadBool(object state, string name)
        {
            if (state == null) return null;

            MemberInfo member;
            if (!BoolMembers.TryGetValue(name, out member))
            {
                var type = state.GetType();
                var field = type.GetField(name, Flags);
                if (field != null && field.FieldType == typeof(bool))
                    member = field;
                else
                {
                    var prop = type.GetProperty(name, Flags);
                    member = (prop != null && prop.PropertyType == typeof(bool)) ? prop : null;
                }
                BoolMembers[name] = member;
            }

            var f = member as FieldInfo;
            if (f != null) return (bool)f.GetValue(state);
            var p = member as PropertyInfo;
            if (p != null) return (bool)p.GetValue(state, null);
            return null;
        }
    }

    /// <summary>
    /// Диагностика: пишет в лог изменения всех bool-состояний героя.
    /// </summary>
    [HarmonyPatch(typeof(HeroController), "Update")]
    internal static class HeroControllerUpdatePatch
    {
        private static readonly Dictionary<string, bool> Last = new Dictionary<string, bool>();
        private static bool warnedMissing;

        [HarmonyPostfix]
        private static void Postfix(HeroController __instance)
        {
            Plugin.Hero = __instance;
            HealthGuard.Tick(__instance);
            bool debug = Plugin.LogStateChanges.Value;

            // Вне слежения мод ничего не делает: одна проверка булевых флагов за кадр.
            if (!Plugin.Tracking && !debug) return;

            var state = StateReader.GetState(__instance);
            float now = Time.time;

            // Слежение за спринтом: от нажатия рывка до конца спринта (плюс запас).
            if (Plugin.Tracking)
            {
                bool sprintNow = StateReader.ReadBool(state, Plugin.SprintStateField.Value) == true;
                if (sprintNow)
                {
                    Plugin.LastSprintTime = now;
                    Plugin.SawSprint = true;
                }

                if (Plugin.SawSprint
                    ? (!sprintNow && now - Plugin.LastSprintTime > Plugin.SprintGrace.Value)
                    : now > Plugin.TrackDeadline)
                {
                    Plugin.Tracking = false;
                }
            }

            if (!debug) return;

            if (state == null)
            {
                if (!warnedMissing)
                {
                    warnedMissing = true;
                    Plugin.Log.LogWarning("HeroController.cState not found");
                }
                return;
            }

            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            foreach (var f in state.GetType().GetFields(flags))
            {
                if (f.FieldType != typeof(bool)) continue;
                bool value = (bool)f.GetValue(state);
                bool prev;
                if (!Last.TryGetValue(f.Name, out prev))
                {
                    Last[f.Name] = value;
                    continue;
                }
                if (prev != value)
                {
                    Last[f.Name] = value;
                    Plugin.Dbg($"cState.{f.Name} = {value}");
                }
            }
        }
    }

    /// <summary>
    /// Если игрок атакует, пока активно состояние спринта, открываем окно неуязвимости.
    /// Проверить имя метода атаки (в Hollow Knight это Attack(AttackDirection)).
    /// </summary>
    [HarmonyPatch(typeof(HeroController), "Attack")]
    internal static class HeroControllerAttackPatch
    {
        [HarmonyPostfix]
        private static void Postfix(HeroController __instance)
        {
            Plugin.Dbg("Attack called");

            var sprinting = StateReader.ReadBool(
                StateReader.GetState(__instance), Plugin.SprintStateField.Value);

            if (sprinting == null)
            {
                Plugin.Log.LogWarning(
                    $"Sprint field '{Plugin.SprintStateField.Value}' not found in cState");
                return;
            }

            float sinceSprint = Time.time - Plugin.LastSprintTime;
            Plugin.Dbg(
                $"Attack: isSprinting={sprinting.Value}, seconds since last sprint={sinceSprint:F2}");

            if (Plugin.DashAttackInvulnerable.Value &&
                (sprinting.Value || sinceSprint <= Plugin.SprintGrace.Value))
            {
                Plugin.OnSprintAttack();
            }
        }
    }

    /// <summary>
    /// Блокируем получение урона в окне неуязвимости.
    /// Проверить сигнатуру TakeDamage в Assembly-CSharp. Если урон идёт через
    /// другой метод, патч нужно переделать на него.
    /// </summary>
    [HarmonyPatch(typeof(HeroController), "TakeDamage")]
    internal static class HeroControllerTakeDamagePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(object[] __args, out int __state)
        {
            __state = HealthGuard.ReadHealth() ?? int.MinValue;

            // Ловушки и опасности уровня (шипы, кислота, лава...) ранят как обычно, даже в окне.
            string hazard = __args != null && __args.Length > 3 && __args[3] != null ? __args[3].ToString() : null;
            if (hazard != null && !HealthGuard.IsProtectedType(hazard))
            {
                if (HealthGuard.Invulnerable || HealthGuard.InGrace(null))
                {
                    HealthGuard.AllowPassThrough();
                    Plugin.Dbg($"Level hazard damage passes through the window ({HealthGuard.ArgsText(__args)})");
                }
                return true;
            }

            // false = оригинальный метод не выполняется, урона нет.
            bool allow = !HealthGuard.Invulnerable;
            var source = __args != null && __args.Length > 0 ? __args[0] as GameObject : null;
            if (allow && HealthGuard.InGrace(source))
            {
                if (Plugin.VerboseLog.Value)
                    Plugin.Dbg($"Damage blocked by attack grace ({HealthGuard.ArgsText(__args)}), " +
                                       $"window ended {Time.time - Plugin.InvulnerableUntil:F2}s ago");
                return false;
            }
            if (!allow)
            {
                HealthGuard.RememberSource(source);
                HealthGuard.BlockedCount++;
                if (HealthGuard.BlockedCount == 1 && Plugin.VerboseLog.Value)
                    Plugin.Dbg($"Damage blocked ({HealthGuard.ArgsText(__args)})");
            }
            else if (Plugin.VerboseLog.Value)
            {
                float since = Time.time - Plugin.InvulnerableUntil;
                Plugin.Dbg($"TakeDamage allowed ({HealthGuard.ArgsText(__args)}), " +
                                   $"health {HealthGuard.HealthText()}, window ended {since:F2}s ago");
            }
            return allow;
        }

        [HarmonyPostfix]
        private static void Postfix(bool __runOriginal, int __state)
        {
            if (!__runOriginal || !Plugin.VerboseLog.Value) return;
            int? after = HealthGuard.ReadHealth();
            Plugin.Dbg($"TakeDamage done: health {__state} -> {(after.HasValue ? after.Value.ToString() : "?")}");
        }
    }

    /// <summary>
    /// Страховка от урона в обход TakeDamage: блокирует TakeHealth в окне неуязвимости,
    /// каждый кадр окна сверяет здоровье и возвращает потерянное через AddHealth.
    /// </summary>
    internal static class HealthGuard
    {
        internal static int BlockedCount;

        // Атаки, удар которых заблокирован в окне: их продолжение не ранит сразу после окна.
        private static readonly HashSet<int> _blockedSources = new HashSet<int>();
        private static float _lastSpecialBlocked = -999f;

        internal static void RememberSource(GameObject go)
        {
            if (go != null) _blockedSources.Add(go.GetInstanceID());
        }

        internal static bool InGrace(GameObject source)
        {
            float grace = Plugin.AttackGrace.Value;
            if (grace <= 0f) return false;
            float now = Time.time;
            if (now > Plugin.InvulnerableUntil + grace) return false;
            // Захват/комбо: особый урон был заблокирован в окне, остальные удары той же атаки тоже не проходят.
            if (now - _lastSpecialBlocked <= grace) return true;
            return source != null && _blockedSources.Contains(source.GetInstanceID());
        }
        private static bool _active;
        private static int _baseline;
        private static float _lastLogTime = -999f;

        private static bool _init;
        private static Type _pdType;
        private static MemberInfo _pdInstance;
        private static MemberInfo _health;
        private static MethodInfo _addHealth;

        internal static bool Invulnerable => Time.time <= Plugin.InvulnerableUntil;

        // Урон, который мод намеренно пропускает в окне (ловушки, холод): TakeHealth не блокируется,
        // а потеря здоровья не возвращается.
        private static float _passUntil = -999f;
        internal static void AllowPassThrough()
        {
            _passUntil = Time.time + 0.1f;
        }
        private static bool PassingThrough => Time.time <= _passUntil;

        private static string _protectedRaw;
        private static HashSet<string> _protected;
        internal static bool IsProtectedType(string hazardType)
        {
            string raw = Plugin.ProtectedDamageTypes.Value ?? "";
            if (_protected == null || raw != _protectedRaw)
            {
                _protectedRaw = raw;
                _protected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var part in raw.Split(','))
                {
                    var t = part.Trim();
                    if (t.Length > 0) _protected.Add(t);
                }
            }
            return _protected.Contains(hazardType);
        }

        private static void Init()
        {
            if (_init) return;
            _init = true;
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            var inst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            _pdType = AccessTools.TypeByName("PlayerData");
            if (_pdType != null)
            {
                _pdInstance = (MemberInfo)_pdType.GetField("instance", flags) ?? _pdType.GetProperty("instance", flags);
                if (_pdInstance == null) _pdInstance = _pdType.GetProperty("Instance", flags);
                _health = (MemberInfo)_pdType.GetField("health", inst) ?? _pdType.GetProperty("health", inst);
            }
            foreach (var m in typeof(HeroController).GetMethods(inst))
            {
                var ps = m.GetParameters();
                if (m.Name == "AddHealth" && ps.Length == 1 && ps[0].ParameterType == typeof(int))
                {
                    _addHealth = m;
                    break;
                }
            }
            Plugin.Dbg($"HealthGuard: PlayerData {(_pdType != null)}, instance {(_pdInstance != null)}, " +
                               $"health {(_health != null)}, AddHealth {(_addHealth != null)}");
        }

        private static object GetValue(MemberInfo m, object target)
        {
            var f = m as FieldInfo;
            if (f != null) return f.GetValue(target);
            var p = m as PropertyInfo;
            if (p != null) return p.GetValue(target, null);
            return null;
        }

        internal static int? ReadHealth()
        {
            try
            {
                Init();
                if (_pdInstance == null || _health == null) return null;
                var pd = GetValue(_pdInstance, null);
                if (pd == null) return null;
                var v = GetValue(_health, pd);
                return v is int ? (int?)(int)v : null;
            }
            catch { return null; }
        }

        internal static string HealthText()
        {
            int? h = ReadHealth();
            return h.HasValue ? h.Value.ToString() : "?";
        }

        internal static string ArgsText(object[] args)
        {
            if (args == null) return "";
            var parts = new List<string>();
            foreach (var a in args)
            {
                var go = a as GameObject;
                parts.Add(go != null ? go.name : (a == null ? "null" : a.ToString()));
            }
            return string.Join(", ", parts.ToArray());
        }

        internal static void OnWindowOpened()
        {
            int? h = ReadHealth();
            if (!_active || !h.HasValue)
            {
                BlockedCount = 0;
                _blockedSources.Clear();
            }
            if (h.HasValue && (!_active || h.Value > _baseline)) _baseline = h.Value;
            _active = h.HasValue;
        }

        // Вызывается каждый кадр из HeroController.Update. Вне окна: одна проверка времени.
        internal static void Tick(HeroController hero)
        {
            if (!_active) return;
            if (!Invulnerable)
            {
                _active = false;
                if (BlockedCount > 0 && Plugin.VerboseLog.Value)
                    Plugin.Dbg($"Window closed: {BlockedCount} damage call(s) blocked, health {HealthText()}");
                BlockedCount = 0;
                return;
            }

            int? h = ReadHealth();
            if (!h.HasValue) return;
            if (h.Value >= _baseline)
            {
                _baseline = h.Value; // лечение во время окна поднимает планку
                return;
            }

            if (PassingThrough)
            {
                _baseline = h.Value; // урон от ловушки прошёл намеренно
                return;
            }

            int lost = _baseline - h.Value;
            Plugin.Log.LogWarning($"Health dropped {_baseline} -> {h.Value} during invulnerability, bypassing TakeDamage");
            if (Plugin.GuardHealth.Value && _addHealth != null)
            {
                try
                {
                    _addHealth.Invoke(hero, new object[] { lost });
                    Plugin.Log.LogWarning($"Restored {lost} health, now {HealthText()}");
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError($"AddHealth failed: {e.GetBaseException().Message}");
                }
            }
            int? now = ReadHealth();
            _baseline = Math.Max(h.Value, now ?? h.Value);
        }

        // Блокировка TakeHealth в окне: на случай, если урон идёт в обход TakeDamage.
        internal static void Apply(Harmony harmony)
        {
            Init();
            var prefix = new HarmonyMethod(typeof(HealthGuard).GetMethod(nameof(TakeHealthPrefix),
                BindingFlags.NonPublic | BindingFlags.Static));
            var inst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
            int count = 0;
            foreach (var t in new[] { typeof(HeroController), _pdType })
            {
                if (t == null) continue;
                foreach (var m in t.GetMethods(inst))
                {
                    if (m.Name != "TakeHealth" || m.IsAbstract || m.ContainsGenericParameters) continue;
                    try
                    {
                        harmony.Patch(m, prefix: prefix);
                        count++;
                        Plugin.Dbg($"HealthGuard: patched {t.Name}.{m.Name}({string.Join(", ", Array.ConvertAll(m.GetParameters(), p => p.ParameterType.Name))})");
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogWarning($"HealthGuard: cannot patch {t.Name}.{m.Name}: {e.Message}");
                    }
                }
            }
            if (count == 0) Plugin.Log.LogWarning("HealthGuard: no TakeHealth methods found");

            // Особый урон (TakeQuickDamage -> DoSpecialDamage) идёт в обход TakeDamage:
            // его вызывают атаки врагов через PlayMaker. Блокируем его целиком, вместе с эффектами.
            var special = new HarmonyMethod(typeof(HealthGuard).GetMethod(nameof(SpecialDamagePrefix),
                BindingFlags.NonPublic | BindingFlags.Static));
            int specialCount = 0;
            foreach (var m in typeof(HeroController).GetMethods(inst))
            {
                if ((m.Name != "TakeQuickDamage" && m.Name != "DoSpecialDamage") ||
                    m.IsAbstract || m.ContainsGenericParameters) continue;
                try
                {
                    harmony.Patch(m, prefix: special);
                    specialCount++;
                    Plugin.Dbg($"HealthGuard: patched HeroController.{m.Name}({string.Join(", ", Array.ConvertAll(m.GetParameters(), p => p.ParameterType.Name))})");
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"HealthGuard: cannot patch HeroController.{m.Name}: {e.Message}");
                }
            }
            if (specialCount == 0) Plugin.Log.LogWarning("HealthGuard: no special damage methods found");
        }

        private static bool SpecialDamagePrefix(MethodBase __originalMethod, object[] __args)
        {
            if (!Plugin.GuardHealth.Value) return true;

            // Холод (isFrostDamage) — урон от окружения, его пропускаем.
            if (__originalMethod.Name == "DoSpecialDamage" && __args != null && __args.Length > 6 &&
                __args[6] is bool frost && frost)
            {
                if (Invulnerable) AllowPassThrough();
                return true;
            }

            if (!Invulnerable)
            {
                if (!InGrace(null)) return true;
                if (Plugin.VerboseLog.Value)
                    Plugin.Dbg($"Special damage blocked by attack grace: {__originalMethod.Name}({ArgsText(__args)})");
                return false;
            }
            BlockedCount++;
            _lastSpecialBlocked = Time.time;
            if (Plugin.VerboseLog.Value)
                Plugin.Dbg($"Special damage blocked: {__originalMethod.Name}({ArgsText(__args)})");
            return false;
        }

        private static bool TakeHealthPrefix(MethodBase __originalMethod, object[] __args)
        {
            if (!Invulnerable || PassingThrough) return true;
            if (Plugin.VerboseLog.Value && Time.time - _lastLogTime > 0.5f)
            {
                _lastLogTime = Time.time;
                Plugin.Log.LogWarning($"{__originalMethod.DeclaringType.Name}.TakeHealth({ArgsText(__args)}) " +
                                      $"during invulnerability{(Plugin.GuardHealth.Value ? ", blocked" : "")}. Caller:\n" +
                                      new System.Diagnostics.StackTrace(1, false));
            }
            return !Plugin.GuardHealth.Value;
        }
    }

    /// <summary>
    /// Диагностика: логирует переходы PlayMaker-автоматов на Hornet и её дочерних объектах.
    /// Нужна, чтобы найти, в каком состоянии происходит бросок иглы.
    /// </summary>
    internal static class FsmLogger
    {
        private static PropertyInfo _fsmGo, _fsmName, _stateName;
        private static string _last;

        internal static void Apply(Harmony harmony)
        {
            var fsmType = AccessTools.TypeByName("HutongGames.PlayMaker.Fsm");
            var stateType = AccessTools.TypeByName("HutongGames.PlayMaker.FsmState");
            if (fsmType == null || stateType == null)
            {
                Plugin.Log.LogWarning("FsmLogger: PlayMaker types not found");
                return;
            }
            _fsmGo = AccessTools.Property(fsmType, "GameObject");
            _fsmName = AccessTools.Property(fsmType, "Name");
            _stateName = AccessTools.Property(stateType, "Name");
            var target = AccessTools.Method(fsmType, "EnterState", new[] { stateType });
            if (target == null || _fsmGo == null || _fsmName == null || _stateName == null)
            {
                Plugin.Log.LogWarning("FsmLogger: Fsm.EnterState or properties not found");
                return;
            }
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(FsmLogger).GetMethod(nameof(Postfix),
                BindingFlags.NonPublic | BindingFlags.Static)));
            Plugin.Dbg("FsmLogger: logging hero FSM states");
        }

        private static void Postfix(object __instance, object state)
        {
            try
            {
                var hero = Plugin.Hero;
                if (hero == null || state == null) return;
                var go = _fsmGo.GetValue(__instance, null) as GameObject;
                if (go == null) return;
                if (go != hero.gameObject && !go.transform.IsChildOf(hero.transform)) return;

                string line = $"FSM {go.name}/{_fsmName.GetValue(__instance, null)}: {_stateName.GetValue(state, null)}";
                if (line == _last) return;
                _last = line;
                Plugin.Dbg($"{line}  [t={Time.time:F2}]");
            }
            catch { }
        }
    }

    /// <summary>
    /// Захваты врагов запускаются PlayMaker-действиями Trigger2dEvent/Trigger2dEventLayer
    /// на объекте врага: они ловят касание Hornet и переводят автомат врага в атаку.
    /// Во время неуязвимости такие касания игнорируются, и захват не начинается.
    /// </summary>
    internal static class GrabGuard
    {
        private static PropertyInfo _owner;
        private static Type _damageHero;
        private static float _lastLog = -999f;

        internal static void Apply(Harmony harmony)
        {
            var actionType = AccessTools.TypeByName("HutongGames.PlayMaker.FsmStateAction");
            _owner = actionType != null ? AccessTools.Property(actionType, "Owner") : null;
            _damageHero = AccessTools.TypeByName("DamageHero");
            var prefix = new HarmonyMethod(typeof(GrabGuard).GetMethod(nameof(Prefix),
                BindingFlags.NonPublic | BindingFlags.Static));

            int count = 0;
            foreach (var typeName in new[]
                     {
                         "HutongGames.PlayMaker.Actions.Trigger2dEventLayer",
                         "HutongGames.PlayMaker.Actions.Trigger2dEvent"
                     })
            {
                var t = AccessTools.TypeByName(typeName);
                if (t == null) continue;
                foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                                               BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    var ps = m.GetParameters();
                    if (!m.Name.StartsWith("DoTrigger") || ps.Length != 1 ||
                        ps[0].ParameterType.Name != "Collider2D") continue;
                    try
                    {
                        harmony.Patch(m, prefix: prefix);
                        count++;
                        Plugin.Dbg($"GrabGuard: patched {t.Name}.{m.Name}");
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogWarning($"GrabGuard: cannot patch {t.Name}.{m.Name}: {e.Message}");
                    }
                }
            }
            if (count == 0) Plugin.Log.LogWarning("GrabGuard: no trigger actions found");
            if (_owner == null) Plugin.Log.LogWarning("GrabGuard: FsmStateAction.Owner not found");
        }

        private static bool Prefix(object __instance, object[] __args)
        {
            try
            {
                if (!HealthGuard.Invulnerable && !HealthGuard.InGrace(null)) return true;
                var hero = Plugin.Hero;
                var col = __args != null && __args.Length > 0 ? __args[0] as Component : null;
                if (hero == null || col == null || _owner == null) return true;

                var go = col.gameObject;
                if (go != hero.gameObject && !go.transform.IsChildOf(hero.transform)) return true;

                var owner = _owner.GetValue(__instance, null) as GameObject;
                if (owner == null || !IsEnemy(owner)) return true;

                if (Plugin.VerboseLog.Value && Time.time - _lastLog > 0.5f)
                {
                    _lastLog = Time.time;
                    Plugin.Dbg($"Grab trigger ignored: {owner.name} ({__instance.GetType().Name})");
                }
                return false;
            }
            catch
            {
                return true;
            }
        }

        private static bool IsEnemy(GameObject owner)
        {
            if (owner.GetComponentInParent<HealthManager>() != null) return true;
            return _damageHero != null && owner.GetComponentInParent(_damageHero) != null;
        }
    }

    /// <summary>
    /// Бросок иглы: следит за автоматом "Harpoon Dash" на Hornet.
    /// "Throw" — игла брошена, "Enemy Bounce" — Hornet долетела до врага и отскочила.
    /// Сравнение идёт по ссылке на автомат, так что переходы остальных автоматов почти ничего не стоят.
    /// </summary>
    internal static class NeedleThrowWatcher
    {
        private const string FsmName = "Harpoon Dash";
        private static Type _pmType;
        private static PropertyInfo _pmFsmName, _pmFsm, _stateName;
        private static object _fsm, _bindFsm;
        private static HeroController _fsmHero;
        private const string BindFsmName = "Bind";

        // Отскок бывает и от элементов окружения, поэтому окно открывается,
        // только если за этот бросок игла или Hornet действительно попали по врагу (HealthManager.Hit).
        private static bool _active, _hitEnemy;
        private static float _bounceAt = -999f;
        private const float LateHitWindow = 0.2f;

        internal static void OnEnemyHit()
        {
            if (_active) _hitEnemy = true;
            if (Time.time - _bounceAt <= LateHitWindow)
            {
                _bounceAt = -999f;
                Plugin.OpenWindowFor(Plugin.NeedleThrowSeconds.Value, "needle throw");
            }
        }

        internal static void Apply(Harmony harmony)
        {
            var fsmType = AccessTools.TypeByName("HutongGames.PlayMaker.Fsm");
            var stateType = AccessTools.TypeByName("HutongGames.PlayMaker.FsmState");
            _pmType = AccessTools.TypeByName("PlayMakerFSM");
            if (fsmType == null || stateType == null || _pmType == null)
            {
                Plugin.Log.LogWarning("NeedleThrow: PlayMaker types not found");
                return;
            }
            _pmFsmName = AccessTools.Property(_pmType, "FsmName");
            _pmFsm = AccessTools.Property(_pmType, "Fsm");
            _stateName = AccessTools.Property(stateType, "Name");
            var target = AccessTools.Method(fsmType, "EnterState", new[] { stateType });
            if (target == null || _pmFsmName == null || _pmFsm == null || _stateName == null)
            {
                Plugin.Log.LogWarning("NeedleThrow: Fsm.EnterState or properties not found");
                return;
            }
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(NeedleThrowWatcher).GetMethod(nameof(Postfix),
                BindingFlags.NonPublic | BindingFlags.Static)));
            Plugin.Dbg("NeedleThrow: watching hero FSM '" + FsmName + "'");
        }

        private static object HeroFsm()
        {
            var hero = Plugin.Hero;
            if (hero == null) return null;
            if (ReferenceEquals(hero, _fsmHero) && _fsm != null) return _fsm;
            _fsmHero = hero;
            _fsm = null;
            _bindFsm = null;
            foreach (var c in hero.GetComponents(_pmType))
            {
                string n = _pmFsmName.GetValue(c, null) as string;
                if (n == FsmName) _fsm = _pmFsm.GetValue(c, null);
                else if (n == BindFsmName) _bindFsm = _pmFsm.GetValue(c, null);
            }
            if (_fsm == null) Plugin.Log.LogWarning("NeedleThrow: FSM '" + FsmName + "' not found on hero");
            if (_bindFsm == null) Plugin.Log.LogWarning("Bind FSM '" + BindFsmName + "' not found on hero");
            return _fsm;
        }

        private static void Postfix(object __instance, object state)
        {
            try
            {
                if (state == null) return;
                var fsm = HeroFsm();

                // Лечение (Bind) прерывает окно: значок гаснет, кулдаун идёт с этого момента.
                if (_bindFsm != null && ReferenceEquals(__instance, _bindFsm))
                {
                    if ((_stateName.GetValue(state, null) as string) == "Do Bind")
                        Plugin.InterruptWindow("bind");
                    return;
                }

                if (!Plugin.NeedleThrowInvulnerable.Value || !ReferenceEquals(__instance, fsm)) return;

                string name = _stateName.GetValue(state, null) as string;
                if (name == "Antic")
                {
                    // Попадание иглой не должно засчитываться как попадание атакой со спринта.
                    Plugin.PendingUntil = -999f;
                    _active = true;
                    _hitEnemy = false;
                    _bounceAt = -999f;
                }
                else if (name == "Harpoon Dash End" || name == "Idle")
                {
                    _active = false;
                }
                else if (!Plugin.NeedleThrowRequireHit.Value)
                {
                    if (name == "Throw")
                        Plugin.OpenWindowFor(Plugin.NeedleThrowSeconds.Value, "needle throw");
                }
                else if (name == "Enemy Bounce")
                {
                    if (_hitEnemy)
                    {
                        _hitEnemy = false;
                        Plugin.OpenWindowFor(Plugin.NeedleThrowSeconds.Value, "needle throw");
                    }
                    else
                    {
                        // Удар мог засчитаться на кадр позже отскока: ждём его недолго.
                        _bounceAt = Time.time;
                        Plugin.Dbg("Needle throw bounce without an enemy hit yet");
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("NeedleThrow: " + e.Message);
            }
        }
    }
}
