using System;

namespace JumpBit.Core
{
    /// <summary>
    /// 바닥 발판(정사각형)과 카메라 영상 속 사각형을 잇는 원근 변환.
    /// 발판 좌표 (u, v): u 는 왼쪽 0 → 오른쪽 1, v 는 위쪽 줄(모니터 쪽) 0 → 아래쪽 줄 1.
    /// 영상 좌표는 0~1 로 정규화한 값이고, 네 모서리는 1번 칸 바깥 모서리부터
    /// 3번, 9번, 7번 칸 바깥 모서리 순서(시계 방향)로 준다.
    /// </summary>
    public sealed class FloorMapping
    {
        readonly double _a, _b, _c, _d, _e, _f, _g, _h;

        public FloorMapping((double X, double Y) topLeft, (double X, double Y) topRight,
                            (double X, double Y) bottomRight, (double X, double Y) bottomLeft)
        {
            double x0 = topLeft.X, y0 = topLeft.Y, x1 = topRight.X, y1 = topRight.Y;
            double x2 = bottomRight.X, y2 = bottomRight.Y, x3 = bottomLeft.X, y3 = bottomLeft.Y;
            double sx = x0 - x1 + x2 - x3, sy = y0 - y1 + y2 - y3;
            if (Math.Abs(sx) < 1e-12 && Math.Abs(sy) < 1e-12)
            {
                _g = _h = 0;
            }
            else
            {
                double dx1 = x1 - x2, dx2 = x3 - x2, dy1 = y1 - y2, dy2 = y3 - y2;
                double den = dx1 * dy2 - dx2 * dy1;
                if (Math.Abs(den) < 1e-12) throw new ArgumentException("네 모서리가 한 줄에 있거나 꼬여 있습니다.");
                _g = (sx * dy2 - dx2 * sy) / den;
                _h = (dx1 * sy - sx * dy1) / den;
            }
            _a = x1 - x0 + _g * x1; _b = x3 - x0 + _h * x3; _c = x0;
            _d = y1 - y0 + _g * y1; _e = y3 - y0 + _h * y3; _f = y0;
        }

        /// <summary>발판 좌표를 영상 좌표로 바꾼다.</summary>
        public (double X, double Y) ToImage(double u, double v)
        {
            double w = _g * u + _h * v + 1;
            return ((_a * u + _b * v + _c) / w, (_d * u + _e * v + _f) / w);
        }

        /// <summary>
        /// 칸마다 안쪽 영역(테두리 테이프와 이웃 칸을 피하려고 가장자리 15% 를 뺀다)에
        /// side × side 개의 표본 점을 고른다. 결과[칸 번호 - 1][점] = 영상 좌표.
        /// </summary>
        public (double X, double Y)[][] CellSamples(int side, double margin = 0.15)
        {
            var cells = new (double, double)[9][];
            for (int i = 0; i < 9; i++)
            {
                int row = i / 3, col = i % 3;
                cells[i] = new (double, double)[side * side];
                for (int k = 0; k < side * side; k++)
                {
                    double fu = margin + (1 - 2 * margin) * (k % side + 0.5) / side;
                    double fv = margin + (1 - 2 * margin) * (k / side + 0.5) / side;
                    cells[i][k] = ToImage((col + fu) / 3, (row + fv) / 3);
                }
            }
            return cells;
        }
    }
}
