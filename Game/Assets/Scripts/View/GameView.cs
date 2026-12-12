using JumpBit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace JumpBit
{
    /// <summary>
    /// 화면 전체. 왼쪽은 노트가 떨어지는 9줄, 오른쪽은 바닥에 비출 3×3 발판이다.
    /// 칸 번호는 위쪽 줄부터 1 2 3 / 4 5 6 / 7 8 9 이고, 왼쪽 줄 번호와 같다.
    /// </summary>
    public sealed class GameView : MonoBehaviour
    {
        const float PadSize = 280, PadGap = 16, RightCenterX = 480;

        readonly PadView[] _pads = new PadView[9];
        Text _scoreLine, _countLine;

        public LaneView Lanes { get; private set; }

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
            Lanes = LaneView.Create(transform, new Vector2(-RightCenterX, 0), font);

            for (int i = 0; i < 9; i++)
            {
                var position = new Vector2(RightCenterX + (i % 3 - 1) * (PadSize + PadGap),
                                           (1 - i / 3) * (PadSize + PadGap));
                _pads[i] = PadView.Create(transform, i + 1, position, PadSize, font);
            }

            const float hudY = 500;
            _scoreLine = Ui.Text("ScoreLine", transform, new Vector2(-RightCenterX, hudY), new Vector2(720, 60), 34, font);
            _countLine = Ui.Text("CountLine", transform, new Vector2(RightCenterX, hudY), new Vector2(880, 60), 34, font);
        }

        public PadView Pad(int pad) => _pads[pad - 1];

        public void ShowPress(int pad)
        {
            Pad(pad).ShowPress();
            Lanes.ShowPress(pad);
        }

        public void ShowJudgement(Judgement j, int combo)
        {
            Pad(j.Pad).ShowJudgement(j.Grade);
            Lanes.ShowJudgement(j, combo);
        }

        public void SetHud(string score, string counts)
        {
            if (_scoreLine.text != score) _scoreLine.text = score;
            if (_countLine.text != counts) _countLine.text = counts;
        }

        public void Clear()
        {
            foreach (var pad in _pads) pad.Clear();
            Lanes.Clear();
        }
    }
}
