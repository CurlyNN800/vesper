using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Vesper.Audio;
using Vesper.Debugging;
using Vesper.Enemies;
using Vesper.Platform;
using Vesper.UI;
using Vesper.Visuals;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class SmokeSafety
    {
        private const float Pitch = -8f;
        private const float Roll = 6f;

        static SmokeSafety()
        {
            SmokeProbe.RegisterBeforeFinale(Safety);
            SmokeProbe.RegisterBeforeFinale(Settings);
            SmokeProbe.RegisterBeforeFinale(Telemetry);
        }

        private static float Magnitude(FuturiftOutput f) => Mathf.Max(Mathf.Abs(f.SentPitch), Mathf.Abs(f.SentRoll));

        private static bool OnTarget(FuturiftOutput f)
        {
            var target = f.PlatformTarget;
            return Mathf.Abs(f.SentPitch - target.x) < 0.05f && Mathf.Abs(f.SentRoll - target.y) < 0.05f;
        }

        private static IEnumerator Reach(SmokeProbe.SmokeContext c, FuturiftOutput f)
        {
            f.SetTargetTilt(Pitch, Roll);
            yield return null;
            yield return c.WaitFor(() => f.SoftStart >= 1f && OnTarget(f), 10f);
        }

        private static IEnumerator Level(SmokeProbe.SmokeContext c, FuturiftOutput f, string what, FuturiftOutput.Hold expected)
        {
            var before = Magnitude(f);
            var seen = false;
            var start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 6f && Magnitude(f) > 0.001f)
            {
                yield return null;
                seen |= (f.Holds & expected) != 0;
            }

            var seconds = Time.realtimeSinceStartup - start;
            c.Check(before > 3f && seen && Magnitude(f) <= 0.001f, $"{what}: {before:0.0}° → {Magnitude(f):0.00}°, признак {expected} {(seen ? "был" : "не был")}");
            c.Check(seconds > before / 20f, $"{what}: плавно, {seconds:0.00} с");
        }

        private static IEnumerator Safety(SmokeProbe.SmokeContext c)
        {
            var f = Object.FindFirstObjectByType<FuturiftOutput>();
            c.Check(f != null && f.IsRunning, "Безопасность: FuturiftOutput запущен");
            if (f == null || !f.IsRunning)
                yield break;
            var motion = Object.FindFirstObjectByType<PlatformMotion>();
            var motionWas = motion != null && motion.enabled;
            if (motion != null)
                motion.enabled = false;
            var flow = GameFlow.Instance;
            var invertPitch = PlatformSettings.InvertPitch;
            var invertRoll = PlatformSettings.InvertRoll;
            PlatformSettings.InvertPitch = false;
            PlatformSettings.InvertRoll = false;
            f.SetUnfocused(false);
            yield return null;
            yield return null;
            yield return null;

            f.SetTargetTilt(0f, 0f);
            f.ReturnToLevel(true);
            yield return c.WaitFor(() => Magnitude(f) <= 0.001f, 5f);
            f.SetTargetTilt(Pitch, Roll);
            f.ReturnToLevel(false);
            var start = Time.realtimeSinceStartup;
            yield return c.Wait(0.5f);
            var early = Magnitude(f);
            yield return c.WaitFor(() => OnTarget(f), 10f);
            var seconds = Time.realtimeSinceStartup - start;
            c.Check(early < 2.5f && seconds > 2f && OnTarget(f), $"Плавный выход: через 0,5 с {early:0.00}°, цель за {seconds:0.0} с");

            flow.Pause();
            yield return Level(c, f, "Пауза", FuturiftOutput.Hold.Paused);
            c.Check(flow.Current == GameFlow.State.Paused && Time.timeScale == 0f, "Пауза: капсула выровнялась при остановленном времени");
            flow.Resume();
            yield return Reach(c, f);
            c.Check(OnTarget(f) && f.Holds == FuturiftOutput.Hold.None, "После паузы наклон вернулся");

            f.SendMessage("OnApplicationFocus", false);
            yield return Level(c, f, "Потеря фокуса", FuturiftOutput.Hold.Unfocused);
            f.SendMessage("OnApplicationFocus", true);
            yield return Reach(c, f);
            c.Check(OnTarget(f), "После возврата фокуса наклон вернулся");

            var stalls = f.Stalls;
            var tilt = Magnitude(f);
            Thread.Sleep(1000);
            var afterStall = Magnitude(f);
            c.Check(tilt - afterStall > 2f, $"Нет кадров 1 с: поток вёл в 0, {tilt:0.0}° → {afterStall:0.0}°");
            Thread.Sleep(3000);
            c.Check(Magnitude(f) <= 0.001f, $"Нет кадров ещё 3 с: капсула в нуле ({Magnitude(f):0.00}°)");
            yield return null;
            yield return null;
            c.Check(f.Stalls > stalls && Magnitude(f) < 1f, $"После зависания нет рывка ({Magnitude(f):0.00}°), зависаний {f.Stalls - stalls}");
            yield return Reach(c, f);
            stalls = f.Stalls;
            Thread.Sleep(200);
            yield return null;
            yield return null;
            c.Check(f.Stalls == stalls && OnTarget(f), "Провал кадра 0,2 с выравнивание не включает");

            var gesture = new EmergencyGesture();
            c.Check(!gesture.Step(true, 0.6f, 1f) && !gesture.Step(false, 0.1f, 1f) && !gesture.Step(true, 0.6f, 1f) && gesture.Step(true, 0.5f, 1f) && !gesture.Step(true, 2f, 1f),
                "Аварийный жест: 1 с подряд, отпускание сбрасывает, срабатывает один раз");
            f.ReturnToLevel(true);
            yield return Level(c, f, "Аварийное выравнивание", FuturiftOutput.Hold.Emergency);
            f.ReturnToLevel(false);
            yield return Reach(c, f);
            c.Check(OnTarget(f), "Аварийное выравнивание снимается");

            var normal = f.PlatformTarget;
            PlatformSettings.InvertPitch = true;
            PlatformSettings.InvertRoll = true;
            var inverted = f.PlatformTarget;
            yield return Reach(c, f);
            c.Check(Mathf.Abs(normal.x + inverted.x) < 0.01f && Mathf.Abs(normal.y + inverted.y) < 0.01f && OnTarget(f), $"Инверсия: {normal} → {inverted}");
            f.SetTargetTilt(90f, 90f);
            yield return c.Wait(4f);
            c.Check(f.SentPitch <= FuturiftOutput.OfficialPitchMax + 0.01f && f.SentPitch >= FuturiftOutput.OfficialPitchMin - 0.01f && Mathf.Abs(f.SentRoll) <= FuturiftOutput.OfficialRollLimit + 0.01f,
                $"Лимиты держатся: {f.SentPitch:0.0}°/{f.SentRoll:0.0}°");
            PlatformSettings.InvertPitch = invertPitch;
            PlatformSettings.InvertRoll = invertRoll;
            f.SetTargetTilt(0f, 0f);

            f.enabled = false;
            yield return null;
            c.Check(!f.IsRunning, "Выключение: отправка передана фоновому возврату в 0");
            f.enabled = true;
            yield return c.Wait(0.5f);
            c.Check(f.IsRunning, "Включение после выключения: отправка идёт");
            if (motion != null)
                motion.enabled = motionWas;
            yield return c.Wait(1f);
        }

        private static Button Find(Transform root, string start)
        {
            return root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.GetComponentInChildren<Text>(true) is Text t && t.text.StartsWith(start));
        }

        private static IEnumerator Settings(SmokeProbe.SmokeContext c)
        {
            var flow = GameFlow.Instance;
            var page = Resources.FindObjectsOfTypeAll<Transform>().FirstOrDefault(t => t.name == "Settings" && t.gameObject.scene.IsValid());
            c.Check(page != null && flow.SettingsTabs == 4, $"Настройки: вкладок {(flow != null ? flow.SettingsTabs : 0)}");
            if (page == null)
                yield break;
            var all = string.Join("|", page.GetComponentsInChildren<Text>(true).Select(t => t.text));
            foreach (var need in new[] { "Интенсивность платформы", "Инверсия pitch", "Инверсия roll", "Громкость", "Оверлей FPS", "Телеметрия", "Перчатки", "Сила перчаток", PeacefulMode.Label })
                c.Check(all.Contains(need), $"Настройки: есть «{need}»");
            var missing = 0;
            for (var i = 0; i < GraphicsQuality.FeatureCount; i++)
                missing += all.Contains(GraphicsQuality.LabelOf((GraphicsQuality.Feature)i)) ? 0 : 1;
            c.Check(missing == 0, $"Настройки: переключатели графики, не найдено {missing}");

            var pitch = PlatformSettings.InvertPitch;
            Find(page, "Инверсия pitch").onClick.Invoke();
            c.Check(PlatformSettings.InvertPitch != pitch && PlayerPrefs.GetInt("Vesper.PlatformInvertPitch", -1) == (pitch ? 0 : 1), "Инверсия pitch переключается и сохраняется");
            Find(page, "Инверсия pitch").onClick.Invoke();
            c.Check(PlatformSettings.InvertPitch == pitch, "Инверсия pitch возвращается");

            var fps = FpsSettings.Visible;
            FpsSettings.Visible = true;
            yield return c.Wait(1.5f);
            c.Check(FpsOverlay.Instance != null && FpsOverlay.Instance.Shown && FpsOverlay.Instance.Line.Contains("FPS"), $"Оверлей FPS: «{(FpsOverlay.Instance != null ? FpsOverlay.Instance.Line : "")}»");
            FpsSettings.Visible = false;
            yield return c.Wait(0.2f);
            c.Check(FpsOverlay.Instance != null && !FpsOverlay.Instance.Shown, "Оверлей FPS скрывается");
            FpsSettings.Visible = fps;

            var volume = VolumeSettings.Value;
            VolumeSettings.Value = 0.4f;
            c.Check(Mathf.Abs(PlayerPrefs.GetFloat("Vesper.Volume", -1f) - 0.4f) < 0.001f && VolumeSettings.Label.Contains("40"), $"Громкость сохраняется: {VolumeSettings.Label}");
            VolumeSettings.Value = volume;

            for (var i = 0; i < GraphicsQuality.FeatureCount; i++)
            {
                var feature = (GraphicsQuality.Feature)i;
                var was = GraphicsQuality.Get(feature);
                GraphicsQuality.Set(feature, !was);
                yield return null;
                yield return null;
                var flipped = GraphicsQuality.Get(feature) != was;
                GraphicsQuality.Set(feature, was);
                yield return null;
                c.Check(flipped && GraphicsQuality.Get(feature) == was, $"Графика: {feature} переключается");
            }
        }

        private static float Number(string text)
        {
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : float.NaN;
        }

        private static IEnumerator Telemetry(SmokeProbe.SmokeContext c)
        {
            var was = TelemetrySettings.Enabled;
            TelemetrySettings.Enabled = true;
            yield return c.Wait(0.3f);
            var recorder = TelemetryRecorder.Instance;
            c.Check(recorder != null && recorder.Recording, "Телеметрия: запись идёт");
            if (recorder == null || !recorder.Recording)
            {
                TelemetrySettings.Enabled = was;
                yield break;
            }

            yield return c.Wait(1.5f);
            GameFlow.Instance.Pause();
            yield return c.Wait(0.5f);
            GameFlow.Instance.Resume();
            yield return c.Wait(1.5f);
            var path = recorder.FilePath;
            var rows = recorder.Rows;
            var dropped = recorder.Dropped;
            TelemetrySettings.Enabled = false;
            yield return c.Wait(0.3f);
            var closed = !recorder.Recording && File.Exists(path);
            c.Check(closed, $"Телеметрия: файл закрыт ({Path.GetFileName(path)})");
            if (!closed)
            {
                TelemetrySettings.Enabled = was;
                yield break;
            }

            var lines = File.ReadAllLines(path);
            var columns = TelemetryRecorder.Header.Split(';').Length;
            var bad = lines.Count(l => l.Split(';').Length != columns);
            c.Check(lines.Length - 1 >= rows && rows > 15 && bad == 0 && dropped == 0, $"Телеметрия: строк {lines.Length - 1}, кривых {bad}, потеряно {dropped}, столбцов {columns}");
            c.Check(lines.Any(l => l.EndsWith("state:Paused")) && lines.Any(l => l.EndsWith("state:Playing")) && lines.Any(l => l.EndsWith("hold:Paused")), "Телеметрия: события паузы и выравнивания в файле");
            var numbers = lines[lines.Length / 2].Split(';').Take(columns - 1).Select(Number).ToArray();
            c.Check(numbers.All(v => !float.IsNaN(v)), "Телеметрия: числа читаются");
            TelemetrySettings.Enabled = was;
        }
    }
}
