using System;
using UnityEngine;

namespace StickDuel.UI
{
    internal enum Cue { Select, Swing, Hit, Clash, Guard, Dash, Wave, Arrow, Bounce, Finish }

    internal sealed class DuelAudio
    {
        private readonly AudioSource _source;
        private readonly AudioClip[] _clips = new AudioClip[Enum.GetValues(typeof(Cue)).Length];
        private readonly float[] _next = new float[Enum.GetValues(typeof(Cue)).Length];

        public bool Muted
        {
            get => _source.mute;
            set => _source.mute = value;
        }

        public DuelAudio(GameObject root)
        {
            _source = root.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0;
            // 仅在进入场景时合成短音效，避免运行时解码或依赖本地素材包。
            Make(Cue.Select, 0.10f, 580, 920, 0.02f);
            Make(Cue.Swing, 0.17f, 330, 65, 0.88f);
            Make(Cue.Hit, 0.20f, 171, 34, 0.45f);
            Make(Cue.Clash, 0.39f, 1440, 1270, 0.19f);
            Make(Cue.Guard, 0.31f, 360, 815, 0.09f);
            Make(Cue.Dash, 0.28f, 870, 105, 0.38f);
            Make(Cue.Wave, 0.56f, 142, 26, 0.36f);
            Make(Cue.Arrow, 0.17f, 1180, 340, 0.13f);
            Make(Cue.Bounce, 0.22f, 110, 610, 0.02f);
            Make(Cue.Finish, 0.72f, 218, 439, 0.01f);
        }

        private void Make(Cue cue, float length, float start, float end, float noise)
        {
            const int rate = 24000;
            float[] samples = new float[(int)(rate * length)];
            var random = new System.Random(57);
            float phase = 0, air = 0;
            for (int i = 0; i < samples.Length; ++i)
            {
                float t = (float)i / samples.Length;
                phase += 2 * Mathf.PI * Mathf.Lerp(start, end, 1 - (1-t)*(1-t)) / rate;
                air = 0.62f * air + (float)random.NextDouble() - 0.5f;
                float tone = 0.64f * Mathf.Sin(phase) + 0.30f * Mathf.Sin(phase * (cue == Cue.Clash ? 2.76f : 1.5f));
                float envelope = Mathf.Min(1, t * (cue == Cue.Swing ? 4 : 42)) * (1-t)*(1-t);
                samples[i] = Mathf.Lerp(tone, air, noise) * envelope;
            }
            var clip = AudioClip.Create(cue.ToString(), samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            _clips[(int)cue] = clip;
        }

        public void Play(Cue cue)
        {
            int i = (int)cue;
            if (Time.unscaledTime < _next[i])
                return;
            _next[i] = Time.unscaledTime + (cue == Cue.Swing ? 0.23f : 0.055f);
            _source.PlayOneShot(_clips[i], cue == Cue.Swing ? 0.21f : 0.41f);
        }

        public void Dispose()
        {
            foreach (var clip in _clips)
                UnityEngine.Object.Destroy(clip);
        }
    }
}
