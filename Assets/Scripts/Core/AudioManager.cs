using System;
using UnityEngine;

namespace PhotoIdle
{
    /// <summary>효과음 종류. 이름이 Resources/Audio/sfx_{소문자 이름}.wav 와 맞아야 합니다.</summary>
    public enum Sfx { Click, Open, Close, Book, Toggle, Tick, Coin, Coins, Reveal, Rare, Error, Menu, Food, Pay }

    /// <summary>
    /// 배경음악과 효과음.
    /// 효과음: Kenney 사운드 팩(CC0)에서 골라 다듬은 Resources/Audio/*.wav (Editor/SoundTrimmer.cs).
    /// 배경음악: 시작할 때 코드로 합성하는 잔잔한 로파이 칩튠 루프.
    /// 음량과 음소거는 PlayerPrefs 에 저장됩니다.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager I { get; private set; }

        const string KeyBgm = "audio.bgm", KeySfx = "audio.sfx", KeyBgmMute = "audio.bgmMute", KeySfxMute = "audio.sfxMute";
        const int Rate = 22050;

        AudioSource _bgm, _sfx;
        AudioClip[] _clips;

        public float BgmVolume { get; private set; } = 0.6f;
        public float SfxVolume { get; private set; } = 0.8f;
        public bool BgmMuted { get; private set; }
        public bool SfxMuted { get; private set; }

        public static AudioManager Ensure()
        {
            if (I != null) return I;
            return new GameObject("Audio").AddComponent<AudioManager>();
        }

        void Awake()
        {
            I = this;
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();

            BgmVolume = PlayerPrefs.GetFloat(KeyBgm, BgmVolume);
            SfxVolume = PlayerPrefs.GetFloat(KeySfx, SfxVolume);
            BgmMuted = PlayerPrefs.GetInt(KeyBgmMute, 0) == 1;
            SfxMuted = PlayerPrefs.GetInt(KeySfxMute, 0) == 1;

            _bgm = gameObject.AddComponent<AudioSource>();
            _bgm.loop = true;
            _bgm.playOnAwake = false;
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;

            var kinds = (Sfx[])Enum.GetValues(typeof(Sfx));
            _clips = new AudioClip[kinds.Length];
            foreach (var k in kinds)
            {
                _clips[(int)k] = Resources.Load<AudioClip>("Audio/sfx_" + k.ToString().ToLowerInvariant());
                if (_clips[(int)k] == null) Debug.LogWarning($"[PhotoIdle] 효과음 Resources/Audio/sfx_{k.ToString().ToLowerInvariant()}.wav 이 없습니다.");
            }
            _bgm.clip = MakeBgm();
            Apply();
            _bgm.Play();
        }

        void OnDestroy() { if (I == this) I = null; }

        // ───────── 설정 ─────────

        public void SetBgmVolume(float v) { BgmVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(KeyBgm, BgmVolume); Apply(); }
        public void SetSfxVolume(float v) { SfxVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(KeySfx, SfxVolume); Apply(); }
        public void SetBgmMuted(bool m) { BgmMuted = m; PlayerPrefs.SetInt(KeyBgmMute, m ? 1 : 0); Apply(); }
        public void SetSfxMuted(bool m) { SfxMuted = m; PlayerPrefs.SetInt(KeySfxMute, m ? 1 : 0); Apply(); }

        void Apply()
        {
            // 사람 귀에 고르게 들리도록 제곱 곡선
            _bgm.volume = BgmMuted ? 0f : BgmVolume * BgmVolume * 0.7f;
            _sfx.volume = SfxMuted ? 0f : SfxVolume * SfxVolume;
            PlayerPrefs.Save();
        }

        public static void Play(Sfx s, float volume = 1f)
        {
            var a = I;
            if (a == null || a.SfxMuted || a.SfxVolume <= 0f) return;
            var clip = a._clips[(int)s];
            if (clip != null) a._sfx.PlayOneShot(clip, volume);
        }

