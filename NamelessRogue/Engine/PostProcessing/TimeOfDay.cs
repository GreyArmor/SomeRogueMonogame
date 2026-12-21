using System;
using Microsoft.Xna.Framework;

namespace NamelessRogue.Engine.PostProcessing
{
    public enum TimeOfDayPhase
    {
        Morning,
        Daytime,
        Evening,
        Night
    }

    /// <summary>
    /// Composite color grade applied to the world scene:
    /// a multiplicative tint (can only darken/recolor) plus an additive glow
    /// (low-intensity highlight lift). Values are plain colors in [0..1].
    /// </summary>
    public struct DayGrade
    {
        public Vector3 Tint;
        public Vector3 Glow;

        public DayGrade(Vector3 tint, Vector3 glow)
        {
            Tint = tint;
            Glow = glow;
        }
    }

    public static class TimeOfDayGrades
    {
        public static DayGrade Get(TimeOfDayPhase phase) => phase switch
        {
            TimeOfDayPhase.Morning => new DayGrade(new Vector3(1.00f, 0.96f, 0.85f), new Vector3(0.06f, 0.04f, 0.00f)),
            TimeOfDayPhase.Daytime => new DayGrade(new Vector3(1.00f, 1.00f, 1.00f), new Vector3(0.00f, 0.00f, 0.00f)),
            TimeOfDayPhase.Evening => new DayGrade(new Vector3(0.95f, 0.82f, 0.75f), new Vector3(0.07f, 0.01f, 0.03f)),
            TimeOfDayPhase.Night   => new DayGrade(new Vector3(0.62f, 0.70f, 0.92f), new Vector3(0.00f, 0.00f, 0.01f)),
            _ => new DayGrade(Vector3.One, Vector3.Zero)
        };
    }

    /// <summary>
    /// Runtime state shared with the input poller: which phase is active and the
    /// exponentially smoothed grade currently being rendered.
    /// </summary>
    public class DayNightState
    {
        public bool Enabled = true;
        public TimeOfDayPhase Phase = TimeOfDayPhase.Daytime;

        private DayGrade _current = TimeOfDayGrades.Get(TimeOfDayPhase.Daytime);

        public DayGrade Current => _current;

        public void SetPhase(TimeOfDayPhase phase)
        {
            Phase = phase;
        }

        public void CycleForward()
        {
            Phase = (TimeOfDayPhase)(((int)Phase + 1) % 4);
        }

        public void CycleBackward()
        {
            Phase = (TimeOfDayPhase)(((int)Phase + 3) % 4);
        }

        public void Update(float deltaTime)
        {
            var target = TimeOfDayGrades.Get(Phase);
            float k = 1f - MathF.Exp(-deltaTime * 3.5f);
            _current.Tint = Vector3.Lerp(_current.Tint, target.Tint, k);
            _current.Glow = Vector3.Lerp(_current.Glow, target.Glow, k);
        }
    }
}