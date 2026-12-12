using JumpBit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace JumpBit
{
    /// <summary>발판 한 칸. 노트가 다가오면 안쪽 사각형이 커지고, 칸을 꽉 채우는 순간이 밟을 때다.</summary>
    public sealed class PadView : MonoBehaviour
    {
        const float FlashSeconds = 0.45f;

        static readonly Color BaseColor = new Color(0.08f, 0.10f, 0.18f);
        static readonly Color BeatColor = new Color(0.16f, 0.21f, 0.36f);
        static readonly Color NoteColor = new Color(0.10f, 0.75f, 0.95f);

        Image _frame, _note, _flash;
        Text _label, _number;
        Color _flashColor;
        float _flashLeft, _pressLeft;

        public static PadView Create(Transform parent, int pad, Vector2 position, float size, Font font)
        {
            var frame = Ui.Image($"Pad{pad}", parent, position, new Vector2(size, size), BaseColor);
            var view = frame.gameObject.AddComponent<PadView>();
            view._frame = frame;
            view._note = Ui.Image("Note", frame.transform, Vector2.zero, new Vector2(size, size), NoteColor);
            view._flash = Ui.Image("Flash", frame.transform, Vector2.zero, new Vector2(size, size), Color.clear);
            view._number = Ui.Text("Number", frame.transform, Vector2.zero, new Vector2(size, size), Mathf.RoundToInt(size * 0.45f), font);
            view._number.text = pad.ToString();
            view._number.color = new Color(1f, 1f, 1f, 0.35f);
            view._label = Ui.Text("Label", frame.transform, Vector2.zero, new Vector2(size, size), Mathf.RoundToInt(size * 0.21f), font);
            view._label.color = new Color(0.04f, 0.05f, 0.10f);
            view.Render(0, 0);
            return view;
        }

        public static Color ColorOf(Grade grade) => grade switch
        {
            Grade.Perfect => new Color(1f, 0.82f, 0.20f),
            Grade.Good => new Color(0.30f, 0.90f, 0.45f),
            _ => new Color(0.85f, 0.22f, 0.28f),
        };

        public void ShowJudgement(Grade grade)
        {
            _flashColor = ColorOf(grade);
            _flashLeft = FlashSeconds;
            _label.text = grade.ToString();
        }

        public void ShowPress() => _pressLeft = 0.12f;

        public void Clear()
        {
            _flashLeft = _pressLeft = 0;
            Render(0, 0);
        }

        /// <param name="approach">0이면 노트 없음, 1이면 지금 밟을 때.</param>
        /// <param name="beatPulse">박자마다 1에서 0으로 줄어드는 값.</param>
        public void Render(float approach, float beatPulse)
        {
            _flashLeft = Mathf.Max(0, _flashLeft - Time.deltaTime);
            _pressLeft = Mathf.Max(0, _pressLeft - Time.deltaTime);

            _frame.color = _pressLeft > 0
                ? new Color(0.45f, 0.50f, 0.65f)
                : Color.Lerp(BaseColor, BeatColor, beatPulse);

            _note.enabled = approach > 0;
            _note.transform.localScale = Vector3.one * Mathf.Clamp01(approach);
            var noteColor = NoteColor;
            noteColor.a = Mathf.Lerp(0.35f, 1f, approach);
            _note.color = noteColor;

            var flash = _flashColor;
            flash.a = _flashLeft / FlashSeconds;
            _flash.color = flash;
            _label.enabled = _flashLeft > 0;
            // 판정 글자가 보이는 동안은 칸 번호를 숨긴다.
            _number.enabled = !_label.enabled;
        }
    }
}
