using System;
using System.Collections.Generic;
using System.Globalization;
using JumpBit.Core;
using UnityEngine;

namespace JumpBit
{
    /// <summary>
    /// 웹캠(휴대폰을 웹캠으로 연결한 것 포함)으로 바닥 3×3 칸을 보고 밟은 칸을 알린다.
    /// 칸 맞추기(네 모서리)를 마친 뒤에만 동작한다. 설정은 PlayerPrefs 에 저장한다.
    /// 영상 좌표는 0~1 로 정규화하고, GetPixels32 와 같이 아래쪽이 y = 0 이다.
    /// </summary>
    public sealed class CameraInput : PadInput
    {
        const int Side = 6;
        const string Prefix = "JumpBit.Camera.";
        const int RequestWidth = 640, RequestHeight = 480, RequestFps = 30;

        readonly StepDetector _detector = new StepDetector(Side * Side);
        readonly List<int> _stepped = new List<int>();
        readonly double[] _luminance = new double[9 * Side * Side];
        int[] _indices;
        int _indexWidth, _indexHeight;
        WebCamTexture _texture;
        Color32[] _buffer;
        Vector2[] _corners;
        string _deviceName;
        double _lastFrameAt;

        public WebCamTexture Texture => _texture;
        public bool IsRunning => _texture != null && _texture.isPlaying;
        public string DeviceName => _deviceName;
        public bool Calibrated => _corners != null;
        public IReadOnlyList<Vector2> Corners => _corners;
        public FloorMapping Mapping { get; private set; }
        public StepDetector Detector => _detector;
        /// <summary>영상이 PC 에 닿기까지 늦는 시간(초). 밟은 시각에서 뺀다.</summary>
        public double Latency { get; private set; } = 0.1;
        public double Threshold => _detector.OnFraction;
        public float Fps { get; private set; }
        /// <summary>false 면 설정을 PlayerPrefs 에 쓰지 않는다(시험용).</summary>
        public bool SaveSettings { get; set; } = true;
        /// <summary>false 면 실제 카메라를 켜지 않는다(시험용).</summary>
        public bool UseDevices { get; set; } = true;
        public int FramesProcessed { get; private set; }

        void Awake()
        {
            Latency = PlayerPrefs.GetFloat(Prefix + "Latency", (float)Latency);
            _detector.OnFraction = PlayerPrefs.GetFloat(Prefix + "Threshold", (float)_detector.OnFraction);
            _deviceName = PlayerPrefs.GetString(Prefix + "Device", "");
            var saved = ParseCorners(PlayerPrefs.GetString(Prefix + "Corners", ""));
            if (saved != null && SetCorners(saved, false)) StartCamera();
        }

        void OnDestroy() => StopCamera();

        public static string[] DeviceNames()
        {
            var devices = WebCamTexture.devices;
            var names = new string[devices.Length];
            for (int i = 0; i < devices.Length; i++) names[i] = devices[i].name;
            return names;
        }

        /// <summary>저장한 카메라, 없으면 첫 번째 카메라를 켠다. 카메라가 없으면 false.</summary>
        public bool StartCamera()
        {
            if (IsRunning) return true;
            if (!UseDevices) return false;
            var names = DeviceNames();
            if (names.Length == 0) return false;
            if (Array.IndexOf(names, _deviceName) < 0) _deviceName = names[0];
            _texture = new WebCamTexture(_deviceName, RequestWidth, RequestHeight, RequestFps);
            _texture.Play();
            _detector.Relearn();
            Debug.Log($"[JumpBit] 카메라 켬: {_deviceName}");
            return true;
        }

        public void StopCamera()
        {
            if (_texture == null) return;
            _texture.Stop();
            Destroy(_texture);
            _texture = null;
        }

        /// <summary>다음 카메라로 바꾼다.</summary>
        public void NextDevice()
        {
            var names = DeviceNames();
            if (names.Length == 0) return;
            int index = (Array.IndexOf(names, _deviceName) + 1) % names.Length;
            StopCamera();
            _deviceName = names[index];
            if (SaveSettings) PlayerPrefs.SetString(Prefix + "Device", _deviceName);
            StartCamera();
        }

