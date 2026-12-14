using System;
using JumpBit.Core;
using UnityEngine;

namespace JumpBit
{
    public enum GameState { Ready, Playing, Result }

    /// <summary>곡 하나: 같은 이름의 채보(.txt)와 음악(.wav)을 Resources/Songs 에서 읽는다.</summary>
    public sealed class Song
    {
        public string Name;
        public Chart Chart;
        public AudioClip Clip;
    }

    /// <summary>
    /// 입력, 시계, 판정, 화면을 잇는다. 발판만으로 조작한다.
    /// 곡 선택: 4번·6번 칸으로 고르고 5번 칸으로 시작. 결과: 5번은 다시 하기, 4번·6번은 곡 선택.
    /// 키보드: Esc 는 곡 선택으로 돌아가기(곡 선택 화면에서는 두 번 눌러 종료), F 는 바닥 화면 전환,
    /// Tab 은 카메라 칸 맞추기(곡 선택 화면에서만). 키보드와 카메라 입력은 함께 쓴다.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        const int StartPad = 5, PrevPad = 4, NextPad = 6;
        const string SongFolder = "Songs";
        const double LeadInSeconds = 3.0;
        const double ResultLockSeconds = 2.0;
        const double QuitConfirmSeconds = 2.0;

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

        [Header("곡 선택 미리듣기: 음량(0~1)과 한 번에 들려줄 길이(초)")]
        [Range(0, 1)] [SerializeField] float previewVolume = 0.8f;
        [SerializeField] float previewSeconds = 10f;

        [Header("떨어지는 화면: 노트가 맨 위에서 빨간 선까지 오는 시간(초). 작을수록 빠르다")]
        [SerializeField] double fallSeconds = 1.2;

        GameView _view;
        JudgeSounds _sounds;
        AudioSource _preview;
        float _previewStart;
        SystemKeys _keys;
        CameraInput _cameraInput;
        CameraSetupView _cameraSetup;
        double _quitArmedAt = double.NegativeInfinity;
        bool _quitShown;
        SongClock _clock;
        Judge _judge;
        double _resultAt;
        Song[] _songs;
        int _selected;

        public GameState State { get; private set; } = GameState.Ready;
        public Song CurrentSong => _songs[_selected];
        public Chart Chart => CurrentSong.Chart;
        public int SongCount => _songs.Length;
        public ScoreBoard Score => _judge?.Score;
        public GameView View => _view;
        public JudgeSounds Sounds => _sounds;
        public AudioSource Music => music;
        public AudioSource Preview => _preview;
        public double InputLatency => inputLatency;
        public CameraInput CameraPad => _cameraInput;
        public CameraSetupView CameraSetup => _cameraSetup;
        public double SongTime => _clock?.ToSongTime(Time.realtimeSinceStartupAsDouble) ?? 0;
        public event Action<Judgement> Judged;
        /// <summary>종료하기 직전에 알린다. 에디터에서는 Application.Quit 이 무시된다.</summary>
        public event Action QuitRequested;

        public void Configure(AudioSource source, PadInput padInput, Camera cam)
        {
            music = source; input = padInput; targetCamera = cam;
        }

        void Awake()
        {
            _songs = LoadSongs();
            _view = new GameObject("GameView").AddComponent<GameView>();
            _view.Build(targetCamera);
            _sounds = new JudgeSounds(gameObject, sfxVolume);
            // 미리듣기는 페이드를 위해 음악과 다른 AudioSource 를 쓴다.
            _preview = gameObject.AddComponent<AudioSource>();
            _preview.playOnAwake = false;
            _keys = gameObject.AddComponent<SystemKeys>();
            _cameraInput = gameObject.AddComponent<CameraInput>();
            _cameraSetup = CameraSetupView.Create(_cameraInput, targetCamera);
            ShowReady();
        }

        void OnEnable()
        {
            input.Stepped += OnStepped;
            _cameraInput.Stepped += OnStepped;
            _keys.Back += OnBack;
            _keys.ToggleFloor += OnToggleFloor;
            _keys.ToggleCamera += OnToggleCamera;
        }

