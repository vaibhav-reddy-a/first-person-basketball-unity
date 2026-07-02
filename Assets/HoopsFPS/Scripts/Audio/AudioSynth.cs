using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// Procedural AudioClip synthesis — the Unity analogue of the web build's
    /// WebAudio graphs. Clips are generated once at startup; pitch/volume
    /// variation happens at play time via AudioSource.
    /// </summary>
    public static class AudioSynth
    {
        const int SR = 44100;

        public static AudioClip Bounce()
        {
            // Low thump with pitch droop + a leather tick.
            return Build("bounce", 0.22f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 22f);
                float f = 85f * (1f - 0.35f * Mathf.Min(1f, t * 8f));
                float thump = Mathf.Sin(Phase(f, t)) * env;
                float tick = Noise(t) * Mathf.Exp(-t * 90f) * 0.25f;
                return thump * 0.9f + tick;
            });
        }

        public static AudioClip RimClank()
        {
            float[] partials = { 1140f, 1480f, 2090f, 2630f };
            float[] decays = { 9f, 12f, 16f, 20f };
            return Build("rim", 0.4f, (t, dur) =>
            {
                float s = 0f;
                for (int i = 0; i < partials.Length; i++)
                    s += Mathf.Sin(Phase(partials[i], t)) * Mathf.Exp(-t * decays[i]) * (0.3f - i * 0.05f);
                s += Noise(t) * Mathf.Exp(-t * 60f) * 0.15f;
                return s;
            });
        }

        public static AudioClip BoardThud()
        {
            return Build("board", 0.2f, (t, dur) =>
            {
                float tone = Mathf.Sin(Phase(175f, t)) * Mathf.Exp(-t * 18f);
                float noise = Lowpass(t, 8f) * Mathf.Exp(-t * 25f);
                return tone * 0.5f + noise * 0.5f;
            });
        }

        public static AudioClip Swish()
        {
            // Band-ish noise with a falling brightness sweep.
            return Build("swish", 0.38f, (t, dur) =>
            {
                float k = t / dur;
                float bright = Mathf.Lerp(1f, 0.15f, k);
                float n = Lowpass(t, 2f + bright * 16f);
                float env = Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 1.15f));
                return n * env * 0.8f;
            });
        }

        public static AudioClip CatchThump()
        {
            return Build("catch", 0.1f, (t, dur) =>
                Mathf.Sin(Phase(90f, t)) * Mathf.Exp(-t * 40f) * 0.8f
                + Lowpass(t, 6f) * Mathf.Exp(-t * 50f) * 0.3f);
        }

        public static AudioClip Footstep()
        {
            return Build("step", 0.07f, (t, dur) =>
                Lowpass(t, 10f) * Mathf.Exp(-t * 70f));
        }

        public static AudioClip Landing()
        {
            return Build("land", 0.18f, (t, dur) =>
            {
                float a = Mathf.Sin(Phase(90f, t)) * Mathf.Exp(-t * 30f);
                float b = t > 0.07f ? Mathf.Sin(Phase(70f, t - 0.07f)) * Mathf.Exp(-(t - 0.07f) * 30f) : 0f;
                return (a + b * 0.7f) * 0.8f;
            });
        }

        public static AudioClip Blip()
        {
            return Build("blip", 0.12f, (t, dur) =>
                Mathf.Sin(Phase(Mathf.Lerp(520f, 700f, t / dur), t)) * Mathf.Exp(-t * 25f) * 0.3f);
        }

        // ---- helpers ----

        delegate float Sample(float t, float dur);

        static AudioClip Build(string name, float dur, Sample fn)
        {
            int n = Mathf.CeilToInt(dur * SR);
            var data = new float[n];
            _noiseState = 12345u + (uint)name.GetHashCode();
            _lpState = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                data[i] = Mathf.Clamp(fn(t, dur), -1f, 1f);
            }
            // Tiny fade in/out kills clicks.
            int fade = Mathf.Min(64, n / 4);
            for (int i = 0; i < fade; i++)
            {
                data[i] *= i / (float)fade;
                data[n - 1 - i] *= i / (float)fade;
            }
            var clip = AudioClip.Create(name, n, 1, SR, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Phase(float freq, float t) => 2f * Mathf.PI * freq * t;

        static uint _noiseState;
        static float Noise(float _)
        {
            _noiseState ^= _noiseState << 13;
            _noiseState ^= _noiseState >> 17;
            _noiseState ^= _noiseState << 5;
            return _noiseState / (float)uint.MaxValue * 2f - 1f;
        }

        static float _lpState;
        static float Lowpass(float t, float k)
        {
            // One-pole lowpass over fresh noise; k scales the cutoff.
            float a = Mathf.Clamp01(k / 60f);
            _lpState += (Noise(t) - _lpState) * a;
            return _lpState * 2.5f;
        }
    }
}
