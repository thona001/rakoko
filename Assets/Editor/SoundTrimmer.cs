using System.IO;
using UnityEditor;
using UnityEngine;

namespace PhotoIdle.EditorTools
{
    /// <summary>
    /// Kenney 사운드 팩(CC0)에서 고른 효과음을 다듬어 Assets/Resources/Audio/*.wav 로 저장합니다.
    /// 앞뒤 무음을 잘라내고, 모노로 합치고, 작은 소리는 크기를 맞추고, 끝을 짧게 페이드아웃합니다.
    /// 다시 만들려면: 원본 .ogg 를 Assets/_SoundCandidates 에 복사한 뒤 PhotoIdle.EditorTools.SoundTrimmer.Run() 실행.
    ///   kenney_interface-sounds: minimize_001, toggle_001, tick_004, confirmation_002, error_007
    ///   kenney_rpg-audio:        bookOpen, handleCoins, bookFlip3
    ///   ElevenLabs 효과음(2026-12): el_click, el_open, el_coin, el_menu (.mp3, 확장자까지 적음)
    ///   sfx_food 는 Picks 밖에서 한 번 만듦: el_food.mp3 의 1.9초부터 잘라 Trim(0.6초) (끝의 바스락 + 뽁만 씀)
    ///   sfx_pay 도 Picks 밖: el_reg.mp3 를 Trim(0.7초) + 끝 30% 페이드 (청량한 계산대 종소리)
    /// </summary>
    public static class SoundTrimmer
    {
        const string Src = "Assets/_SoundCandidates/", Dst = "Assets/Resources/Audio/";

        // (원본, 저장 이름, 최대 길이 초)
        static readonly (string src, string dst, float maxLen)[] Picks =
        {
            ("el_click.mp3",     "sfx_click",   0.25f),
            ("el_open.mp3",      "sfx_open",    0.7f),
            ("minimize_001",     "sfx_close",   0.4f),
            ("bookOpen",         "sfx_book",    0.4f),
            ("toggle_001",       "sfx_toggle",  0.3f),
            ("tick_004",         "sfx_tick",    0.15f),
            ("el_coin.mp3",      "sfx_coin",    0.6f),
            ("handleCoins",      "sfx_coins",   0.9f),
            ("bookFlip3",        "sfx_reveal",  0.4f),
            ("confirmation_002", "sfx_rare",    0.8f),
            ("error_007",        "sfx_error",   0.4f),
            ("el_menu.mp3",      "sfx_menu",    0.15f),
        };

        public static string Run()
        {
            Directory.CreateDirectory(Dst);
            var log = new System.Text.StringBuilder();
            foreach (var p in Picks)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Src + p.src + (Path.HasExtension(p.src) ? "" : ".ogg"));
                if (clip == null) { log.AppendLine("없음: " + p.src); continue; }
                var mono = Trim(clip, p.maxLen, out float seconds);
                WriteWav(Dst + p.dst + ".wav", mono, clip.frequency);
                log.AppendLine($"{p.src} → {p.dst}.wav ({seconds:0.00}s)");
            }
            AssetDatabase.Refresh();
            return log.ToString();
        }

        static float[] Trim(AudioClip clip, float maxLen, out float seconds)
        {
            int ch = clip.channels, n = clip.samples, rate = clip.frequency;
            var data = new float[n * ch];
            clip.GetData(data, 0);
            var m = new float[n];
            float peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float s = 0f;
                for (int k = 0; k < ch; k++) s += data[i * ch + k];
                m[i] = s / ch;
                peak = Mathf.Max(peak, Mathf.Abs(m[i]));
            }
            if (peak <= 0f) { seconds = 0f; return new float[1]; }

            int on = 0;
            while (on < n && Mathf.Abs(m[on]) < peak * 0.03f) on++;
            on = Mathf.Max(0, on - rate / 400);                         // 2.5ms 여유
            int end = n - 1;
            while (end > on && Mathf.Abs(m[end]) < peak * 0.01f) end--;
            end = Mathf.Min(n - 1, end + rate / 100, on + Mathf.RoundToInt(maxLen * rate));

            int len = end - on + 1, fade = Mathf.Min(len / 4, rate * 15 / 1000);
            float gain = 0.85f / peak;                                  // 모두 같은 최대 크기로
            var outBuf = new float[len];
            for (int i = 0; i < len; i++)
            {
                float f = i >= len - fade ? (len - 1 - i) / (float)fade : 1f;
                outBuf[i] = m[on + i] * gain * f;
            }
            seconds = len / (float)rate;
            return outBuf;
        }

        static void WriteWav(string path, float[] samples, int rate)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = samples.Length * 2;
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
                w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                foreach (var s in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
            }
        }
    }
}