        void OnDisable()
        {
            input.Stepped -= OnStepped;
            _cameraInput.Stepped -= OnStepped;
            _keys.Back -= OnBack;
            _keys.ToggleFloor -= OnToggleFloor;
            _keys.ToggleCamera -= OnToggleCamera;
        }

        void OnToggleFloor()
        {
            if (!_cameraSetup.IsOpen) _view.SetFloorOnMain(!_view.FloorOnMain);
        }

        void OnToggleCamera()
        {
            if (_cameraSetup.IsOpen) CloseCameraSetup();
            else if (State == GameState.Ready)
            {
                _view.SetFloorOnMain(false); // 칸 맞추기 화면은 모니터 카메라로 띄운다.
                _view.SetMonitorHidden(true);
                _cameraSetup.Open();
            }
        }

        void CloseCameraSetup()
        {
            _cameraSetup.Close();
            _view.SetMonitorHidden(false);
        }

        void OnBack()
        {
            if (_cameraSetup.IsOpen) CloseCameraSetup();
            else if (State == GameState.Playing)
            {
                music.Stop();
                ShowReady();
            }
            else if (State == GameState.Result) ShowReady();
            else if (Time.realtimeSinceStartupAsDouble - _quitArmedAt <= QuitConfirmSeconds)
            {
                QuitRequested?.Invoke();
                Application.Quit();
            }
            else
            {
                _quitArmedAt = Time.realtimeSinceStartupAsDouble;
                RefreshReadyText();
            }
        }

        bool QuitArmed => Time.realtimeSinceStartupAsDouble - _quitArmedAt <= QuitConfirmSeconds;

        void OnStepped(int pad, double realtime)
        {
            _view.ShowPress(pad);
            if (_cameraSetup.IsOpen) return; // 칸 맞추기 중에는 밟아 봐도 곡이 시작되지 않는다.
            if (State == GameState.Playing)
                _judge.Hit(pad, _clock.ToSongTime(realtime) - inputLatency);
            else if (State == GameState.Ready)
            {
                if (pad == StartPad) StartSong();
                else if (pad == PrevPad) Select(_selected - 1);
                else if (pad == NextPad) Select(_selected + 1);
            }
            else if (realtime - _resultAt > ResultLockSeconds)
            {
                if (pad == StartPad) StartSong();
                else if (pad == PrevPad || pad == NextPad) ShowReady();
            }
        }

        void Select(int index)
        {
            _selected = (index % _songs.Length + _songs.Length) % _songs.Length;
            ShowReady();
        }

        /// <summary>Resources/Songs 의 채보마다 같은 이름의 음악을 찾아 BPM 이 낮은 곡부터 늘어놓는다.</summary>
        static Song[] LoadSongs()
        {
            var songs = new System.Collections.Generic.List<Song>();
            foreach (var text in Resources.LoadAll<TextAsset>(SongFolder))
            {
                var clip = Resources.Load<AudioClip>($"{SongFolder}/{text.name}");
                if (clip == null)
                {
                    Debug.LogError($"[JumpBit] {text.name}.txt 와 같은 이름의 음악 파일이 없어 곡 목록에서 뺍니다.");
                    continue;
                }
                songs.Add(new Song { Name = text.name, Chart = Chart.Parse(text.text), Clip = clip });
            }
            if (songs.Count == 0) throw new InvalidOperationException("Resources/Songs 에 곡이 없습니다.");
            songs.Sort((a, b) => a.Chart.Bpm != b.Chart.Bpm ? a.Chart.Bpm.CompareTo(b.Chart.Bpm) : string.CompareOrdinal(a.Name, b.Name));
            return songs.ToArray();
        }

