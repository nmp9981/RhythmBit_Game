using System;
using System.Collections.Generic;

namespace JumpBit.Core
{
    public enum Grade { Perfect, Good, Miss }

    public readonly struct Judgement
    {
        public readonly int NoteIndex;
        public readonly int Pad;
        public readonly Grade Grade;
        /// <summary>밟은 시각 - 노트 시각. 양수면 늦게 밟은 것이다. Miss에서는 0이다.</summary>
        public readonly double Error;
        public Judgement(int noteIndex, int pad, Grade grade, double error)
        {
            NoteIndex = noteIndex; Pad = pad; Grade = grade; Error = error;
        }
    }

    /// <summary>
    /// "몇 번 칸을 노래 몇 초에 밟음"만 받아 판정한다. 키패드인지 라이다인지는 알지 못한다.
    /// </summary>
    public sealed class Judge
    {
        // 시간 계산의 소수 오차로 경계값이 빠지지 않게 하는 여유다.
        const double Epsilon = 1e-6;

        readonly IReadOnlyList<Note> _notes;
        readonly bool[] _done;
        readonly double _perfect, _good;
        int _first;

        public event Action<Judgement> Judged;
        public ScoreBoard Score { get; } = new ScoreBoard();
        public bool Finished => _first >= _notes.Count;

        public Judge(IReadOnlyList<Note> notes, double perfectWindow, double goodWindow)
        {
            if (perfectWindow <= 0 || goodWindow < perfectWindow)
                throw new ArgumentException("판정 폭은 0 < Perfect <= Good 이어야 합니다.");
            _notes = notes;
            _done = new bool[notes.Count];
            _perfect = perfectWindow;
            _good = goodWindow;
        }

        public bool IsDone(int index) => _done[index];

        /// <summary>그 칸에 판정할 노트가 없으면 false. 빈 칸을 밟아도 벌점은 없다.</summary>
        public bool Hit(int pad, double time)
        {
            for (int i = _first; i < _notes.Count; i++)
            {
                double error = time - _notes[i].Time;
                if (error < -_good - Epsilon) break;
                if (_done[i] || _notes[i].Pad != pad || error > _good + Epsilon) continue;
                Finish(i, Math.Abs(error) <= _perfect + Epsilon ? Grade.Perfect : Grade.Good, error);
                return true;
            }
            return false;
        }

        /// <summary>판정 폭이 지난 노트를 Miss로 처리한다.</summary>
        public void Advance(double time)
        {
            for (int i = _first; i < _notes.Count && time - _notes[i].Time > _good + Epsilon; i++)
                if (!_done[i]) Finish(i, Grade.Miss, 0);
        }

        void Finish(int index, Grade grade, double error)
        {
            _done[index] = true;
            while (_first < _notes.Count && _done[_first]) _first++;
            var judgement = new Judgement(index, _notes[index].Pad, grade, error);
            Score.Add(judgement);
            Judged?.Invoke(judgement);
        }
    }

    public sealed class ScoreBoard
    {
        double _errorSum;

        public int Perfect { get; private set; }
        public int Good { get; private set; }
        public int Miss { get; private set; }
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int Points => Perfect * 100 + Good * 50;
        /// <summary>평균 오차(초). 양수면 평균적으로 늦게 밟은 것이다.</summary>
        public double AverageError => Perfect + Good == 0 ? 0 : _errorSum / (Perfect + Good);

        internal void Add(Judgement j)
        {
            if (j.Grade == Grade.Miss) { Miss++; Combo = 0; return; }
            if (j.Grade == Grade.Perfect) Perfect++; else Good++;
            _errorSum += j.Error;
            Combo++;
            if (Combo > MaxCombo) MaxCombo = Combo;
        }
    }
}
