using System.Collections.Generic;
using JumpBit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace JumpBit
{
    /// <summary>
    /// 노트가 위에서 떨어지는 9줄 화면. 노트가 빨간 선에 닿는 순간이 노트 시각이고,
    /// 그때 해당 칸을 밟으면 Perfect 다. 판정은 오른쪽 발판과 같은 Judge 를 쓴다.
    /// </summary>
    public sealed class LaneView : MonoBehaviour
    {
        const float LaneWidth = 80, Width = LaneWidth * 9;
        const float TopY = 440, JudgeY = -340, KeyY = -405, KeyHeight = 70;
        const float NoteLayerY = (TopY + JudgeY - 30) / 2;
        const float NoteHeight = 24, JudgementSeconds = 0.5f, KeyFlashSeconds = 0.3f;
        const float PressSeconds = 0.22f, BeamHeight = 360;

        static readonly Color FieldColor = new Color(0.04f, 0.05f, 0.09f);
        static readonly Color DividerColor = new Color(0.20f, 0.22f, 0.30f);
        static readonly Color KeyColor = new Color(0.10f, 0.12f, 0.20f);

        readonly Image[] _keys = new Image[9], _beams = new Image[9];
        readonly Text[] _keyLabels = new Text[9];
        readonly float[] _keyPress = new float[9], _keyFlash = new float[9];
        readonly Color[] _keyFlashColor = new Color[9];
        readonly List<Image> _pool = new List<Image>();
        RectTransform _noteLayer;
        Text _combo, _judgement, _message;
        float _judgementLeft;

        public static LaneView Create(Transform parent, Vector2 center, Font font)
        {
            float bottom = KeyY - KeyHeight / 2;
            var field = Ui.Image("Lanes", parent, center + new Vector2(0, (TopY + bottom) / 2),
                new Vector2(Width, TopY - bottom), FieldColor);
            var view = field.gameObject.AddComponent<LaneView>();
            var root = field.transform.parent;
            var origin = center;

            for (int i = 0; i < 8; i++)
                Ui.Image("Divider", root, origin + new Vector2(LaneX(i) + LaneWidth / 2, (TopY + JudgeY) / 2),
                    new Vector2(2, TopY - JudgeY), DividerColor);

            // 노트는 선 조금 아래까지만 보이게 자른다.
            // 누른 줄에 빨간 선부터 위로 올라오는 빛기둥. 노트보다 아래에 그린다.
            var beamSprite = GradientSprite();
            for (int i = 0; i < 9; i++)
            {
                var beam = Ui.Image($"Beam{i + 1}", root, origin + new Vector2(LaneX(i), JudgeY + BeamHeight / 2),
                    new Vector2(LaneWidth - 4, BeamHeight), Color.clear);
                beam.sprite = beamSprite;
                view._beams[i] = beam;
            }

            var layer = Ui.Image("Notes", root, origin + new Vector2(0, NoteLayerY),
                new Vector2(Width, TopY - JudgeY + 30), Color.clear);
            layer.gameObject.AddComponent<RectMask2D>();
            view._noteLayer = layer.rectTransform;

            Ui.Image("JudgeLine", root, origin + new Vector2(0, JudgeY), new Vector2(Width + 20, 6), new Color(0.95f, 0.15f, 0.2f));

            for (int i = 0; i < 9; i++)
            {
                var key = Ui.Image($"Key{i + 1}", root, origin + new Vector2(LaneX(i), KeyY), new Vector2(LaneWidth - 8, KeyHeight), KeyColor);
                var label = Ui.Text("Number", key.transform, Vector2.zero, new Vector2(LaneWidth, KeyHeight), 40, font);
                label.text = (i + 1).ToString();
                view._keyLabels[i] = label;
                view._keys[i] = key;
            }

            view._combo = Ui.Text("Combo", root, origin + new Vector2(0, 220), new Vector2(Width, 220), 64, font);
            view._combo.color = new Color(1f, 0.55f, 0.15f);
            view._judgement = Ui.Text("Judgement", root, origin + new Vector2(0, 30), new Vector2(Width, 100), 80, font);
            view._message = Ui.Text("Message", root, origin + new Vector2(0, 60), new Vector2(Width, 600), 44, font);
            view.Clear();
            return view;
        }

        /// <summary>i번째(0부터) 줄 가운데의 x. 화면 가운데가 0이다.</summary>
        static float LaneX(int i) => -Width / 2 + LaneWidth * (i + 0.5f);

        public void SetMessage(string message)
        {
            if (_message.text != message) _message.text = message;
            _message.enabled = message.Length > 0;
        }

        public void ShowPress(int pad) => _keyPress[pad - 1] = PressSeconds;

        public void ShowJudgement(Judgement j, int combo)
        {
            var color = PadView.ColorOf(j.Grade);
            _judgement.text = j.Grade.ToString().ToUpperInvariant();
            _judgement.color = color;
            _judgementLeft = JudgementSeconds;
            _combo.text = combo >= 2 ? $"COMBO\n{combo}" : "";
            _keyFlash[j.Pad - 1] = KeyFlashSeconds;
            _keyFlashColor[j.Pad - 1] = color;
        }

        public void Clear()
        {
            _combo.text = "";
            _judgementLeft = 0;
            for (int i = 0; i < 9; i++) _keyPress[i] = _keyFlash[i] = 0;
            foreach (var note in _pool) note.enabled = false;
            Tick();
        }

        /// <summary>노트를 그린다. fallSeconds 는 노트가 맨 위에서 빨간 선까지 오는 시간이다.</summary>
        public void Draw(Chart chart, Judge judge, double now, double fallSeconds, double goodWindow)
        {
            int used = 0;
            var notes = chart.Notes;
            for (int i = 0; i < notes.Count; i++)
            {
                double left = notes[i].Time - now;
                if (left > fallSeconds) break;
                if (left < -goodWindow || judge.IsDone(i)) continue;

                if (used == _pool.Count) _pool.Add(NewNote());
                var note = _pool[used++];
                int lane = notes[i].Pad - 1;
                float y = JudgeY + (float)(left / fallSeconds) * (TopY - JudgeY);
                note.rectTransform.anchoredPosition = new Vector2(LaneX(lane), y - NoteLayerY);
                note.color = LightColors[lane];
                note.enabled = true;
            }
            for (int i = used; i < _pool.Count; i++) _pool[i].enabled = false;
            Tick();
        }

        /// <summary>노트 없이 효과만 갱신한다(대기·결과 화면).</summary>
        public void Tick()
        {
            float dt = Time.deltaTime;
            _judgementLeft = Mathf.Max(0, _judgementLeft - dt);
            _judgement.enabled = _judgementLeft > 0;
            for (int i = 0; i < 9; i++)
            {
                _keyPress[i] = Mathf.Max(0, _keyPress[i] - dt);
                _keyFlash[i] = Mathf.Max(0, _keyFlash[i] - dt);
                float press = _keyPress[i] / PressSeconds;
                var laneColor = LightColors[i];
                var beamColor = laneColor;
                beamColor.a = 0.55f * press;
                _beams[i].color = beamColor;
                var color = Color.Lerp(KeyColor, laneColor, press);
                _keyLabels[i].color = Color.Lerp(Color.white, LabelOn(laneColor), press);
                _keys[i].color = Color.Lerp(color, _keyFlashColor[i], _keyFlash[i] / KeyFlashSeconds);
            }
        }

        // 줄마다 노트와 누를 때의 빛에 쓰는 색. 1~9번이 빨, 주, 노, 연두, 초, 하늘, 파, 남, 보 순서다.
        internal static readonly Color[] LightColors =
        {
            new Color(1.00f, 0.18f, 0.18f), new Color(1.00f, 0.55f, 0.10f), new Color(1.00f, 0.90f, 0.15f),
            new Color(0.65f, 0.95f, 0.20f), new Color(0.15f, 0.85f, 0.30f), new Color(0.35f, 0.80f, 1.00f),
            new Color(0.15f, 0.40f, 1.00f), new Color(0.32f, 0.25f, 0.85f), new Color(0.70f, 0.30f, 0.95f),
        };

        /// <summary>밝은 빛 위에는 어두운 글자, 어두운 빛 위에는 흰 글자를 쓴다.</summary>
        static Color LabelOn(Color c) =>
            0.299f * c.r + 0.587f * c.g + 0.114f * c.b > 0.55f ? new Color(0.05f, 0.06f, 0.10f) : Color.white;

        /// <summary>아래는 진하고 위로 갈수록 투명해지는 세로 그림.</summary>
        static Sprite GradientSprite()
        {
            const int height = 64;
            var texture = new Texture2D(1, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < height; y++)
            {
                float t = 1 - y / (height - 1f);
                texture.SetPixel(0, y, new Color(1, 1, 1, t * t));
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f));
        }

        Image NewNote() =>
            Ui.Image("Note", _noteLayer, Vector2.zero, new Vector2(LaneWidth - 10, NoteHeight), Color.white);
    }
}
