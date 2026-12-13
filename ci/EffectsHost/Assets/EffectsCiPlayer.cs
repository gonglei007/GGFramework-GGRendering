using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GGFramework.GGRendering.Effects;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public sealed class EffectsCiPlayer : MonoBehaviour
{
    private readonly List<string> assertions = new() { "SUCCESS" };
    private string report;
    private string output;

    private void Awake()
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "--effects-report");
        if (index < 0 || index == args.Length - 1)
        {
            enabled = false;
            Application.Quit(2);
            return;
        }

        report = Path.GetFullPath(args[index + 1]);
        output = Path.GetDirectoryName(report);
        Directory.CreateDirectory(output);
        Application.runInBackground = true;
        Screen.SetResolution(800, 600, FullScreenMode.Windowed);
        Application.logMessageReceived += OnLog;
    }

    private void OnLog(string message, string stack, LogType type)
    {
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
        {
            File.WriteAllText(report, "FAIL: " + message + Environment.NewLine);
            Application.Quit(1);
        }
    }

    private IEnumerator Start()
    {
        Require(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "D3D11 graphics device is active");
        var lens = new GameObject("Perspective camera").AddComponent<Camera>();
        lens.transform.position = new Vector3(0, 0, -10);
        lens.clearFlags = CameraClearFlags.SolidColor;
        lens.backgroundColor = new Color(.17f, .34f, .62f, 1f);
        lens.fieldOfView = 61;
        var camera = lens.gameObject.AddComponent<CameraEffects>();
        var canvas = new GameObject("Screen Space - Overlay").AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var marker = new GameObject("UGUI marker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
        marker.transform.SetParent(canvas.transform, false);
        marker.rectTransform.anchorMin = marker.rectTransform.anchorMax = new Vector2(.87f, .2f);
        marker.rectTransform.anchoredPosition = Vector2.zero;
        marker.rectTransform.sizeDelta = new Vector2(60, 60);
        marker.color = Color.green;
        var overlay = gameObject.AddComponent<ScreenEffects>();
        // Wait for the splash fade and window resize to leave the actual scene pixels visible.
        Color sky = default;
        Color ui = default;
        bool baselineReady = false;
        double deadline = Time.unscaledTimeAsDouble + 10;
        while (!baselineReady && Time.unscaledTimeAsDouble < deadline)
        {
            yield return new WaitForSecondsRealtime(.1f);
            yield return new WaitForEndOfFrame();
            using var baseline = new Capture();
            sky = baseline.Center;
            ui = baseline.Ui;
            baselineReady = Matches(sky, lens.backgroundColor) && Matches(ui, marker.color);
            if (baselineReady) baseline.Save(output, "00-baseline");
        }
        Require(baselineReady, "Camera and UGUI marker render before effects");

        var texture = Texture2D.whiteTexture;
        var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f, texture.width);
        var prefab = new GameObject("Green pulse prefab");
        prefab.SetActive(false);
        var source = prefab.AddComponent<SpriteRenderer>();
        source.sprite = sprite;
        source.color = new Color(.05f, 1, .08f, 1);
        prefab.AddComponent<SpritePulse>();
        var effect = gameObject.AddComponent<EffectPlayer>();
        effect.Initialize(_ => Task.FromResult(new EffectPrefabLease(prefab)));
        var pending = effect.PlayAsync("pulse", Vector3.zero, Quaternion.identity, 5);
        while (!pending.IsCompleted) yield return null;
        var play = pending.GetAwaiter().GetResult();
        var instance = play.Instance;
        var renderer = instance.GetComponent<SpriteRenderer>();
        yield return new WaitForEndOfFrame();
        using (var active = new Capture(output, "01-sprite"))
            Require(active.Center.g > sky.g + .25f && active.Center.g > active.Center.b + .25f, "2D sprite changes the rendered center pixel");
        yield return new WaitForSecondsRealtime(.16f);
        Require(instance.transform.localScale.x > 1.1f && renderer.color.a < .9f, "Sprite expands and fades during playback");
        play.Stop();
        Require(effect.CountIdle("pulse") == 1 && instance.transform.localScale == Vector3.one && renderer.color == source.color, "Stopping resets the sprite and returns it to the pool");
        var replayPending = effect.PlayAsync("pulse", Vector3.zero, Quaternion.identity, 5);
        while (!replayPending.IsCompleted) yield return null;
        var replay = replayPending.GetAwaiter().GetResult();
        Require(replay.Instance == instance, "Replaying reuses the same 2D instance");
        replay.Stop();

        overlay.Flash(Color.red, 1.5f);
        yield return new WaitForEndOfFrame();
        using (var flash = new Capture(output, "02-flash"))
            Require(flash.Center.r > sky.r + .4f && flash.Ui.r > ui.r + .4f && flash.Ui.g < ui.g - .4f, "Flash covers the scene and UGUI marker");
        overlay.VignettePulse(Color.red, 1.1f);
        yield return new WaitForSecondsRealtime(.48f);
        yield return new WaitForEndOfFrame();
        using (var vignette = new Capture(output, "03-vignette"))
            Require(vignette.Corner.r > sky.r + .25f && Mathf.Abs(vignette.Center.r - sky.r) < .08f, "Vignette renders at the corners and keeps the center clear");
        overlay.FadePulse(Color.black, 1.1f);
        yield return new WaitForSecondsRealtime(.48f);
        yield return new WaitForEndOfFrame();
        using (var fade = new Capture(output, "04-fade"))
            Require(fade.Center.b < sky.b - .28f && fade.Ui.g < ui.g - .4f, "Fade covers the scene and UGUI marker");
        overlay.Stop();
        yield return new WaitForEndOfFrame();
        using (var cleared = new Capture(output, "05-cleared"))
            Require(Matches(cleared.Center, sky) && Matches(cleared.Ui, ui), "Stopping the overlay restores the original pixels");

        var rest = lens.transform.localPosition;
        Time.timeScale = 0;
        camera.Shake(.25f, .8f);
        camera.PunchZoom(.3f, .8f);
        yield return new WaitForSecondsRealtime(.25f);
        Require(!lens.orthographic && lens.fieldOfView < 58 && lens.transform.localPosition != rest, "Perspective shake and zoom run at timeScale zero");
        yield return new WaitForSecondsRealtime(.67f);
        Require(!camera.IsZooming && !camera.IsShaking && Mathf.Abs(lens.fieldOfView - 61) < .01f && lens.transform.localPosition == rest,
            "Perspective FOV and position restore at the end");
        camera.PunchZoom(.3f, 1.4f);
        yield return new WaitForSecondsRealtime(.25f);
        Require(lens.fieldOfView < 58, "Perspective zoom starts again");
        camera.Stop();
        Require(Mathf.Abs(lens.fieldOfView - 61) < .01f, "Perspective FOV restores on explicit stop");
        camera.PunchZoom(.3f, 1.4f);
        yield return new WaitForSecondsRealtime(.25f);
        Require(lens.fieldOfView < 58, "Perspective zoom is active before disabling");
        camera.enabled = false;
        Require(Mathf.Abs(lens.fieldOfView - 61) < .01f, "Perspective FOV restores on disable");
        Time.timeScale = 1;
        yield return VerifyCleanup(prefab);
        File.WriteAllLines(report, assertions);
        Application.Quit(0);
    }

    private sealed class LeaseProbe : IDisposable
    {
        public int Releases;
        public Exception Failure;
        public void Dispose()
        {
            Releases++;
            if (Failure != null) throw Failure;
        }
    }

    private IEnumerator VerifyCleanup(GameObject prefab)
    {
        var scope = new GameObject("Cleanup probe").AddComponent<EffectPlayer>();
        var broken = new LeaseProbe { Failure = new InvalidOperationException("injected failure") };
        var healthy = new LeaseProbe();
        scope.Initialize(key => Task.FromResult(new EffectPrefabLease(prefab, key == "active" ? broken : healthy)));
        var active = scope.PlayAsync("active", Vector3.zero, Quaternion.identity, 5).GetAwaiter().GetResult();
        var stopped = scope.PlayAsync("idle", Vector3.zero, Quaternion.identity, 5).GetAwaiter().GetResult();
        var playing = active.Instance;
        var idle = stopped.Instance;
        stopped.Stop();
        AggregateException failure = null;
        try { scope.Clear(); }
        catch (AggregateException error) { failure = error; }
        scope.Clear();
        Require(failure?.InnerExceptions.Count == 1 && failure.InnerException == broken.Failure &&
            broken.Releases == 1 && healthy.Releases == 1, "A failed lease does not block or repeat other releases");
        yield return null;
        Require(!active.IsPlaying && scope.ActiveCount == 0 && scope.CountIdle("idle") == 0 && !playing && !idle,
            "Cleanup destroys active and idle instances despite a failed lease");
        Destroy(scope.gameObject);
    }

    private static bool Matches(Color actual, Color expected) =>
        Mathf.Abs(actual.r - expected.r) < .03f &&
        Mathf.Abs(actual.g - expected.g) < .03f &&
        Mathf.Abs(actual.b - expected.b) < .03f;

    private void OnDestroy() => Application.logMessageReceived -= OnLog;

    private void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        assertions.Add("PASS: " + message);
    }

    private sealed class Capture : IDisposable
    {
        private readonly Texture2D pixels;
        public Color Center => At(.5f, .5f);
        public Color Ui => At(.87f, .2f);
        public Color Corner => At(.97f, .97f);

        public Capture(string output, string name) : this() => Save(output, name);

        public Capture()
        {
            var saved = RenderTexture.active;
            pixels = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            RenderTexture.active = null;
            pixels.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
            RenderTexture.active = saved;
        }

        public void Save(string output, string name) =>
            File.WriteAllBytes(Path.Combine(output, name + ".png"), pixels.EncodeToPNG());

        private Color At(float x, float y) => pixels.GetPixel((int)(x * pixels.width), (int)(y * pixels.height));
        public void Dispose() => UnityEngine.Object.Destroy(pixels);
    }
}