        void Update()
        {
            if (!IsRunning || !_texture.didUpdateThisFrame || _texture.width < 32) return;
            int count = _texture.width * _texture.height;
            if (_buffer == null || _buffer.Length != count) _buffer = new Color32[count];
            _texture.GetPixels32(_buffer);
            double now = Time.realtimeSinceStartupAsDouble;
            if (_lastFrameAt > 0) Fps = Mathf.Lerp(Fps, (float)(1 / Math.Max(1e-3, now - _lastFrameAt)), 0.1f);
            _lastFrameAt = now;
            ProcessFrame(_buffer, _texture.width, _texture.height, now);
        }

        /// <summary>영상 한 장을 처리한다. 시험에서는 만든 영상을 직접 넣는다.</summary>
        public void ProcessFrame(Color32[] pixels, int width, int height, double realtime)
        {
            if (Mapping == null) return;
            if (_indices == null || width != _indexWidth || height != _indexHeight) BuildIndices(width, height);
            for (int i = 0; i < _indices.Length; i++)
            {
                var p = pixels[_indices[i]];
                _luminance[i] = (0.299 * p.r + 0.587 * p.g + 0.114 * p.b) / 255.0;
            }
            _stepped.Clear();
            _detector.Feed(_luminance, _stepped);
            FramesProcessed++;
            foreach (int pad in _stepped) RaiseStepped(pad, realtime - Latency);
        }

        void BuildIndices(int width, int height)
        {
            var cells = Mapping.CellSamples(Side);
            _indices = new int[9 * Side * Side];
            for (int c = 0; c < 9; c++)
                for (int k = 0; k < Side * Side; k++)
                {
                    int x = Mathf.Clamp((int)(cells[c][k].X * width), 0, width - 1);
                    int y = Mathf.Clamp((int)(cells[c][k].Y * height), 0, height - 1);
                    _indices[c * Side * Side + k] = y * width + x;
                }
            _indexWidth = width;
            _indexHeight = height;
            _detector.Relearn();
        }

        /// <summary>
        /// 네 모서리(1번 칸 바깥 모서리부터 3번, 9번, 7번 순서, 정규화 영상 좌표)를 정한다.
        /// 모서리가 꼬여 있으면 false. save 가 false 면 저장하지 않는다(시험용).
        /// </summary>
        public bool SetCorners(IReadOnlyList<Vector2> corners, bool save = true)
        {
            if (corners == null || corners.Count != 4) return false;
            FloorMapping mapping;
            try
            {
                mapping = new FloorMapping((corners[0].x, corners[0].y), (corners[1].x, corners[1].y),
                                           (corners[2].x, corners[2].y), (corners[3].x, corners[3].y));
            }
            catch (ArgumentException) { return false; }
            _corners = new[] { corners[0], corners[1], corners[2], corners[3] };
            Mapping = mapping;
            _indices = null;
            if (save && SaveSettings)
            {
                var parts = new string[8];
                for (int i = 0; i < 4; i++)
                {
                    parts[i * 2] = _corners[i].x.ToString("R", CultureInfo.InvariantCulture);
                    parts[i * 2 + 1] = _corners[i].y.ToString("R", CultureInfo.InvariantCulture);
                }
                PlayerPrefs.SetString(Prefix + "Corners", string.Join(",", parts));
                PlayerPrefs.Save();
            }
            return true;
        }

        public void ClearCorners()
        {
            _corners = null;
            Mapping = null;
            _indices = null;
            if (SaveSettings) PlayerPrefs.DeleteKey(Prefix + "Corners");
        }

        static Vector2[] ParseCorners(string text)
        {
            var parts = text.Split(',');
            if (parts.Length != 8) return null;
            var corners = new Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                if (!float.TryParse(parts[i * 2], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ||
                    !float.TryParse(parts[i * 2 + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y))
                    return null;
                corners[i] = new Vector2(x, y);
            }
            return corners;
        }

        /// <summary>지금 영상을 빈 바닥으로 다시 익힌다. 칸 밖으로 나가서 누른다.</summary>
        public void Relearn() => _detector.Relearn();

        public void AdjustThreshold(double delta, bool save = true)
        {
            _detector.OnFraction = Math.Round(Math.Clamp(_detector.OnFraction + delta, 0.05, 0.9), 2);
            if (save && SaveSettings) PlayerPrefs.SetFloat(Prefix + "Threshold", (float)_detector.OnFraction);
        }

        public void AdjustLatency(double delta, bool save = true)
        {
            Latency = Math.Round(Math.Clamp(Latency + delta, 0, 0.5), 3);
            if (save && SaveSettings) PlayerPrefs.SetFloat(Prefix + "Latency", (float)Latency);
        }
    }
}
