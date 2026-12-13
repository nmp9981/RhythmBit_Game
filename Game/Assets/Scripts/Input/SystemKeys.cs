using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JumpBit
{
    /// <summary>
    /// 발판이 아닌 키보드 전용 키. Esc 는 뒤로 가기(곡 선택 화면에서는 두 번 눌러 종료),
    /// F 는 모니터에 바닥 화면만 띄우기 전환이다.
    /// </summary>
    public sealed class SystemKeys : MonoBehaviour
    {
        public event Action Back, ToggleFloor;

        InputAction _back, _floor;

        void Awake()
        {
            _back = new InputAction("Back", InputActionType.Button, "<Keyboard>/escape");
            _back.started += _ => Back?.Invoke();
            _floor = new InputAction("ToggleFloor", InputActionType.Button, "<Keyboard>/f");
            _floor.started += _ => ToggleFloor?.Invoke();
        }

        void OnEnable() { _back.Enable(); _floor.Enable(); }
        void OnDisable() { _back.Disable(); _floor.Disable(); }
        void OnDestroy() { _back.Dispose(); _floor.Dispose(); }
    }
}
