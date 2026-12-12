using UnityEngine.InputSystem;

namespace JumpBit
{
    /// <summary>숫자 키패드 1~9. 키패드가 없는 노트북에서는 QWE / ASD / ZXC를 쓴다.</summary>
    public sealed class KeypadInput : PadInput
    {
        static readonly string[] Letters = { "z", "x", "c", "a", "s", "d", "q", "w", "e" };
        readonly InputAction[] _actions = new InputAction[9];

        void Awake()
        {
            for (int i = 0; i < 9; i++)
            {
                int pad = i + 1;
                var action = new InputAction($"Pad{pad}", InputActionType.Button);
                action.AddBinding($"<Keyboard>/numpad{pad}");
                action.AddBinding($"<Keyboard>/{Letters[i]}");
                // 프레임 시각이 아니라 키가 눌린 시각을 넘긴다.
                action.started += context => RaiseStepped(pad, context.time);
                _actions[i] = action;
            }
        }

        void OnEnable() { foreach (var a in _actions) a.Enable(); }
        void OnDisable() { foreach (var a in _actions) a.Disable(); }
        void OnDestroy() { foreach (var a in _actions) a.Dispose(); }
    }
}
