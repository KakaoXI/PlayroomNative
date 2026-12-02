// PlayroomNative launcher: settings window, game start and conversion for Astro's Playroom (PPSA01325) on AnyKyty.
// Written for the C# compiler that ships with Windows (.NET Framework 4.x, C# 5), so it builds and runs without
// installing anything. Build: Tools\build_launcher.ps1. License: GPL-2.0-only (see LICENSE).
//
//   PlayroomNative.exe                     settings window with Play, Convert, Saves and Logs
//   PlayroomNative.exe --play              start the game with the saved settings and wait for it (exit code = game's)
//   PlayroomNative.exe --prepare [--game <dump folder>]
//                                          convert your dump without a window (install.ps1 -Yes), printing
//                                          "progress <0..1> <text>" lines; exit code 0 when it worked
//   --game <dump folder>                   also accepted with --play and by the window: saved as the dump location
//   --page <home|graphics|controls|advanced|about>   open the window on that section
//   --settings <file>                      use another settings file (default: PlayroomNative.settings.json here)
//   --print-env                            print the environment --play would give the game, and exit
//   --unwrap <in> <out>, --prepare-eboot <elf>   the two conversion steps alone (checks of the C# port)
//
// A release package carries a prebuilt runtime in runtime\ (relinker, system libraries, patches, fonts); --prepare
// then converts with it directly (Prepare.cs). In the source repository it runs install.ps1, which builds everything.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace PlayroomNative
{
    // Settings: a flat JSON object of strings, readable and editable by hand and by RecompLauncher.
    sealed class Settings
    {
        public static readonly string[][] Defaults = new string[][] {
            new[] { "dumpDir", "" },
            new[] { "resolution", "auto" },          // auto | <width>x<height>     -> APS5_OUTPUT_RESOLUTION
            new[] { "window", "windowed" },          // windowed | fullscreen | borderless -> ANYPS5_FULLSCREEN
            new[] { "fpsLimit", "0" },               // 0 (none) | 30 | 60 | ...     -> ANYPS5_FPS_LIMIT
            new[] { "presentMode", "Mailbox" },      // Mailbox | Fifo (VSync) | Immediate -> KYTY_PRESENT_MODE
            new[] { "upscaleType", "original" },
            new[] { "dlssMode", "quality" },
            new[] { "frameGeneration", "off" },
            new[] { "upscale", "off" },              // off | fsr | cmaa2 | rcas     -> ANYPS5_UPSCALE
            new[] { "hdr", "0" },                    // 0 | 1                        -> KYTY_HDR
            new[] { "stretch", "0" },                // 0 | 1                        -> KYTY_STRETCH
            new[] { "aspect", "16:9" },              // 16:9 | 16:10 | 21:9 | 21:10 -> game patch, KYTY_STRETCH, PLAYROOM_HUD_ASPECT
            new[] { "memoryMode", "performance" },   // auto | performance | saving  -> KYTY_DIRECT_MEMORY_PAGES=demand when saving (auto: 16 GB PCs)
            new[] { "pipelines", "default" },        // default | 0 | 1 | 2          -> KYTY_ASYNC_PIPELINES
            new[] { "gpu", "" },                     // part of a GPU name, empty = automatic -> ANYPS5_GPU
            new[] { "mouseSensitivity", "4" },       // 0.1 .. 10, written into the keyboard/mouse profile
            new[] { "mouseTouchpad", "1" },          // 1: left-drag with a free cursor swipes the touchpad
            new[] { "mouseGyro", "0" },              // 1: the captured mouse also turns the motion sensor -> ANYPS5_MOUSE_GYRO
            new[] { "mouseGyroScale", "0.5" },       // 0.1 .. 3, strength of that tilt   -> ANYPS5_MOUSE_GYRO_SCALE
            new[] { "touchKey", "Left Alt" },        // held with the mouse captured: the mouse swipes the touchpad -> ANYPS5_MOUSE_TOUCH_KEY
            new[] { "stickGyro", "1" },              // 1: pads without motion sensors: Back + right stick turns it -> ANYPS5_STICK_GYRO
            new[] { "microphone", "" },              // empty: Windows default; else a capture device name -> ANYPS5_AUDIO_IN_DEVICE
            new[] { "rumble", "100" },               // 0 .. 100 %                   -> ANYPS5_RUMBLE
            new[] { "padHaptics", "0" },            // 0 .. 100 %, the DualSense's fine haptics on other pads' motors -> ANYPS5_HAPTICS_RUMBLE
            new[] { "triggerStrength", "66" },       // 0 .. 100 % adaptive trigger effects (PS5 default: Medium) -> ANYPS5_TRIGGER_STRENGTH
            new[] { "tiltDegrees", "45" },           // 10 .. 90, Back + right stick / mouse tilt at full deflection -> ANYPS5_TILT_MAX_DEGREES
            new[] { "padAutoAssign", "1" },          // 1: the controller last connected or used is player 1 -> ANYPS5_PAD_AUTO_ASSIGN
            new[] { "nativeRt", "1" },               // 0: ray tracing emulated in shaders, not on RT cores -> KYTY_NATIVE_RT
            new[] { "language", "auto" },            // auto | console language number -> ANYPS5_LANGUAGE
            new[] { "overlay", "0" },                // 0 | 1 | 2                    -> ANYPS5_OVERLAY
            new[] { "compileNotice", "1" },
            new[] { "trophyNotice", "1" },           // 0 hides the in-game "Trophy unlocked" notice -> ANYPS5_TROPHY_NOTICE          // 0 hides the in-game "Compiling shaders" box -> ANYPS5_COMPILE_NOTICE
            new[] { "record", "0" },
            new[] { "uiLanguage", "auto" },          // launcher language: auto | en | it | ru | fr | es
            new[] { "launcherFullscreen", "0" },
            new[] { "checkUpdates", "1" },           // 1: the launcher looks for a newer release when it starts (Updater.cs)     // 1: the launcher window opens full screen (F11 switches)                 // 1: frame telemetry and session log in Logs\measure_<time>
        };

        public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
        public readonly string Path;

        public Settings(string path)
        {
            Path = path;
            foreach (var pair in Defaults) Values[pair[0]] = pair[1];
            if (!File.Exists(path)) return;
            try
            {
                var parsed = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(path, Encoding.UTF8));
                if (parsed == null) return;
                foreach (var entry in parsed)
                    if (entry.Value != null) Values[entry.Key] = Convert.ToString(entry.Value, CultureInfo.InvariantCulture);
            }
            catch (Exception error)
            {
                throw new InvalidDataException("Cannot read " + path + ": " + error.Message);
            }
        }

        public Settings(Settings source)
        {
            Path = source.Path;
            foreach (var pair in source.Values) Values.Add(pair.Key, pair.Value);
        }

        public string this[string key]
        {
            get { string value; return Values.TryGetValue(key, out value) ? value : ""; }
            set { Values[key] = value ?? ""; }
        }

        public string UpscaleType
        {
            // DLSS only on an NVIDIA RTX card: elsewhere its lower scene size would stay without the upscaler.
            get { return string.Equals(this["upscaleType"].Trim(), "dlss", StringComparison.OrdinalIgnoreCase) && GraphicsCards.DlssCapable(this["gpu"]) ? "dlss" : "original"; }
        }

        // The display aspect ratio the game is widened (or, at 16:10, heightened) to; the HUD stays a centered 16:9.
        public string Aspect
        {
            get
            {
                var aspect = this["aspect"].Trim().Replace('x', ':').Replace('/', ':');
                return aspect == "16:10" || aspect == "21:9" || aspect == "21:10" ? aspect : "16:9";
            }
        }

        // Name of the game patch file Source\patches\PPSA01325-aspect-<key>.toml, or null at 16:9 (no patch).
        public string AspectKey { get { return Aspect == "16:9" ? null : Aspect.Replace(':', 'x'); } }

        // The camera aspect of that patch, for PLAYROOM_HUD_ASPECT (the runtime centers the HUD to 16:9 from it).
        public string AspectValue
        {
            get
            {
                switch (Aspect)
                {
                    case "16:10": return "1.6";
                    case "21:9": return "2.3703704";
                    case "21:10": return "2.1";
                    default: return null;
                }
            }
        }

        public string DlssMode
        {
            get
            {
                var mode = this["dlssMode"].Trim().ToLowerInvariant();
                switch (mode)
                {
                    case "balanced":
                    case "performance":
                    case "ultra-performance":
                        return mode;
                    default:
                        return "quality";
                }
            }
        }

        public string FrameGeneration
        {
            get
            {
                // Frame Generation is held back until NVIDIA's DLSS-G starts in AnyKyty (it fails with 0xbad0000b and
                // turns DLSS off with it); PLAYROOM_FRAME_GENERATION_EXPERIMENTAL=1 still lets a developer try it.
                if (System.Environment.GetEnvironmentVariable("PLAYROOM_FRAME_GENERATION_EXPERIMENTAL") != "1") return "off";
                var mode = this["frameGeneration"].Trim().ToLowerInvariant();
                switch (mode)
                {
                    case "2x":
                    case "3x":
                    case "4x":
                    case "5x":
                    case "6x":
                        return mode;
                    default:
                        return "off";
                }
            }
        }

        public void Save()
        {
            var text = new StringBuilder("{\r\n");
            var keys = Values.Keys.ToList();
            for (int index = 0; index < keys.Count; ++index)
                text.Append("  ").Append(Quote(keys[index])).Append(": ").Append(Quote(Values[keys[index]]))
                    .Append(index + 1 < keys.Count ? ",\r\n" : "\r\n");
            text.Append("}\r\n");
            File.WriteAllText(Path, text.ToString(), new UTF8Encoding(false));
        }

        static string Quote(string value)
        {
            return new JavaScriptSerializer().Serialize(value ?? "");
        }
    }

    static class Game
    {
        public static string Root;      // folder of PlayroomNative.exe (the repository or the release folder)
        public static string GameDir { get { return System.IO.Path.Combine(Root, "Output", "anykyty"); } }
        public static string Exe { get { return System.IO.Path.Combine(GameDir, "AstroPlayroom.exe"); } }
        public static string LogDir { get { return System.IO.Path.Combine(Root, "Logs"); } }
        public static string SaveDir { get { return System.IO.Path.Combine(GameDir, "_sd_mem"); } }
        public const string TitleId = "PPSA01325";
        public const string InputProfile = "anyps5-input." + TitleId + ".ini";

        public static bool Converted { get { return File.Exists(Exe); } }

        // Checks a dump folder or .zar archive (see DumpSource). Returns null when it is a supported dump.
        static string checkedPath, checkedResult;
        static DateTime checkedTime;
        public static string CheckDump(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "No dump chosen.";
            try
            {
                var source = DumpSource.Find(input);
                if (source.Files != null) return CheckParamJson(System.IO.Path.Combine(source.Files, "sce_sys", "param.json"));
                // Archive: read its param.json once per file version (the window checks while the path is typed).
                var stamp = File.GetLastWriteTimeUtc(source.Zar);
                if (checkedPath == source.Zar && checkedTime == stamp) return checkedResult;
                checkedResult = CheckParamJson(source.ParamJsonFromArchive());
                checkedPath = source.Zar;
                checkedTime = stamp;
                return checkedResult;
            }
            catch (RefusedException error) { return error.Message; }
            catch (Exception error) { return "Cannot read the dump: " + error.Message; }
        }

        public static string CheckParamJson(string param)
        {
            if (!File.Exists(param)) return "No sce_sys\\param.json in this dump.";
            try
            {
                var parsed = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(param, Encoding.UTF8));
                object title;
                if (parsed == null || !parsed.TryGetValue("titleId", out title) || Convert.ToString(title) != TitleId)
                    return "This is not Astro's Playroom (" + TitleId + ").";
                object version;
                if (parsed.TryGetValue("contentVersion", out version) && Convert.ToString(version) != "01.905.000")
                    return "Version " + version + " found; only 01.905.000 is supported.";
            }
            catch (Exception error) { return "param.json is unreadable: " + error.Message; }
            return null;
        }

        // Environment for AstroPlayroom.exe from the settings. Values are checked so a typo cannot stop the game.
        public static Dictionary<string, string> Environment(Settings settings, out string telemetryDir)
        {
            var env = new Dictionary<string, string>();
            telemetryDir = null;
            var resolution = settings["resolution"].Trim().ToLowerInvariant();
            if (Regex.IsMatch(resolution, "^[0-9]{3,5}x[0-9]{3,5}$")) env["APS5_OUTPUT_RESOLUTION"] = resolution;
            switch (settings["window"].Trim().ToLowerInvariant())
            {
                case "fullscreen": env["ANYPS5_FULLSCREEN"] = "1"; break;
                case "borderless": env["ANYPS5_FULLSCREEN"] = "borderless"; break;
            }
            // RecompLauncher's Big Picture mode (controller, couch, Steam Deck): a window there would need the keyboard (F11).
            if (!env.ContainsKey("ANYPS5_FULLSCREEN") && System.Environment.GetEnvironmentVariable("RECOMPLAUNCHER_MODE") == "bigpicture")
                env["ANYPS5_FULLSCREEN"] = "1";
            double fps;
            if (double.TryParse(settings["fpsLimit"], NumberStyles.Float, CultureInfo.InvariantCulture, out fps) && fps >= 0.5)
                env["ANYPS5_FPS_LIMIT"] = fps.ToString(CultureInfo.InvariantCulture);
            var present = settings["presentMode"].Trim();
            foreach (var mode in new[] { "Mailbox", "Fifo", "Immediate" })
                if (string.Equals(present, mode, StringComparison.OrdinalIgnoreCase)) env["KYTY_PRESENT_MODE"] = mode;
            env["PLAYROOM_UPSCALE"] = settings.UpscaleType;
            if (settings.UpscaleType == "dlss") env["PLAYROOM_DLSS_MODE"] = settings.DlssMode;
            env["PLAYROOM_FRAME_GENERATION"] = settings.FrameGeneration;
            var upscale = settings["upscale"].Trim().ToLowerInvariant();
            if (upscale == "fsr" || upscale == "cmaa2" || upscale == "rcas") env["ANYPS5_UPSCALE"] = upscale;
            if (settings["hdr"] == "1") env["KYTY_HDR"] = "1";
            // A widened game is a 16:9 picture that the window stretches to the display's shape.
            if (settings["stretch"] == "1" || settings.AspectKey != null) env["KYTY_STRETCH"] = "1";
            if (settings.AspectValue != null) env["PLAYROOM_HUD_ASPECT"] = settings.AspectValue;
            // Saving: the game's memory is mapped when it is first used instead of up front (up to ~6 GB less at the
            // start, a few more small hitches the first time an area is used). "auto" saves on PCs with 16 GB or less.
            if (HostMemory.Saving(settings["memoryMode"])) env["KYTY_DIRECT_MEMORY_PAGES"] = "demand";
            var pipelines = settings["pipelines"].Trim();
            if (pipelines == "0" || pipelines == "1" || pipelines == "2") env["KYTY_ASYNC_PIPELINES"] = pipelines;
            if (!string.IsNullOrWhiteSpace(settings["gpu"])) env["ANYPS5_GPU"] = settings["gpu"].Trim();
            env["ANYPS5_MOUSE_TOUCHPAD"] = settings["mouseTouchpad"] == "0" ? "0" : "1";
            if (settings["mouseGyro"] == "1") env["ANYPS5_MOUSE_GYRO"] = "1";
            double gyroScale;
            if (double.TryParse(settings["mouseGyroScale"], NumberStyles.Float, CultureInfo.InvariantCulture, out gyroScale) && gyroScale > 0)
                env["ANYPS5_MOUSE_GYRO_SCALE"] = Math.Max(0.1, Math.Min(3.0, gyroScale)).ToString("0.0#", CultureInfo.InvariantCulture);
            var touchKey = settings["touchKey"].Trim();
            if (touchKey.Length > 0 && touchKey != "off") env["ANYPS5_MOUSE_TOUCH_KEY"] = touchKey;
            if (settings["stickGyro"] != "0") { env["ANYPS5_STICK_GYRO"] = "1"; env["ANYPS5_STICK_TOUCH"] = "1"; env["ANYPS5_TILT_TOGGLE"] = "1"; }
            // A microphone that is not plugged in now would leave the game without one: use the Windows default then.
            var microphone = settings["microphone"].Trim();
            if (microphone.Length > 0 && Microphones.Names().Contains(microphone)) env["ANYPS5_AUDIO_IN_DEVICE"] = microphone;
            // Slider values may be stored as decimals ("0.0", "66.0") by RecompLauncher: read them as numbers and round.
            int rumble;
            if (Whole(settings["rumble"], out rumble) && rumble >= 0 && rumble < 100) env["ANYPS5_RUMBLE"] = rumble.ToString(CultureInfo.InvariantCulture);
            int padHaptics;
            if (Whole(settings["padHaptics"], out padHaptics))
                env["ANYPS5_HAPTICS_RUMBLE"] = Math.Max(0, Math.Min(100, padHaptics)).ToString(CultureInfo.InvariantCulture);
            int triggerStrength;
            if (Whole(settings["triggerStrength"], out triggerStrength))
                env["ANYPS5_TRIGGER_STRENGTH"] = Math.Max(0, Math.Min(100, triggerStrength)).ToString(CultureInfo.InvariantCulture);
            int tiltDegrees;
            if (Whole(settings["tiltDegrees"], out tiltDegrees) && tiltDegrees != 45)
                env["ANYPS5_TILT_MAX_DEGREES"] = Math.Max(10, Math.Min(90, tiltDegrees)).ToString(CultureInfo.InvariantCulture);
            if (settings["padAutoAssign"] == "0") env["ANYPS5_PAD_AUTO_ASSIGN"] = "0";
            if (settings["nativeRt"] == "0" || GraphicsCards.SoftwareRayTracing(settings["gpu"])) env["KYTY_NATIVE_RT"] = "0";
            var language = settings["language"].Trim().ToLowerInvariant();
            int languageNumber;
            if (language == "auto") env["ANYPS5_LANGUAGE"] = "auto";
            else if (int.TryParse(language, out languageNumber) && languageNumber >= 0 && languageNumber <= 30) env["ANYPS5_LANGUAGE"] = language;
            var overlay = settings["overlay"].Trim();
            if (overlay == "1" || overlay == "2") env["ANYPS5_OVERLAY"] = overlay;
            if (settings["compileNotice"] == "0") env["ANYPS5_COMPILE_NOTICE"] = "0";
            env["ANYPS5_TROPHY_NOTICE"] = "0";   // the launcher shows trophies itself (Toast.cs), in every language
            if (settings["record"] == "1")
            {
                telemetryDir = System.IO.Path.Combine(LogDir, "measure_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture));
                env["APS5_VIDEOOUT_TELEMETRY_DIR"] = telemetryDir;
                env["KYTY_SESSION_LOG"] = System.IO.Path.Combine(telemetryDir, "session.log");
                env["KYTY_PIPELINE_STALL_LOG_MS"] = "16";
                env["KYTY_FRAME_TIMES"] = System.IO.Path.Combine(telemetryDir, "frames.txt");
            }
            return env;
        }

        // The mouse sensitivity lives in the keyboard/mouse profile beside the game; rewrite that one line.
        public static void ApplyInputProfile(Settings settings)
        {
            var profile = System.IO.Path.Combine(GameDir, InputProfile);
            if (!File.Exists(profile)) return;
            double sensitivity;
            if (!double.TryParse(settings["mouseSensitivity"], NumberStyles.Float, CultureInfo.InvariantCulture, out sensitivity)) return;
            sensitivity = Math.Max(0.1, Math.Min(10, sensitivity));
            var line = "MouseSensitivity = " + sensitivity.ToString("0.##", CultureInfo.InvariantCulture);
            var text = File.ReadAllText(profile);
            var updated = Regex.IsMatch(text, @"(?m)^\s*MouseSensitivity\s*=.*$")
                ? Regex.Replace(text, @"(?m)^\s*MouseSensitivity\s*=.*$", line)
                : text.TrimEnd() + "\r\n" + line + "\r\n";
            if (updated != text) File.WriteAllText(profile, updated);
        }

        // The recording folder of the last start (setting record=1), or null.
        public static string LastRecording;

        // Starts the game through cmd.exe so its console output goes to Logs\anykyty_run.log and the game keeps
        // running if the launcher window is closed.
        public static Process Start(Settings settings)
        {
            if (!Converted) throw new InvalidOperationException("The game is not converted yet: press Convert first.");
            Directory.CreateDirectory(LogDir);
            ApplyInputProfile(settings);
            string telemetryDir;
            var env = Environment(settings, out telemetryDir);
            if (settings.UpscaleType == "dlss") env["KYTY_DLSS_FOLDER"] = DlssProfiles.ModelDirectory();
            if (settings.FrameGeneration != "off") env["PLAYROOM_STREAMLINE_DIR"] = DlssProfiles.FrameGenerationDirectory();
            var executable = DlssProfiles.Executable(settings);
            if (telemetryDir != null) Directory.CreateDirectory(telemetryDir);
            LastRecording = telemetryDir;
            var log = System.IO.Path.Combine(telemetryDir ?? LogDir, telemetryDir != null ? "run.log" : "anykyty_run.log");
            var info = new ProcessStartInfo("cmd.exe", "/d /s /c \"\"" + executable + "\" > \"" + log + "\" 2>&1\"");
            info.WorkingDirectory = GameDir;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            foreach (var pair in env) info.EnvironmentVariables[pair.Key] = pair.Value;
            return Process.Start(info);
        }

        // "66", "66.0", "66,0" or "66%" -> 66.
        static bool Whole(string text, out int value)
        {
            value = 0;
            double number;
            var cleaned = (text ?? "").Trim().TrimEnd('%').Trim().Replace(',', '.');
            if (!double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out number) || double.IsNaN(number) || double.IsInfinity(number)) return false;
            value = (int)Math.Round(Math.Max(int.MinValue, Math.Min(int.MaxValue, number)));
            return true;
        }

        public static string ExitMessage(int code)
        {
            switch (unchecked((uint)code))
            {
                case 0: return null;
                case 0xC0000005: return "The game stopped: memory access violation (0xC0000005).";
                case 0xC0000374: return "The game stopped: heap corruption (0xC0000374).";
                case 0xC0000409: return "The game stopped after a fatal error (0xC0000409).";
                case 0xC0000135: return "A required DLL is missing (0xC0000135): convert the game again.";
                default: return "The game stopped with code " + code + " (0x" + unchecked((uint)code).ToString("X8") + ").";
            }
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Game.Root = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            string settingsPath = Path.Combine(Game.Root, "PlayroomNative.settings.json");
            string game = null, page = "home", toastTest = null, reportFolder = null;
            bool updated = false;
            bool play = false, prepare = false, printEnv = false;
            for (int index = 0; index < args.Length; ++index)
            {
                var arg = args[index].ToLowerInvariant();
                if (arg == "--play") play = true;
                else if (arg == "--prepare") prepare = true;
                else if (arg == "--print-env") printEnv = true;
                else if (arg == "--unwrap" && index + 2 < args.Length)
                {
                    try { Console.WriteLine("wrote " + args[index + 2] + ", " + SelfUnwrap.Unwrap(args[index + 1], args[index + 2]) + " bytes"); return 0; }
                    catch (Exception error) { Console.Error.WriteLine("FAIL: " + args[index + 1] + ": " + error.Message); return 2; }
                }
                else if (arg == "--prepare-eboot" && index + 1 < args.Length)
                {
                    try { Console.WriteLine(SelfUnwrap.PrepareEboot(args[index + 1])); return 0; }
                    catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
                }
                else if (arg == "--game" && index + 1 < args.Length) game = args[++index];
                else if (arg == "--page" && index + 1 < args.Length) page = args[++index].ToLowerInvariant();
                else if (arg == "--toast-test" && index + 1 < args.Length) toastTest = args[++index];
                else if (arg == "--updated") updated = true;
                else if (arg == "--install-update" && index + 2 < args.Length)
                {
                    int launcherId;
                    if (!int.TryParse(args[index + 2], NumberStyles.None, CultureInfo.InvariantCulture, out launcherId)) return 2;
                    return Updater.InstallInto(args[index + 1], launcherId);
                }
                else if (arg == "--report" && index + 1 < args.Length) reportFolder = Path.GetFullPath(args[++index]);
                else if (arg == "--settings" && index + 1 < args.Length) settingsPath = Path.GetFullPath(args[++index]);
                else if (arg == "--help" || arg == "/?") { Console.WriteLine("PlayroomNative.exe [--play | --prepare] [--game <dump folder>] [--settings <file>]"); return 0; }
                else { Console.Error.WriteLine("Unknown argument: " + args[index]); return 2; }
            }
            Settings settings;
            try { settings = new Settings(settingsPath); }
            catch (Exception error)
            {
                if (!play && !prepare && !printEnv) MessageBox.Show(error.Message, "PlayroomNative", MessageBoxButtons.OK, MessageBoxIcon.Error);
                else Console.Error.WriteLine(error.Message);
                return 3;
            }
            if (game != null) settings["dumpDir"] = Path.GetFullPath(game);
            if (!File.Exists(settingsPath) || game != null) settings.Save();

            if (reportFolder != null)
            {
                // Writes report.txt for a recording folder again (Logs\measure_<date>) and prints it.
                var report = Recording.Summarize(reportFolder, settings);
                if (report == null) { Console.Error.WriteLine("not a recording folder: " + reportFolder); return 2; }
                Console.Write(File.ReadAllText(report));
                return 0;
            }
            if (toastTest != null)
            {
                // Shows the notice of one trophy (its id) as it appears over the game, then exits.
                L.Use(settings["uiLanguage"]);
                Application.EnableVisualStyles();
                var book = TrophyBook.Load(settings["dumpDir"], L.Code);
                var entry = book != null ? book.Find(int.Parse(toastTest, CultureInfo.InvariantCulture)) : null;
                using (var watcher = new TrophyWatcher(settings))
                {
                    var context = new ApplicationContext();
                    var quit = new System.Windows.Forms.Timer { Interval = 7000 };
                    quit.Tick += delegate { context.ExitThread(); };
                    quit.Start();
                    watcher.Show(entry ?? new TrophyEntry { Id = 0, Grade = 'P', Name = "Test" });
                    Application.Run(context);
                }
                return 0;
            }
            if (printEnv)
            {
                string telemetryDir;
                foreach (var pair in Game.Environment(settings, out telemetryDir)) Console.WriteLine(pair.Key + "=" + pair.Value);
                return 0;
            }
            if (prepare) return Prepare(settings);
            if (play)
            {
                try
                {
                    if (NativePrepare.RuntimeChanged)
                    {
                        // Started by RecompLauncher after an update: the converted game still has the earlier engine.
                        var problem = string.IsNullOrEmpty(settings["dumpDir"]) ? "no dump folder is set" : Game.CheckDump(settings["dumpDir"]);
                        if (problem == null)
                        {
                            Console.WriteLine("The game was converted by an earlier PlayroomNative: converting it again for this version first (a few minutes; your dump is only read).");
                            L.Use(settings["uiLanguage"]);
                            Application.EnableVisualStyles();
                            var code = ConvertWindow.Run(settings["dumpDir"]);
                            if (code != 0) return code;
                        }
                        else Console.Error.WriteLine("The game was converted by an earlier PlayroomNative and cannot be converted again (" + problem + "): starting the earlier conversion.");
                    }
                    if (settings.UpscaleType == "dlss")
                    {
                        try
                        {
                            var folder = DlssProfiles.ModelDirectory();
                            if (DlssProfiles.DevelopmentDll(folder))
                            {
                                Console.Error.WriteLine("runtime\\dlss\\nvngx_dlss.dll is NVIDIA's development DLL: it draws \"DLSS SDK - DO NOT DISTRIBUTE\" over the game.");
                                L.Use(settings["uiLanguage"]);
                                Application.EnableVisualStyles();
                                DlssFix.Offer(null, folder);
                            }
                        }
                        catch (InvalidOperationException) { }
                    }
                    using (var process = Game.Start(settings))
                    {
                        // Trophy notices need a message loop: it runs until the game ends.
                        if (settings["trophyNotice"] != "0")
                        {
                            L.Use(settings["uiLanguage"]);
                            Application.EnableVisualStyles();
                            using (var watcher = new TrophyWatcher(settings))
                            {
                                var context = new ApplicationContext();
                                process.EnableRaisingEvents = true;
                                process.Exited += delegate { context.ExitThread(); };
                                watcher.Start();
                                if (!process.HasExited) Application.Run(context);
                            }
                        }
                        process.WaitForExit();
                        if (settings["record"] == "1")
                        {
                            var report = Recording.Summarize(Game.LastRecording, settings);
                            if (report != null) Console.WriteLine("Performance report: " + report);
                        }
                        var message = Game.ExitMessage(process.ExitCode);
                        if (message != null) Console.Error.WriteLine(message + " Log: Logs\\anykyty_run.log");
                        return process.ExitCode;
                    }
                }
                catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainWindow(settings, page, updated));
            return 0;
        }

        // Headless conversion for RecompLauncher and scripts: with the prebuilt runtime of a release package it converts
        // directly; in the source repository it runs install.ps1 unattended. Either way it prints "progress" lines.
        static int Prepare(Settings settings)
        {
            if (NativePrepare.Available)
            {
                if (string.IsNullOrEmpty(settings["dumpDir"])) { Console.WriteLine("No dump folder: pass --game <folder of your PPSA01325 dump>."); return 1; }
                return NativePrepare.Run(settings["dumpDir"],
                    (fraction, text) => Console.WriteLine("progress " + fraction.ToString("0.00", CultureInfo.InvariantCulture) + " " + text),
                    Console.WriteLine);
            }
            var installer = Path.Combine(Game.Root, "install.ps1");
            if (!File.Exists(installer)) { Console.WriteLine("install.ps1 is missing beside PlayroomNative.exe."); return 1; }
            if (settings["dumpDir"].EndsWith(".zar", StringComparison.OrdinalIgnoreCase))
            { Console.WriteLine("A .zar dump is converted by the release package's PlayroomNative.exe; from source, use the dump folder."); return 1; }
            var problem = string.IsNullOrEmpty(settings["dumpDir"]) ? null : Game.CheckDump(settings["dumpDir"]);
            if (problem != null) { Console.WriteLine(problem + " Choose the folder of your decrypted PPSA01325 dump."); return 1; }
            var arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + installer + "\" -Yes -NoShortcut";
            if (!string.IsNullOrEmpty(settings["dumpDir"])) arguments += " -DumpDir \"" + settings["dumpDir"] + "\"";
            var info = new ProcessStartInfo("powershell.exe", arguments);
            info.UseShellExecute = false;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.CreateNoWindow = true;
            info.WorkingDirectory = Game.Root;
            using (var process = Process.Start(info))
            {
                process.ErrorDataReceived += (sender, e) => { if (e.Data != null) Console.WriteLine(e.Data); };
                process.BeginErrorReadLine();
                string line;
                var step = new Regex(@"^==> (\d+)/(\d+)\s+(.*)$");
                while ((line = process.StandardOutput.ReadLine()) != null)
                {
                    var match = step.Match(line);
                    if (match.Success)
                    {
                        double done = (double.Parse(match.Groups[1].Value) - 1) / double.Parse(match.Groups[2].Value);
                        Console.WriteLine("progress " + done.ToString("0.00", CultureInfo.InvariantCulture) + " " + match.Groups[3].Value);
                    }
                    else Console.WriteLine(line);
                }
                process.WaitForExit();
                if (process.ExitCode == 0) Console.WriteLine("progress 1 Ready");
                return process.ExitCode;
            }
        }
    }

    // NVIDIA's DLSS indicator: a registry value that makes NVIDIA's DLSS write its details in a corner of every game.
    static class NvidiaIndicator
    {
        const string KeyPath = @"SOFTWARE\NVIDIA Corporation\Global\NGXCore";

        public static bool On()
        {
            try
            {
                using (var root = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64))
                using (var key = root.OpenSubKey(KeyPath))
                {
                    var value = key == null ? null : key.GetValue("ShowDlssIndicator");
                    return value is int && (int)value != 0;
                }
            }
            catch (Exception) { return false; }
        }

        // Writes 0 with reg.exe started as administrator (Windows shows its consent prompt); true when it is off after.
        public static bool SwitchOff()
        {
            try
            {
                var info = new ProcessStartInfo(System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.System), "reg.exe"),
                    "add \"HKLM\\" + KeyPath + "\" /v ShowDlssIndicator /t REG_DWORD /d 0 /f /reg:64");
                info.UseShellExecute = true;
                info.Verb = "runas";
                info.WindowStyle = ProcessWindowStyle.Hidden;
                using (var process = Process.Start(info)) process.WaitForExit();
            }
            catch (Exception) { }   // the consent prompt was declined
            return !On();
        }
    }
}
