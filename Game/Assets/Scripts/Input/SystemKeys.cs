using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JumpBit
{
    /// <summary>
    /// 발판이 아닌 키보드 전용 키. Esc 는 뒤로 가기(곡 선택 화면에서는 두 번 눌러 종료),
    /// F 는 모니터에 바닥 화면만 띄우기 전환, Tab 은 카메라 칸 맞추기 화면 열고 닫기다.
    /// </summary>
    public sealed class SystemKeys : MonoBehaviour
    {
        public event Action Back, ToggleFloor, ToggleCamera;

        InputAction _back, _floor, _camera;

        void Awake()
        {
            _back = new InputAction("Back", InputActionType.Button, "<Keyboard>/escape");
            _back.started += _ => Back?.Invoke();
            _floor = new InputAction("ToggleFloor", InputActionType.Button, "<Keyboard>/f");
            _floor.started += _ => ToggleFloor?.Invoke();
            _camera = new InputAction("ToggleCamera", InputActionType.Button, "<Keyboard>/tab");
            _camera.started += _ => ToggleCamera?.Invoke();
        }

        void OnEnable() { _back.Enable(); _floor.Enable(); _camera.Enable(); }
        void OnDisable() { _back.Disable(); _floor.Disable(); _camera.Disable(); }
        void OnDestroy() { _back.Dispose(); _floor.Dispose(); _camera.Dispose(); }
    }
}
