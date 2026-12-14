using System.Collections;
using System.Collections.Generic;
using System.IO;
using JumpBit;
using JumpBit.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>실제 장면에서 키패드 신호를 넣어 한 곡을 끝까지 돌린다(약 65초).</summary>
public class GamePlayTests
{
    static readonly Key[] Numpad =
    {
        Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5,
        Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9,
    };

    InputSettings.BackgroundBehavior _background;
    InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
    Keyboard _keyboard;

    [SetUp]
    public void SetUp()
    {
        // 창에 포커스가 없어도 시험 키 입력을 받게 한다.
        _background = InputSystem.settings.backgroundBehavior;
        _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _keyboard = InputSystem.AddDevice<Keyboard>("TestKeyboard");
        AudioListener.volume = 0;
    }

    [TearDown]
    public void TearDown()
    {
        InputSystem.RemoveDevice(_keyboard);
        InputSystem.settings.backgroundBehavior = _background;
        InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
        AudioListener.volume = 1;
    }

    void Press(int pad) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Numpad[KeypadInput.NumpadOf(pad) - 1]));
    void Release() => InputSystem.QueueStateEvent(_keyboard, new KeyboardState());

    IEnumerator Tap(Key key)
    {
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
        yield return null;
        yield return null;
        Release();
        yield return null;
    }

    const int FrameW = 160, FrameH = 120;

    /// <summary>무늬가 있는 회색 바닥. foot 칸이 있으면 그 칸 안쪽을 어둡게 칠한다(발).</summary>
    static Color32[] Frame(JumpBit.Core.FloorMapping m, int foot = 0)
    {
        var pixels = new Color32[FrameW * FrameH];
        Vector2[] quad = null;
        if (foot > 0)
        {
            double u0 = (foot - 1) % 3 / 3.0, v0 = (foot - 1) / 3 / 3.0, s = 1 / 3.0;
            Vector2 P(double u, double v) { var p = m.ToImage(u, v); return new Vector2((float)p.X * FrameW, (float)p.Y * FrameH); }
            quad = new[] { P(u0, v0), P(u0 + s, v0), P(u0 + s, v0 + s), P(u0, v0 + s) };
        }
        for (int y = 0; y < FrameH; y++)
            for (int x = 0; x < FrameW; x++)
            {
                byte g = (byte)(110 + (x * 7 + y * 13) % 40);
                if (quad != null && Inside(quad, new Vector2(x + 0.5f, y + 0.5f))) g = 20;
                pixels[y * FrameW + x] = new Color32(g, g, g, 255);
            }
        return pixels;
    }

    static bool Inside(Vector2[] quad, Vector2 p)
    {
        int sign = 0;
        for (int i = 0; i < 4; i++)
        {
            var a = quad[i]; var b = quad[(i + 1) % 4];
            float cross = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
            int s = cross > 0 ? 1 : cross < 0 ? -1 : 0;
            if (s == 0) continue;
            if (sign == 0) sign = s; else if (s != sign) return false;
        }
        return true;
    }

    [UnityTest]
    public IEnumerator 카메라로_밟은_칸을_찾는다()
    {
        SceneManager.LoadScene("Game");
        yield return null;
        yield return null;
        var game = Object.FindFirstObjectByType<GameController>();
        var cam = game.CameraPad;
        cam.SaveSettings = false; // 사용자의 저장된 카메라 설정을 건드리지 않는다.
        cam.UseDevices = false;   // PC 에 있는 실제 카메라 영상이 끼어들지 않게 한다.
        cam.StopCamera();

        // 칸 맞추기 화면에서 네 모서리를 찍는다. 휴대폰을 비스듬히 둔 것처럼 먼 쪽(위)이 좁다.
        yield return Tap(Key.Tab);
        Assert.IsTrue(game.CameraSetup.IsOpen, "Tab 으로 칸 맞추기 화면을 연다");
        var corners = new[] { new Vector2(0.3f, 0.85f), new Vector2(0.7f, 0.85f), new Vector2(0.9f, 0.1f), new Vector2(0.1f, 0.1f) };
        foreach (var c in corners) game.CameraSetup.ClickDisplay(c);
        Assert.IsTrue(cam.Calibrated, "네 모서리를 찍으면 칸 맞추기가 끝난다");
        for (int i = 0; i < 4; i++) Assert.AreEqual(corners[i], cam.Corners[i]);
        var m = cam.Mapping;

        var steps = new System.Collections.Generic.List<(int Pad, double Time)>();
        cam.Stepped += (pad, time) => steps.Add((pad, time));
        var floor = Frame(m);
        cam.ProcessFrame(floor, FrameW, FrameH, 10);
        cam.ProcessFrame(floor, FrameW, FrameH, 10.03);
        cam.ProcessFrame(Frame(m, 5), FrameW, FrameH, 10.06);
        yield return null;
        Assert.AreEqual(1, steps.Count, "5번 칸을 밟음");
        Assert.AreEqual(5, steps[0].Pad);
        Assert.AreEqual(10.06 - cam.Latency, steps[0].Time, 1e-9, "카메라 지연만큼 앞당긴 시각");
        Assert.AreEqual(GameState.Ready, game.State, "칸 맞추기 중에는 5번을 밟아도 곡이 시작되지 않는다");
        yield return Capture("6-camera-setup");

        cam.ProcessFrame(Frame(m, 5), FrameW, FrameH, 10.09);
        Assert.AreEqual(1, steps.Count, "계속 서 있으면 다시 알리지 않는다");
        cam.ProcessFrame(floor, FrameW, FrameH, 10.12);

        yield return Tap(Key.Escape);
        Assert.IsFalse(game.CameraSetup.IsOpen, "Esc 로 닫는다");
        Assert.IsTrue(game.Preview.isPlaying, "칸 맞추기를 닫아도 곡 선택 화면 그대로");

        var before = game.CurrentSong;
        cam.ProcessFrame(Frame(m, 6), FrameW, FrameH, 10.15);
        yield return null;
        Assert.AreEqual(6, steps[1].Pad);
        Assert.AreNotSame(before, game.CurrentSong, "카메라로 6번을 밟으면 다음 곡으로 넘어간다");
        cam.ProcessFrame(floor, FrameW, FrameH, 10.18);
        cam.ProcessFrame(Frame(m, 5), FrameW, FrameH, 10.21);
        yield return null;
        Assert.AreEqual(GameState.Playing, game.State, "카메라로 5번을 밟으면 곡이 시작된다");
        game.Music.Stop();
    }

    [UnityTest]
    public IEnumerator Esc와_F_키()
    {
        SceneManager.LoadScene("Game");
        yield return null;
        yield return null;
        var game = Object.FindFirstObjectByType<GameController>();
        bool quit = false;
        game.QuitRequested += () => quit = true;

        Assert.IsFalse(game.View.FloorOnMain);
        yield return Tap(Key.F);
        Assert.IsTrue(game.View.FloorOnMain, "F 로 바닥 화면만 띄운다");
        Assert.IsTrue(game.View.FloorCamera.enabled);
        yield return Capture("5-floor", game.View.FloorCamera);
        yield return Tap(Key.F);
        Assert.IsFalse(game.View.FloorOnMain, "F 를 다시 누르면 돌아온다");

        yield return Tap(Key.Numpad5);
        Assert.AreEqual(GameState.Playing, game.State);
        yield return Tap(Key.Escape);
        Assert.AreEqual(GameState.Ready, game.State, "곡 중에 Esc 는 곡 선택으로");
        Assert.IsFalse(game.Music.isPlaying, "곡을 멈춘다");
        Assert.IsTrue(game.Preview.isPlaying, "미리듣기를 다시 튼다");

        yield return Tap(Key.Escape);
        Assert.IsFalse(quit, "곡 선택 화면에서 Esc 한 번은 종료하지 않는다");
        float previewTime = game.Preview.time;
        yield return Tap(Key.Escape);
        Assert.IsTrue(quit, "2초 안에 한 번 더 누르면 종료한다");
        Assert.GreaterOrEqual(game.Preview.time, previewTime, "종료 확인 문구를 띄워도 미리듣기는 처음으로 돌아가지 않는다");
    }

    [UnityTest]
    public IEnumerator 곡을_고르고_시작한다()
    {
        SceneManager.LoadScene("Game");
        yield return null;
        yield return null;
        var game = Object.FindFirstObjectByType<GameController>();
        Assert.AreEqual(2, game.SongCount);
        Assert.AreEqual("첫 걸음", game.Chart.Title, "BPM 이 낮은 곡이 먼저 나온다");
        Assert.IsTrue(game.Preview.isPlaying, "곡 선택 화면에서 미리듣기를 튼다");
        Assert.AreEqual("FirstStep", game.Preview.clip.name);
        Assert.AreEqual(30.545f, game.Preview.time, 0.5f, "채보의 preview 시각부터 튼다");
        yield return new WaitForSecondsRealtime(0.3f);
        Assert.Greater(game.Preview.volume, 0f, "페이드인으로 소리가 커진다");

        IEnumerator Step(int pad)
        {
            Press(pad);
            yield return null;
            yield return null;
            Release();
            yield return null;
        }

        yield return Step(6);
        Assert.AreEqual("두근두근", game.Chart.Title);
        Assert.AreEqual("Heartbeat", game.Preview.clip.name, "고른 곡으로 미리듣기를 바꾼다");
        Assert.AreEqual(29.09f, game.Preview.time, 0.5f);
        yield return Capture("0-select");
        yield return Step(6);
        Assert.AreEqual("첫 걸음", game.Chart.Title, "끝에서 처음으로 돌아간다");
        yield return Step(4);
        Assert.AreEqual("두근두근", game.Chart.Title, "처음에서 끝으로 돌아간다");
        Assert.AreEqual(GameState.Ready, game.State);

        yield return Step(5);
        Assert.AreEqual(GameState.Playing, game.State);
        Assert.AreEqual("Heartbeat", game.Music.clip.name, "고른 곡의 음악을 튼다");
        Assert.IsFalse(game.Preview.isPlaying, "시작하면 미리듣기를 멈춘다");
        Assert.AreEqual(124, game.Chart.Notes.Count);
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator 한_곡을_끝까지_플레이한다()
    {
        SceneManager.LoadScene("Game");
        yield return null;
        yield return null;
        var game = Object.FindFirstObjectByType<GameController>();
        Assert.AreEqual(GameState.Ready, game.State);
        yield return Capture("1-ready");

        Press(1);
        yield return null;
        yield return null;
        Assert.AreEqual(GameState.Ready, game.State, "가운데 칸으로만 시작한다");
        Release();
        yield return null;
        Press(5);
        yield return null;
        yield return null;
        Assert.AreEqual(GameState.Playing, game.State);
        Release();

        var judged = new List<Judgement>();
        game.Judged += judged.Add;
        var music = game.Music;
        var notes = game.Chart.Notes;
        double maxDrift = 0;
        bool captured = false;

        // 노트 번호를 5로 나눈 나머지: 3이면 0.11초 늦게(Good), 4면 밟지 않음(Miss), 나머지는 제때(Perfect).
        // 장면에 넣은 입력 지연 보정값만큼 더 늦게 눌러야 판정 오차가 위와 같아진다.
        for (int i = 0; i < notes.Count; i++)
        {
            double delay = (i % 5 == 3 ? 0.11 : 0) + game.InputLatency;
            while (game.SongTime < notes[i].Time + delay)
            {
                if (music.isPlaying && game.SongTime > 1)
                    maxDrift = System.Math.Max(maxDrift,
                        System.Math.Abs(game.SongTime - (double)music.timeSamples / music.clip.frequency));
                if (!captured && i == 7 && notes[i].Time - game.SongTime < 0.35)
                {
                    captured = true;
                    yield return Capture("2-playing");
                }
                yield return null;
            }
            if (i % 5 == 4) continue;
            Press(notes[i].Pad);
            yield return null;
            Release();
            yield return null;
            if (i == 10) yield return Capture("3-judged");
        }

        double limit = Time.realtimeSinceStartupAsDouble + 15;
        while (game.State == GameState.Playing && Time.realtimeSinceStartupAsDouble < limit) yield return null;
        Assert.AreEqual(GameState.Result, game.State);
        yield return Capture("4-result");

        Debug.Log($"[시험] Perfect {game.Score.Perfect} Good {game.Score.Good} Miss {game.Score.Miss} " +
                  $"평균 오차 {game.Score.AverageError * 1000:F1}ms, 음악과 시계의 최대 차이 {maxDrift * 1000:F1}ms");
        int n = notes.Count;
        Assert.AreEqual(n, judged.Count);
        Assert.AreEqual(n - n / 5 - (n + 1) / 5, game.Score.Perfect);
        Assert.AreEqual((n + 1) / 5, game.Score.Good);
        Assert.AreEqual(n / 5, game.Score.Miss);
        Assert.AreEqual(n, game.Sounds.Played, "판정마다 효과음을 한 번씩 낸다");
        Assert.Greater(maxDrift, 0, "음악이 실제로 재생되어야 한다");
        Assert.Less(maxDrift, 0.05, "노래 시각이 실제 재생 위치와 맞아야 한다");

        // 결과 화면에서 다시 시작
        yield return new WaitForSecondsRealtime(2.2f);
        Press(5);
        yield return null;
        yield return null;
        Assert.AreEqual(GameState.Playing, game.State);
        Assert.AreEqual(0, game.Score.Points);
        Release();
        yield return null;
    }

    static IEnumerator Capture(string name, Camera camera = null)
    {
        yield return null;
        camera ??= Camera.main;
        var target = new RenderTexture(1920, 1080, 24);
        camera.targetTexture = target;
        Canvas.ForceUpdateCanvases();
        yield return null; // 화면 크기에 맞춘 배치가 반영될 시간
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        RenderTexture.active = null;
        camera.targetTexture = null;
        Directory.CreateDirectory("Logs/Captures");
        File.WriteAllBytes($"Logs/Captures/{name}.png", image.EncodeToPNG());
        Object.Destroy(image);
        Object.Destroy(target);
    }
}
