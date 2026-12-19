using System;

namespace Ponte
{
    // UI-only state. Times are in seconds. Angles and distances belong to the view.
    internal sealed class PadMotion
    {
        struct Spring
        {
            internal double Position;
            double target, velocity, pulse, remaining;

            internal void Set(double value)
            {
                // Preserve a tap even if press and release arrive before the next render.
                if (target == 0 && value > 0) remaining = .024;
                if (remaining > 0) pulse = Math.Max(pulse, value);
                target = value;
            }

            internal void Snap()
            {
                Position = target;
                velocity = pulse = remaining = 0;
            }

            void Advance(double to, double dt, double frequency)
            {
                // Exact critically damped response for a constant goal over this interval.
                double offset = Position - to;
                double slope = velocity + frequency * offset;
                double decay = Math.Exp(-frequency * dt);
                Position = Math.Min(1, Math.Max(0, to + (offset + slope * dt) * decay));
                velocity = (velocity - frequency * slope * dt) * decay;
            }

            internal bool Step(double dt, double frequency)
            {
                if (remaining > 0)
                {
                    double held = Math.Min(dt, remaining);
                    Advance(pulse, held, frequency);
                    remaining -= held;
                    dt -= held;
                    if (remaining <= 0) pulse = 0;
                }
                if (dt > 0 && (Position != target || velocity != 0)) Advance(target, dt, frequency);
                if (remaining > 0 || Math.Abs(Position - target) > .0002 || Math.Abs(velocity) > .01)
                    return true;
                Snap();
                return false;
            }
        }

        Spring left, right, lb, rb, lt, rt;
        internal double Left  { get { return left.Position; } }
        internal double Right { get { return right.Position; } }
        internal double Turn  { get { return Right - Left; } }
        internal double Lift  { get { return (Right + Left) * .5; } }
        internal double LB    { get { return lb.Position; } }
        internal double RB    { get { return rb.Position; } }
        internal double LT    { get { return lt.Position; } }
        internal double RT    { get { return rt.Position; } }

        internal void Set(Frame value)
        {
            double l = (value.Keys & 0x100) != 0 ? 1 : 0;
            double r = (value.Keys & 0x200) != 0 ? 1 : 0;
            double a = value.LT / 255.0, b = value.RT / 255.0;
            left.Set(Math.Max(l, a));
            right.Set(Math.Max(r, b));
            lb.Set(l); rb.Set(r);
            lt.Set(a); rt.Set(b);
        }

        internal bool Step(double seconds)
        {
            if (seconds >= 1) { Snap(); return false; }
            if (!(seconds > 0)) seconds = 0;
            // The shoulder controls have less inertia than the body. All six must update.
            return left.Step(seconds, 29) | right.Step(seconds, 29) |
                   lb.Step(seconds, 66) | rb.Step(seconds, 66) |
                   lt.Step(seconds, 66) | rt.Step(seconds, 66);
        }

        internal void Snap()
        {
            left.Snap(); right.Snap();
            lb.Snap(); rb.Snap();
            lt.Snap(); rt.Snap();
        }
    }
}
