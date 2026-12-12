using System;
using UnityEngine;

namespace JumpBit
{
    /// <summary>
    /// 발판 입력의 공통 모양. 라이다를 붙일 때는 이 클래스를 상속한 새 입력을 만들어
    /// GameController의 Input 칸에 넣으면 된다.
    /// </summary>
    public abstract class PadInput : MonoBehaviour
    {
        /// <summary>(칸 번호 1~9, 밟은 시각). 시각의 기준은 Time.realtimeSinceStartupAsDouble이다.</summary>
        public event Action<int, double> Stepped;

        protected void RaiseStepped(int pad, double realtime) => Stepped?.Invoke(pad, realtime);
    }
}
