using System;

namespace grapher.Models.Mouse
{
    /// <summary>
    /// Measures how far a left-right swipe tilts away from horizontal, from summed raw mouse counts.
    /// </summary>
    public class SwipeAngle
    {
        /// <summary>Sideways travel needed before the angle means anything (half an inch at 800 DPI).</summary>
        public const double MinimumCounts = 400;

        private double SumX;
        private double SumY;

        public void Reset()
        {
            SumX = 0;
            SumY = 0;
        }

        public void Add(double x, double y)
        {
            // Leftward strokes are flipped so they add to rightward ones instead of cancelling them.
            var sign = Math.Sign(x);
            SumX += x * sign;
            SumY += y * sign;
        }

        public bool HasReading => SumX >= MinimumCounts;

        /// <summary>Tilt in degrees, clockwise on screen: positive means the swipe drifts down as it goes right.</summary>
        public double Degrees => Math.Atan2(SumY, SumX) * 180 / Math.PI;

        /// <summary>
        /// The rotation setting that cancels the tilt. Raw Accel rotates input clockwise by its rotation
        /// before anything else, so the swipe already includes <paramref name="currentRotation"/>.
        /// </summary>
        public double CorrectedRotation(double currentRotation)
        {
            var rotation = Math.Round(currentRotation - Degrees, 1);
            // Keep it in (-180, 180] so the field shows the short way round.
            return rotation > 180 ? rotation - 360 : rotation <= -180 ? rotation + 360 : rotation;
        }
    }
}
