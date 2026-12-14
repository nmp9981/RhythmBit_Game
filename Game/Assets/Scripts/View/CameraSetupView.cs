using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JumpBit
{
    /// <summary>
    /// 카메라 칸 맞추기 화면. 영상 위에서 바닥 3×3 칸의 네 모서리를 마우스로 찍는다.
    /// 칸마다 지금 점수(바뀐 점의 비율)를 보여 주고, 밟은 칸은 그 칸 색으로 빛난다.
    /// 키: R 다시 찍기, B 빈 바닥 다시 익히기, N 다음 카메라, ↑↓ 감도, ←→ 카메라 지연.
    /// </summary>
    public sealed class CameraSetupView : MonoBehaviour
    {
        const float VideoMaxWidth = 1200, VideoMaxHeight = 860, VideoX = -260, VideoY = -10;
        const float FlashSeconds = 0.25f;

        CameraInput _camera;
        RectTransform _video;
        RawImage _videoImage;
        Text _status, _noCamera;
        readonly Image[] _lines = new Image[8];
        readonly Image[] _clickMarks = new Image[4];
        readonly Text[] _cellLabels = new Text[9];
        readonly float[] _flashUntil = new float[9];
        readonly List<Vector2> _clicks = new List<Vector2>();
        Camera _canvasCamera;

        public bool IsOpen => gameObject.activeSelf;
        /// <summary>지금까지 찍은 모서리 수(0~4).</summary>
        public int ClickCount => _clicks.Count;

        public static CameraSetupView Create(CameraInput camera, Camera canvasCamera)
        {
            var root = new GameObject("CameraSetup");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = canvasCamera;
            canvas.planeDistance = 2; // 게임 화면(5)보다 앞
            canvas.sortingOrder = 10;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var view = root.AddComponent<CameraSetupView>();
            view.Build(camera, canvasCamera);
            root.SetActive(false);
            return view;
        }

        void Build(CameraInput camera, Camera canvasCamera)
        {
            _camera = camera;
            _canvasCamera = canvasCamera;
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 32);
            Ui.Image("Shade", transform, Vector2.zero, new Vector2(4000, 3000), new Color(0.02f, 0.02f, 0.04f, 0.97f));
            Ui.Text("Title", transform, new Vector2(0, 495), new Vector2(1800, 60), 40, font).text = "카메라 칸 맞추기";

            _videoImage = Ui.RawImage("Video", transform, new Vector2(VideoX, VideoY), new Vector2(VideoMaxWidth, VideoMaxHeight));
            _video = _videoImage.rectTransform;
            for (int i = 0; i < _lines.Length; i++)
                _lines[i] = Ui.Image($"Line{i}", _video, Vector2.zero, new Vector2(10, 4), new Color(1, 1, 1, 0.8f));
            for (int i = 0; i < 4; i++)
                _clickMarks[i] = Ui.Image($"Corner{i}", _video, Vector2.zero, new Vector2(18, 18), new Color(1, 0.3f, 0.3f));
            for (int i = 0; i < 9; i++)
            {
                _cellLabels[i] = Ui.Text($"Cell{i + 1}", _video, Vector2.zero, new Vector2(160, 90), 30, font);
                var outline = _cellLabels[i].gameObject.AddComponent<Outline>();
                outline.effectColor = Color.black;
                outline.effectDistance = new Vector2(2, -2);
            }
            _noCamera = Ui.Text("NoCamera", _video, Vector2.zero, new Vector2(1100, 300), 36, font);
            _status = Ui.Text("Status", transform, new Vector2(700, VideoY), new Vector2(480, 900), 26, font,
                TextAnchor.MiddleLeft);
            _camera.Stepped += (pad, _) => _flashUntil[pad - 1] = Time.unscaledTime + FlashSeconds;
        }

        public void Open()
        {
            gameObject.SetActive(true);
            _clicks.Clear();
            _camera.StartCamera();
        }

        public void Close()
        {
            gameObject.SetActive(false);
            if (!_camera.Calibrated) _camera.StopCamera();
        }

        /// <summary>화면 기준 정규화 좌표(0~1, 아래가 0)로 모서리 하나를 찍는다.</summary>
        public void ClickDisplay(Vector2 display)
        {
            if (_clicks.Count == 0 && _camera.Calibrated) _camera.ClearCorners();
            if (_clicks.Count >= 4) return;
            _clicks.Add(display);
            if (_clicks.Count == 4)
            {
                var corners = new Vector2[4];
                for (int i = 0; i < 4; i++) corners[i] = DisplayToImage(_clicks[i]);
                if (!_camera.SetCorners(corners)) Debug.LogWarning("[JumpBit] 모서리가 꼬여 있어 다시 찍어야 합니다.");
                _clicks.Clear();
            }
        }

        bool Mirrored => _camera.Texture != null && _camera.Texture.videoVerticallyMirrored;
        Vector2 DisplayToImage(Vector2 d) => Mirrored ? new Vector2(d.x, 1 - d.y) : d;
        Vector2 ImageToDisplay(Vector2 i) => DisplayToImage(i);

        Vector2 DisplayToLocal(Vector2 d) => new Vector2((d.x - 0.5f) * _video.sizeDelta.x, (d.y - 0.5f) * _video.sizeDelta.y);

        void Update()
        {
            HandleKeys();
            FitVideo();
            HandleMouse();
            DrawOverlay();
            _status.text = StatusText();
        }

        void HandleKeys()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.rKey.wasPressedThisFrame) { _clicks.Clear(); _camera.ClearCorners(); }
            if (k.bKey.wasPressedThisFrame) _camera.Relearn();
            if (k.nKey.wasPressedThisFrame) _camera.NextDevice();
            if (k.upArrowKey.wasPressedThisFrame) _camera.AdjustThreshold(0.05);
            if (k.downArrowKey.wasPressedThisFrame) _camera.AdjustThreshold(-0.05);
            if (k.rightArrowKey.wasPressedThisFrame) _camera.AdjustLatency(0.01);
            if (k.leftArrowKey.wasPressedThisFrame) _camera.AdjustLatency(-0.01);
        }

        void FitVideo()
        {
            var texture = _camera.Texture;
            float aspect = texture != null && texture.width >= 32 ? (float)texture.width / texture.height : 4f / 3f;
            float w = VideoMaxWidth, h = w / aspect;
            if (h > VideoMaxHeight) { h = VideoMaxHeight; w = h * aspect; }
            _video.sizeDelta = new Vector2(w, h);
            _videoImage.texture = texture;
            _videoImage.color = texture != null ? Color.white : new Color(0.1f, 0.1f, 0.12f);
            _videoImage.uvRect = Mirrored ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1);
            _noCamera.text = texture != null ? "" :
                "카메라를 찾지 못했습니다.\n\n휴대폰 웹캠 앱을 휴대폰과 PC 에서 켜고 연결한 뒤\n이 화면을 닫았다가(Tab) 다시 여세요.";
        }

        void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || _camera.Texture == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_video, mouse.position.ReadValue(), _canvasCamera, out var local)) return;
            var d = new Vector2(local.x / _video.sizeDelta.x + 0.5f, local.y / _video.sizeDelta.y + 0.5f);
            if (d.x < 0 || d.x > 1 || d.y < 0 || d.y > 1) return;
            ClickDisplay(d);
        }

        void DrawOverlay()
        {
            for (int i = 0; i < 4; i++)
            {
                bool shown = i < _clicks.Count;
                _clickMarks[i].enabled = shown;
                if (shown) _clickMarks[i].rectTransform.anchoredPosition = DisplayToLocal(_clicks[i]);
            }

            // 카메라가 없으면 안내 문구만 보여 준다.
            var mapping = _camera.Texture != null ? _camera.Mapping : null;
            for (int i = 0; i < _lines.Length; i++) _lines[i].enabled = mapping != null;
            for (int i = 0; i < 9; i++) _cellLabels[i].enabled = mapping != null;
            if (mapping == null) return;

            Vector2 Point(double u, double v)
            {
                var p = mapping.ToImage(u, v);
                return DisplayToLocal(ImageToDisplay(new Vector2((float)p.X, (float)p.Y)));
            }

            for (int i = 0; i < 4; i++)
            {
                float t = i / 3f;
                SetLine(_lines[i], Point(0, t), Point(1, t));       // 가로줄
                SetLine(_lines[4 + i], Point(t, 0), Point(t, 1));   // 세로줄
            }

            var scores = _camera.Detector.Scores;
            for (int i = 0; i < 9; i++)
            {
                var label = _cellLabels[i];
                label.rectTransform.anchoredPosition = Point((i % 3 + 0.5) / 3, (i / 3 + 0.5) / 3);
                label.text = $"{i + 1}\n{Mathf.RoundToInt((float)scores[i] * 100)}%";
                bool lit = Time.unscaledTime < _flashUntil[i] || _camera.Detector.IsActive(i + 1);
                label.color = lit ? LaneView.LightColors[i] : Color.white;
                label.fontSize = lit ? 44 : 30;
            }
        }

        static void SetLine(Image line, Vector2 a, Vector2 b)
        {
            var rect = line.rectTransform;
            var delta = b - a;
            rect.anchoredPosition = (a + b) / 2;
            rect.sizeDelta = new Vector2(delta.magnitude, 4);
            rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        static readonly string[] CornerNames =
        {
            "1번 칸 바깥 모서리\n(모니터 쪽 왼쪽)", "3번 칸 바깥 모서리\n(모니터 쪽 오른쪽)",
            "9번 칸 바깥 모서리\n(내 쪽 오른쪽)", "7번 칸 바깥 모서리\n(내 쪽 왼쪽)",
        };

        string StatusText()
        {
            string step = _camera.Texture == null ? "1. 카메라 연결"
                : !_camera.Calibrated || _clicks.Count > 0 ? $"2. 모서리 찍기 ({_clicks.Count}/4)\n다음: {CornerNames[_clicks.Count]}"
                : "3. 칸을 밟아 보기\n밟은 칸이 그 칸 색으로 빛나면 됩니다";
            string device = _camera.Texture == null ? "없음"
                : $"{_camera.DeviceName}\n{_camera.Texture.width}×{_camera.Texture.height}, {_camera.Fps:0} fps";
            return $"{step}\n\n" +
                   $"카메라: {device}\n" +
                   $"감도(점수 기준): {Mathf.RoundToInt((float)_camera.Threshold * 100)}%\n" +
                   $"카메라 지연: {Mathf.RoundToInt((float)_camera.Latency * 1000)}ms\n\n" +
                   "R  모서리 다시 찍기\n" +
                   "B  빈 바닥 다시 익히기\n     (칸 밖으로 나가서 누르기)\n" +
                   "N  다음 카메라\n" +
                   "↑↓  감도 (안 밟아도 빛나면 ↑)\n" +
                   "←→  카메라 지연 10ms\n     (결과가 「늦음」이면 →)\n\n" +
                   "Tab 또는 Esc  닫기";
        }
    }
}