        void StartSong()
        {
            double dspNow = AudioSettings.dspTime;
            double dspStart = dspNow + LeadInSeconds;
            _preview.Stop();
            music.Stop();
            music.clip = CurrentSong.Clip;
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
                for (int pad = 1; pad <= 9; pad++) _view.RenderPad(pad, 0, 0);
                // 대기 화면에서는 시작 칸과 곡 고르기 칸만 천천히 깜빡인다.
                float blink = Mathf.PingPong(Time.unscaledTime, 1);
                _view.RenderPad(StartPad, 0, blink);
                if (State == GameState.Ready)
                {
                    _view.RenderPad(PrevPad, 0, blink * 0.5f);
                    _view.RenderPad(NextPad, 0, blink * 0.5f);
                }
                _view.Lanes.Tick();
                if (State == GameState.Ready)
                {
                    UpdatePreview();
                    // 종료 확인 문구는 시간이 지나면 지운다.
                    if (_quitShown && !QuitArmed) RefreshReadyText();
                }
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
            _view.SetFloorText(now < 0 ? $"{Chart.Title}\n\n{Math.Ceiling(-now)}" : $"{Chart.Title}\n\n점수\n{s.Points}",
                s.Combo >= 2 ? $"콤보\n{s.Combo}" : "");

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
            for (int i = 0; i < 9; i++) _view.RenderPad(i + 1, approach[i], pulse);
        }

        const float PreviewFadeIn = 0.5f, PreviewFadeOut = 1.0f;

        /// <summary>고른 곡을 미리듣기 시작 시각부터 틀고, 정한 길이가 지나면 처음부터 다시 튼다.</summary>
        void StartPreview()
        {
            var clip = CurrentSong.Clip;
            float length = Mathf.Min(previewSeconds, clip.length);
            float start = (float)(Chart.PreviewTime ?? clip.length * 0.3);
            _previewStart = Mathf.Clamp(start, 0, clip.length - length);
            _preview.Stop();
            _preview.clip = clip;
            _preview.time = _previewStart;
            _preview.volume = 0;
            _preview.Play();
        }

        void UpdatePreview()
        {
            float length = Mathf.Min(previewSeconds, _preview.clip.length);
            float elapsed = _preview.time - _previewStart;
            if (!_preview.isPlaying || elapsed >= length || elapsed < 0)
            {
                StartPreview();
                return;
            }
            float fade = Mathf.Min(1, elapsed / PreviewFadeIn, (length - elapsed) / PreviewFadeOut);
            _preview.volume = previewVolume * Mathf.Clamp01(fade);
        }

        void ShowReady()
        {
            State = GameState.Ready;
            StartPreview();
            _view.Clear();
            RefreshReadyText();
        }

        /// <summary>곡 선택 화면의 글자만 다시 쓴다. 미리듣기는 건드리지 않는다.</summary>
        void RefreshReadyText()
        {
            _quitShown = QuitArmed;
            string keys = _quitShown ? "Esc 를 한 번 더 누르면 종료" : "Esc 두 번: 종료    F: 바닥 화면    Tab: 카메라";
            _view.SetHud("곡 선택", $"{_selected + 1} / {_songs.Length}");
            _view.Lanes.SetMessage(
                $"◀ 4번          6번 ▶\n\n{Chart.Title}\n{Chart.Bpm} BPM    노트 {Chart.Notes.Count}개    {Math.Round(CurrentSong.Clip.length)}초\n♪ 미리듣기 중\n\n" +
                $"노트가 빨간 선에 닿거나\n발판이 꽉 차는 순간에 밟기\n\n가운데 5번 칸을 밟으면 시작\n\n{keys}");
            _view.SetFloorText($"곡 선택\n{_selected + 1} / {_songs.Length}\n\n{Chart.Title}\n{Chart.Bpm} BPM",
                "◀ 4    6 ▶\n고르기\n\n5\n시작");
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
            _view.Lanes.SetMessage($"결과\n\n점수 {s.Points} / {Chart.Notes.Count * 100}\n최대 콤보 {s.MaxCombo}\n{timing}\n\n5번: 다시 하기\n4번·6번: 곡 선택");
            _view.SetFloorText($"결과\n\n점수\n{s.Points}\n\n최대 콤보\n{s.MaxCombo}", "5\n다시 하기\n\n4 · 6\n곡 선택");
        }
    }
}
