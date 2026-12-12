using JumpBit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace JumpBit
{
    /// <summary>3×3 발판과 점수판. 칸 번호는 위쪽 줄부터 1 2 3 / 4 5 6 / 7 8 9 이다.</summary>
    public sealed class FloorView : MonoBehaviour
    {
        const float PadSize = 320, PadGap = 20, SideX = 720, SideWidth = 400;

        readonly PadView[] _pads = new PadView[9];
        Text _left, _right;

        public string LeftText => _left.text;
        public string RightText => _right.text;

        public void Build(Camera targetCamera)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = targetCamera;
            canvas.planeDistance = 5;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 44);
            for (int i = 0; i < 9; i++)
            {
                var position = new Vector2(i % 3 - 1, 1 - i / 3) * (PadSize + PadGap);
                _pads[i] = PadView.Create(transform, i + 1, position, PadSize, font);
            }
            var side = new Vector2(SideWidth, 900);
            _left = Ui.Text("Left", transform, new Vector2(-SideX, 0), side, 40, font);
            _right = Ui.Text("Right", transform, new Vector2(SideX, 0), side, 40, font);
        }

        public PadView Pad(int pad) => _pads[pad - 1];

        public void SetText(string left, string right)
        {
            if (_left.text != left) _left.text = left;
            if (_right.text != right) _right.text = right;
        }

        public void ClearPads() { foreach (var pad in _pads) pad.Clear(); }
    }
}