        // ───────── 합성 도구 ─────────

        static float Midi(int n) => 440f * Mathf.Pow(2f, (n - 69) / 12f);

        static AudioClip ToClip(string name, float[] data)
        {
            float peak = 0f;
            foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak > 0.85f) for (int i = 0; i < data.Length; i++) data[i] *= 0.85f / peak;
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>음 하나를 더합니다. wave: 0 사인(전자 피아노), 1 둥근 사각파(멜로디), 2 삼각파(베이스). 끝을 넘으면 앞으로 감아서(루프 이음매 없음).</summary>
        static void Note(float[] buf, float start, float len, float freq, float amp, int wave, float decay, bool wrap = true)
        {
            int s0 = Mathf.RoundToInt(start * Rate);
            int n = Mathf.RoundToInt((len + 0.12f) * Rate);
            double phase = 0, step = 2 * Math.PI * freq / Rate;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Min(1f, t / 0.008f) * Mathf.Exp(-t / decay);
                if (t > len) env *= Mathf.Exp(-(t - len) / 0.04f);   // 놓을 때 짧게 사라짐
                float vib = wave == 1 && t > 0.18f ? 1f + 0.004f * Mathf.Sin(t * 33f) : 1f;
                phase += step * vib;
                float p = (float)phase, v;
                switch (wave)
                {
                    case 1: v = (float)Math.Tanh(2.5 * Math.Sin(p)) * 0.8f; break;
                    case 2: v = 2f / Mathf.PI * Mathf.Asin(Mathf.Sin(p)); break;
                    default: v = Mathf.Sin(p) + 0.22f * env * Mathf.Sin(2f * p) + 0.06f * Mathf.Sin(3f * p); break;
                }
                int idx = s0 + i;
                if (idx >= buf.Length) { if (!wrap) break; idx %= buf.Length; }
                buf[idx] += v * env * amp;
            }
        }

        static void Noise(float[] buf, float start, float len, float amp, float decay, float tone, int seed, bool wrap = true)
        {
            var rng = new System.Random(seed);
            int s0 = Mathf.RoundToInt(start * Rate), n = Mathf.RoundToInt(len * Rate);
            float lp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float w = (float)(rng.NextDouble() * 2 - 1);
                lp += (w - lp) * tone;                         // tone 작을수록 둥근 소리
                float v = tone > 0.9f ? w - prev : lp;         // 1 이면 고음만 (하이햇)
                prev = w;
                int idx = s0 + i;
                if (idx >= buf.Length) { if (!wrap) break; idx %= buf.Length; }
                buf[idx] += v * amp * Mathf.Min(1f, t / 0.002f) * Mathf.Exp(-t / decay);
            }
        }

        static void Kick(float[] buf, float start, float amp)
        {
            int s0 = Mathf.RoundToInt(start * Rate), n = Mathf.RoundToInt(0.3f * Rate);
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float f = Mathf.Lerp(110f, 45f, Mathf.Min(1f, t / 0.1f));
                phase += 2 * Math.PI * f / Rate;
                int idx = (s0 + i) % buf.Length;
                buf[idx] += (float)Math.Sin(phase) * amp * Mathf.Exp(-t / 0.11f);
            }
        }

        // ───────── 배경음악: 84 BPM, 16마디 로파이 칩튠 (Fmaj7 - Em7 - Dm7 - Cmaj7) ─────────

        static readonly int[][] Chords =
        {
            new[] { 53, 57, 60, 64 }, // Fmaj7
            new[] { 52, 55, 59, 62 }, // Em7
            new[] { 50, 53, 57, 60 }, // Dm7
            new[] { 48, 52, 55, 59 }, // Cmaj7
        };
        static readonly int[] Roots = { 41, 40, 38, 36 };

        // 한 마디 = 8분음표 8개. 음 이름, "-" 앞 음 늘이기, "." 쉼표
        static readonly string[] Melody =
        {
            "A4 - C5 E5 - - D5 C5", "B4 - - - G4 - . .",   "A4 - C5 D5 - F5 E5 D5", "E5 - - - - - . .",
            "A4 - C5 E5 - G5 - E5", "D5 - B4 - G4 - B4 -",  "C5 - D5 - A4 - F4 -",   "G4 - - - - - . .",
            "C6 - B5 A5 - G5 E5 -", "G5 - - - E5 D5 - .",   "F5 - E5 D5 - C5 A4 -",  "B4 - - - G4 - . .",
            "A4 - C5 E5 - - G5 -",  "E5 - D5 - B4 - G4 -",  "A4 - C5 - D5 - E5 -",   "C5 - - - - - . .",
        };

        static int NoteNumber(string s)
        {
            int[] baseNote = { 9, 11, 0, 2, 4, 5, 7 }; // A B C D E F G
            int n = baseNote[s[0] - 'A'];
            int i = 1;
            if (s[i] == '#') { n++; i++; }
            int octave = s[i] - '0';
            return 12 * (octave + 1) + n;
        }

        static AudioClip MakeBgm()
        {
            const float bpm = 84f;
            float beat = 60f / bpm, bar = beat * 4f, eighth = beat / 2f, swing = eighth * 0.16f;
            int bars = Melody.Length;
            var buf = new float[Mathf.RoundToInt(bars * bar * Rate)];

            for (int b = 0; b < bars; b++)
            {
                float t0 = b * bar;
                int c = b % 4;

                // 전자 피아노 화음: 1박, 2박 반
                foreach (int n in Chords[c])
                {
                    Note(buf, t0, beat * 2.4f, Midi(n), 0.055f, 0, 1.3f);
                    Note(buf, t0 + beat * 2.5f + swing, beat * 1.4f, Midi(n), 0.04f, 0, 0.9f);
                }
                // 베이스: 근음 → 5도
                Note(buf, t0, beat * 1.7f, Midi(Roots[c]), 0.2f, 2, 0.6f);
                Note(buf, t0 + beat * 2f, beat * 1.5f, Midi(Roots[c] + 7), 0.15f, 2, 0.5f);
                Note(buf, t0 + beat * 3.5f + swing, beat * 0.4f, Midi(Roots[c] + 12), 0.09f, 2, 0.3f);

                // 드럼: 1·3박 킥, 2·4박 브러시, 뒷박 하이햇
                Kick(buf, t0, 0.32f);
                Kick(buf, t0 + beat * 2.5f + swing, 0.18f);
                Noise(buf, t0 + beat, 0.25f, 0.07f, 0.09f, 0.35f, b * 7 + 1);
                Noise(buf, t0 + beat * 3f, 0.25f, 0.07f, 0.09f, 0.35f, b * 7 + 2);
                for (int e = 0; e < 8; e++)
                    Noise(buf, t0 + e * eighth + (e % 2 == 1 ? swing : 0f), 0.06f, e % 2 == 1 ? 0.05f : 0.025f, 0.018f, 1f, b * 31 + e);

                // 멜로디
                var tokens = Melody[b].Split(' ');
                for (int e = 0; e < tokens.Length; e++)
                {
                    string tk = tokens[e];
                    if (tk == "-" || tk == ".") continue;
                    int len = 1;
                    while (e + len < tokens.Length && tokens[e + len] == "-") len++;
                    float start = t0 + e * eighth + (e % 2 == 1 ? swing : 0f);
                    Note(buf, start, len * eighth * 0.92f, Midi(NoteNumber(tk)), 0.075f, 1, 1.6f);
                }
            }

            // 따뜻하게: 고음을 조금 깎고 살짝 눌러줌 (루프 앞뒤로 이어지게 두 번 돌림)
            float lp = 0f;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < buf.Length; i++)
                {
                    lp += (buf[i] - lp) * 0.45f;
                    if (pass == 1) buf[i] = (float)Math.Tanh(lp * 1.2f);
                }
            return ToClip("bgm_room", buf);
        }
    }
}
