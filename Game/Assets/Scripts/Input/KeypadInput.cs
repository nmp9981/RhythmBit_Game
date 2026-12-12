using UnityEngine.InputSystem;

namespace JumpBit
{
    /// <summary>
    /// 숫자 키패드 또는 QWE / ASD / ZXC. 화면의 칸과 같은 자리의 키를 누른다.
    /// 칸 번호(위쪽 줄부터 1~9)와 키패드 숫자(위쪽 줄이 7 8 9)는 다르다.
    /// </summary>
    public sealed class KeypadInput : PadInput
    {
        static readonly string[] Letters = { "q", "w", "e", "a", "s", "d", "z", "x", "c" };
        readonly InputAction[] _actions = new InputAction[9];

        void Awake()
        {
            for (int i = 0; i < 9; i++)
            {
                int pad = i + 1;
                var action = new InputAction($"Pad{pad}", InputActionType.Button);
                action.AddBinding($"<Keyboard>/numpad{NumpadOf(pad)}");
                action.AddBinding($"<Keyboard>/{Letters[i]}");
                // 프레임 시각이 아니라 키가 눌린 시각을 넘긴다.
                action.started += context => RaiseStepped(pad, context.time);
                _actions[i] = action;
            }
        }

        /// <summary>칸 번호에 해당하는 자리의 키패드 숫자. 1→7, 5→5, 9→3.</summary>
        public static int NumpadOf(int pad) => (2 - (pad - 1) / 3) * 3 + (pad - 1) % 3 + 1;

        void OnEnable() { foreach (var a in _actions) a.Enable(); }
        void OnDisable() { foreach (var a in _actions) a.Disable(); }
        void OnDestroy() { foreach (var a in _actions) a.Dispose(); }
    }
}
