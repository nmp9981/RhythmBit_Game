using System;
using JumpBit.Core;
using UnityEngine;

namespace JumpBit
{
    public enum GameState { Ready, Playing, Result }

    /// <summary>입력, 시계, 판정, 화면을 잇는다. 시작과 다시 하기도 5번 칸을 밟아서 한다.</summary>
    public sealed class GameController : MonoBehaviour
    {
        const int StartPad = 5;
        const double LeadInSeconds = 3.0;
        const double ResultLockSeconds = 2.0;

        [SerializeField] TextAsset chartFile;
        [SerializeField] AudioSource music;
        [SerializeField] PadInput input;
        [SerializeField] Camera targetCamera;

        [Header("판정 폭(초)")]
        [SerializeField] double perfectWindow = 0.08;
        [SerializeField] double goodWindow = 0.15;

        [Header("입력 지연 보정(초). 결과의 평균 오차만큼 넣는다")]
        [SerializeField] double inputLatency = 0;

        [Header("발판: 노트를 몇 박 전부터 보여 줄지")]
        [SerializeField] double approachBeats = 2;

        [Header("판정 효과음 음량(0~1). 0이면 끈다")]
        [Range(0, 1)] [SerializeField] float sfxVolume = 0.6f;

        [Header("떨어지는 화면: 노트가 맨 위에서 빨간 선까지 오는 시간(초). 작을수록 빠르다")]
        [SerializeField] double fallSeconds = 1.2;

        GameView _view;
        JudgeSounds _sounds;
        SongClock _clock;
        Judge _judge;
        double _resultAt;

        public GameState State { get; private set; } = GameState.Ready;
        public Chart Chart { get; private set; }
        public ScoreBoard Score => _judge?.Score;
        public GameView View => _view;
        public JudgeSounds Sounds => _sounds;
        public double InputLatency => inputLatency;
        public double SongTime => _clock?.ToSongTime(Time.realtimeSinceStartupAsDouble) ?? 0;
        public event Action<Judgement> Judged;

        public void Configure(TextAsset chart, AudioSource source, PadInput padInput, Camera cam)
        {
            chartFile = chart; music = source; input = padInput; targetCamera = cam;
        }

        void Awake()
        {
            Chart = Chart.Parse(chartFile.text);
            _view = new GameObject("GameView").AddComponent<GameView>();
            _view.Build(targetCamera);
            _sounds = new JudgeSounds(gameObject, sfxVolume);
            ShowReady();
        }

        void OnEnable() => input.Stepped += OnStepped;
        void OnDisable() => input.Stepped -= OnStepped;

        void OnStepped(int pad, double realtime)
        {
            _view.ShowPress(pad);
            if (State == GameState.Playing)
                _judge.Hit(pad, _clock.ToSongTime(realtime) - inputLatency);
            else if (pad == StartPad && (State == GameState.Ready || realtime - _resultAt > ResultLockSeconds))
                StartSong();
        }

        void StartSong()
        {
            double dspNow = AudioSettings.dspTime;
            double dspStart = dspNow + LeadInSeconds;
            music.Stop();
            music.PlayScheduled(dspStart);
            _clock = new SongClock(dspStart, dspNow, Time.realtimeSinceStartupAsDouble);
            _judge = new Judge(Chart.Notes, perfectWindow, goodWindow);
            _judge.Judged += OnJudged;
            _view.Clear();
            _view.Lanes.SetMessage("");
            State = GameState.Playing;
        }

        void OnJudged(Judgement j)
        {
            _view.ShowJudgement(j, Score.Combo);
            _sounds.Play(j.Grade);
            Judged?.Invoke(j);
        }

        void Update()
        {
            if (State != GameState.Playing)
            {
                for (int pad = 1; pad <= 9; pad++) _view.Pad(pad).Render(0, 0);
                // 대기 화면에서는 시작 칸만 천천히 깜빡인다.
                _view.Pad(StartPad).Render(0, Mathf.PingPong(Time.unscaledTime, 1));
                _view.Lanes.Tick();
                return;
            }

            double realtime = Time.realtimeSinceStartupAsDouble;
            _clock.Sync(AudioSettings.dspTime, realtime);
            double now = _clock.ToSongTime(realtime);
            _judge.Advance(now - inputLatency);
            DrawPads(now);
            _view.Lanes.Draw(Chart, _judge, now, fallSeconds, goodWindow);
            _view.Lanes.SetMessage(now < 0 ? $"{Math.Ceiling(-now)}" : "");

            var s = Score;
            _view.SetHud($"{Chart.Title}    점수 {s.Points}",
                $"Perfect {s.Perfect}    Good {s.Good}    Miss {s.Miss}");

            if (_judge.Finished && now >= music.clip.length) ShowResult();
        }

        void DrawPads(double now)
        {
            double beat = Chart.BeatAt(now);
            float pulse = now < 0 ? 0 : 1 - (float)(beat - Math.Floor(beat));
            double approachSeconds = approachBeats * Chart.SecondsPerBeat;

            Span<float> approach = stackalloc float[9];
            approach.Clear();
            for (int i = 0; i < Chart.Notes.Count; i++)
            {
                var note = Chart.Notes[i];
                double left = note.Time - now;
                if (left > approachSeconds) break;
                if (_judge.IsDone(i)) continue;
                float value = Mathf.Clamp01(1 - (float)(left / approachSeconds));
                approach[note.Pad - 1] = Mathf.Max(approach[note.Pad - 1], value);
            }
            for (int i = 0; i < 9; i++) _view.Pad(i + 1).Render(approach[i], pulse);
        }

        void ShowReady()
        {
            State = GameState.Ready;
            _view.SetHud($"{Chart.Title}    {Chart.Bpm} BPM    노트 {Chart.Notes.Count}개", "");
            _view.Lanes.SetMessage("노트가 빨간 선에 닿거나\n발판이 꽉 차는 순간에 밟기\n\n가운데 5번 칸을 밟으면 시작\n(키패드 5 또는 S)");
        }

        void ShowResult()
        {
            State = GameState.Result;
            _resultAt = Time.realtimeSinceStartupAsDouble;
            var s = Score;
            double ms = Math.Round(s.AverageError * 1000);
            string timing = ms == 0 ? "평균 오차 0ms" : $"평균 {Math.Abs(ms)}ms {(ms > 0 ? "늦음" : "빠름")}";
            _view.SetHud($"{Chart.Title}    점수 {s.Points} / {Chart.Notes.Count * 100}",
                $"Perfect {s.Perfect}    Good {s.Good}    Miss {s.Miss}");
            _view.Lanes.SetMessage($"결과\n\n점수 {s.Points} / {Chart.Notes.Count * 100}\n최대 콤보 {s.MaxCombo}\n{timing}\n\n가운데 5번 칸을 밟으면 다시");
        }
    }
}
