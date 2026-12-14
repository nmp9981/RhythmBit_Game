using JumpBit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace JumpBit
{
    /// <summary>
    /// 화면 전체. 두 화면으로 나뉜다.
    /// 모니터 화면: 왼쪽은 노트가 떨어지는 9줄, 오른쪽은 3×3 발판, 위쪽은 점수.
    /// 바닥 화면: 프로젝터로 비출 큰 3×3 발판과 양옆의 짧은 안내.
    /// 디스플레이가 둘 이상이면 바닥 화면을 두 번째 디스플레이에 띄운다.
    /// 하나뿐이면 F 키로 모니터 화면과 바닥 화면을 바꿔 본다.
    /// 칸 번호는 위쪽 줄부터 1 2 3 / 4 5 6 / 7 8 9 이고, 왼쪽 줄 번호와 같다.
    /// </summary>
    public sealed class GameView : MonoBehaviour
    {
        const float PadSize = 280, PadGap = 16, RightCenterX = 480;
        const float FloorPadSize = 330, FloorPadGap = 20, FloorSideX = 740;

        // 바닥 화면 카메라를 멀리 두어 모니터 카메라에 바닥 화면이 비치지 않게 한다.
        static readonly Vector3 FloorCameraPosition = new Vector3(10000, 0, -10);

        readonly PadView[] _pads = new PadView[9], _floorPads = new PadView[9];
        Text _scoreLine, _countLine, _floorLeft, _floorRight;
        GameObject _monitorRoot;
        bool _monitorHidden;
        Camera _mainCamera;

        public LaneView Lanes { get; private set; }
        public Camera FloorCamera { get; private set; }
        /// <summary>바닥 화면을 띄울 두 번째 디스플레이가 있는가.</summary>
        public bool HasFloorDisplay { get; private set; }
        /// <summary>바닥 화면을 첫 번째 디스플레이(모니터)에 띄우고 있는가.</summary>
        public bool FloorOnMain { get; private set; }

        public void Build(Camera mainCamera)
        {
            _mainCamera = mainCamera;
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 44);

            _monitorRoot = NewCanvas("Monitor", mainCamera);
            var monitor = _monitorRoot.transform;
            Lanes = LaneView.Create(monitor, new Vector2(-RightCenterX, 0), font);
            for (int i = 0; i < 9; i++)
                _pads[i] = PadView.Create(monitor, i + 1, PadPosition(i, PadSize, PadGap) + new Vector2(RightCenterX, 0), PadSize, font);
            const float hudY = 500;
            _scoreLine = Ui.Text("ScoreLine", monitor, new Vector2(-RightCenterX, hudY), new Vector2(720, 60), 34, font);
            _countLine = Ui.Text("CountLine", monitor, new Vector2(RightCenterX, hudY), new Vector2(880, 60), 34, font);

            FloorCamera = new GameObject("FloorCamera").AddComponent<Camera>();
            FloorCamera.transform.position = FloorCameraPosition;
            FloorCamera.orthographic = true;
            FloorCamera.clearFlags = CameraClearFlags.SolidColor;
            FloorCamera.backgroundColor = Color.black; // 프로젝터는 검은색을 비추지 않는다.
            var floor = NewCanvas("Floor", FloorCamera).transform;
            for (int i = 0; i < 9; i++)
                _floorPads[i] = PadView.Create(floor, i + 1, PadPosition(i, FloorPadSize, FloorPadGap), FloorPadSize, font);
            var side = new Vector2(380, 900);
            _floorLeft = Ui.Text("FloorLeft", floor, new Vector2(-FloorSideX, 0), side, 40, font);
            _floorRight = Ui.Text("FloorRight", floor, new Vector2(FloorSideX, 0), side, 40, font);

            HasFloorDisplay = Display.displays.Length > 1;
            if (HasFloorDisplay) Display.displays[1].Activate();
            SetFloorOnMain(false);
        }

        static Vector2 PadPosition(int index, float size, float gap) =>
            new Vector2(index % 3 - 1, 1 - index / 3) * (size + gap);

        static GameObject NewCanvas(string name, Camera camera)
        {
            var root = new GameObject(name);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 5;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return root;
        }

        /// <summary>true 면 모니터에 바닥 화면만 띄운다. 두 번째 디스플레이가 있으면 그쪽 바닥 화면은 그대로 둔다.</summary>
        public void SetFloorOnMain(bool on)
        {
            FloorOnMain = on;
            _monitorRoot.SetActive(!on && !_monitorHidden);
            _mainCamera.enabled = !on;
            FloorCamera.targetDisplay = on || !HasFloorDisplay ? 0 : 1;
            FloorCamera.enabled = on || HasFloorDisplay;
        }

        /// <summary>모니터 화면을 잠시 숨긴다(카메라 칸 맞추기 화면을 띄울 때).</summary>
        public void SetMonitorHidden(bool hidden)
        {
            _monitorHidden = hidden;
            _monitorRoot.SetActive(!FloorOnMain && !hidden);
        }

        public void RenderPad(int pad, float approach, float beatPulse)
        {
            _pads[pad - 1].Render(approach, beatPulse);
            _floorPads[pad - 1].Render(approach, beatPulse);
        }

        public void ShowPress(int pad)
        {
            _pads[pad - 1].ShowPress();
            _floorPads[pad - 1].ShowPress();
            Lanes.ShowPress(pad);
        }

        public void ShowJudgement(Judgement j, int combo)
        {
            _pads[j.Pad - 1].ShowJudgement(j.Grade);
            _floorPads[j.Pad - 1].ShowJudgement(j.Grade);
            Lanes.ShowJudgement(j, combo);
        }

        public void SetHud(string score, string counts)
        {
            if (_scoreLine.text != score) _scoreLine.text = score;
            if (_countLine.text != counts) _countLine.text = counts;
        }

        /// <summary>바닥 화면 양옆의 짧은 안내.</summary>
        public void SetFloorText(string left, string right)
        {
            if (_floorLeft.text != left) _floorLeft.text = left;
            if (_floorRight.text != right) _floorRight.text = right;
        }

        public void Clear()
        {
            foreach (var pad in _pads) pad.Clear();
            foreach (var pad in _floorPads) pad.Clear();
            Lanes.Clear();
        }
    }
}
